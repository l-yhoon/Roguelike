using System.Collections.Generic;
using Roguelike.UI;
using UnityEngine;
using UnityEngine.UI;
using Roguelike.Core;
using Roguelike.Cards;

namespace Roguelike.Combat
{
    public sealed class BattleSetup : MonoBehaviour
    {
        private readonly Dictionary<string, CardDefinition> cards = new Dictionary<string, CardDefinition>();
        private const int MaxEnemies = 3;
        private readonly List<EnemyCombatant> opponents = new List<EnemyCombatant>();
        private readonly List<CombatantView> enemySlots = new List<CombatantView>();
        [SerializeField] private EnemyDefinition[] additionalEnemies = System.Array.Empty<EnemyDefinition>();
        private int nextEnemy;
        private bool expireVulnerable;
        public IReadOnlyList<EnemyCombatant> Enemies => opponents;
        private BattleTurns turns;
        private CombatResolver resolver;

        [SerializeField] private CharacterDefinition character;
        [SerializeField] private EnemyPool enemyPool;
        [SerializeField] private CombatantView playerView;
        [SerializeField] private CombatantView enemyView;
        [SerializeField] private EnemyIntentView intentView;
        [SerializeField] private Text energyLabel;
        [SerializeField] private Text statusLabel;
        [SerializeField] private Button endTurnButton;
        [SerializeField] private RunState runState;
        [SerializeField] private CardDefinition[] cardDefinitions = System.Array.Empty<CardDefinition>();
        [SerializeField] private string energyFormat = "ENERGY  {0} / {1}";
        public int TurnNumber => turns?.Number ?? 0;
        public event System.Action<CardDefinition> CardPlayed;
        public event System.Action<Image, int> DamageShown;

        public string CharacterName => character == null ? "" : character.DisplayName;
        public CardPileState Piles { get; private set; }
        public event System.Action Initialized;
        public PlayerBattleState Player { get; private set; }
        public CombatantState Enemy => opponents.Count == 0 ? null : opponents[0].State;
        public EnemyDefinition SelectedEnemy => opponents.Count == 0 ? null : opponents[0].Definition;
        public EnemyAction CurrentEnemyAction => opponents.Count == 0 ? null : opponents[0].Action;
        public BattlePhase Phase => turns?.Phase ?? BattlePhase.Inactive;
        public Image EnemyPortrait => enemyView.Portrait;
        public Image PlayerPortrait => playerView.Portrait;

        public CardDefinition FindCard(string id)
        {
            return id != null && cards.TryGetValue(id, out var card) ? card : null;
        }

        public CombatantView TargetAt(bool enemy, Vector2 position, Camera camera)
        {
            if (!enemy) return playerView.Contains(position, camera) ? playerView : null;
            foreach (var opponent in opponents)
                if (opponent.View.Contains(position, camera)) return opponent.View;
            return null;
        }

        public void ShowCardPrompt(string message)
        {
            if (Phase == BattlePhase.PlayerTurn) statusLabel.text = message;
        }

        public bool TryPlayCard(int index, CombatantState target)
        {
            if (!isActiveAndEnabled || Phase != BattlePhase.PlayerTurn || Piles == null
                || index < 0 || index >= Piles.Hand.Count || target == null) return false;
            var card = FindCard(Piles.Hand[index]);
            if (card == null) return false;
            if (!card.TargetsEnemy && target != Player.Combatant) return false;
            if (card.TargetsEnemy && FindOpponent(target) == null) return false;
            return resolver.TryPlay(card, index, Piles, Player, target);
        }

        private CombatantView FindOpponent(CombatantState target)
        {
            foreach (var opponent in opponents)
                if (opponent.State == target) return opponent.View;
            return null;
        }

        private void OnDamage(CombatantState target, int amount)
        {
            var view = target == Player.Combatant ? playerView : FindOpponent(target);
            if (view != null) DamageShown?.Invoke(view.Portrait, amount);
        }

        private void Start() => InitializeBattle();

        private void OnEnable()
        {
            if (endTurnButton != null) endTurnButton.onClick.AddListener(EndTurn);
            RefreshEndTurnButton();
        }

        private void OnDisable()
        {
            if (endTurnButton != null) endTurnButton.onClick.RemoveListener(EndTurn);
            RefreshEndTurnButton();
        }

        private void Update() => turns?.Tick(Time.time);

        public void EndTurn()
        {
            if (!isActiveAndEnabled || Phase != BattlePhase.PlayerTurn || resolver.PlayingCard) return;
            statusLabel.text = "";
            nextEnemy = 0;
            expireVulnerable = Player.Combatant.VulnerableTurns > 0;
            turns.EndPlayerTurn(Time.time);
        }

        public void InitializeBattle()
        {
            ReleaseState();
            cards.Clear();
            foreach (var card in cardDefinitions)
                if (card != null && !string.IsNullOrEmpty(card.Id)) cards.TryAdd(card.Id, card);
            if (playerView == null || enemyView == null || intentView == null
                || energyLabel == null || statusLabel == null || endTurnButton == null)
            {
                Fail("BattleSetup: view references are missing. Check the Inspector.");
                return;
            }
            playerView.gameObject.SetActive(false);
            enemyView.gameObject.SetActive(false);
            intentView.Clear();
            energyLabel.text = "ENERGY  --";
            if (character == null || !character.IsValid)
            {
                Fail("BattleSetup: assign a valid character definition.");
                return;
            }
            if (enemyPool == null || !enemyPool.TryPick(out var selected))
            {
                Fail("BattleSetup: enemy pool has no valid candidates.");
                return;
            }

            Player = new PlayerBattleState(character);
            if (runState != null) Piles = new CardPileState(runState.Deck);
            playerView.gameObject.SetActive(true);
            playerView.Bind(character.DisplayName, character.Portrait, Player.Combatant);
            BindEnemies(selected);
            resolver = new CombatResolver();
            resolver.CardPlayed += OnCardPlayed;
            resolver.DamageDealt += OnDamage;
            turns = new BattleTurns(Player, Piles);
            turns.PhaseChanged += RefreshEndTurnButton;
            turns.ResolveNextEnemy = ResolveNextEnemy;
            PlanEnemyActions();
            Player.Changed += RefreshEnergy;
            Player.Combatant.Changed += CheckBattleResult;
            statusLabel.text = "";
            turns.BeginPlayerTurn();
            Initialized?.Invoke();
        }

        private void OnCardPlayed(CardDefinition card) => CardPlayed?.Invoke(card);

        private void BindEnemies(EnemyDefinition first)
        {
            // Clone before Bind creates runtime tooltips and listeners. Reuse slots on reset.
            if (enemySlots.Count == 0)
            {
                intentView.BindTarget(enemyView);
                enemySlots.Add(enemyView);
                for (int i = 1; i < MaxEnemies; i++)
                {
                    var copy = Instantiate(enemyView, enemyView.transform.parent, false);
                    copy.name = $"Enemy {i + 1}";
                    copy.transform.SetSiblingIndex(enemyView.transform.GetSiblingIndex() + i);
                    enemySlots.Add(copy);
                }
            }

            AddEnemy(first);
            foreach (var definition in additionalEnemies)
            {
                if (opponents.Count == MaxEnemies) break;
                if (definition != null && definition.IsValid) AddEnemy(definition);
            }
            for (int i = 0; i < opponents.Count; i++)
            {
                var rect = (RectTransform)opponents[i].View.transform;
                float x = opponents.Count switch
                {
                    1 => .75f,
                    2 => .60f + i * .22f,
                    _ => .52f + i * .17f
                };
                // Keep names above the hand fan, accounting for the smaller three-enemy layout.
                float y = opponents.Count switch { 2 => .55f, 3 => .51f, _ => .48f };
                rect.anchorMin = rect.anchorMax = new Vector2(x, y);
                rect.anchoredPosition = Vector2.zero;
                rect.localScale = Vector3.one * (opponents.Count == 3 ? .8f : 1f);
            }
        }

        private void AddEnemy(EnemyDefinition definition)
        {
            var view = enemySlots[opponents.Count];
            var intent = view.GetComponentInChildren<EnemyIntentView>(true);
            var opponent = new EnemyCombatant(definition, view, intent);
            opponents.Add(opponent);
            view.gameObject.SetActive(true);
            view.Bind(definition.DisplayName, definition.Portrait, opponent.State);
            view.Portrait.color = definition.Tint;
            intent.BindTarget(view);
            opponent.State.Changed += CheckBattleResult;
        }

        private bool ResolveNextEnemy()
        {
            while (nextEnemy < opponents.Count)
            {
                var opponent = opponents[nextEnemy++];
                if (!opponent.Alive) continue;
                resolver.ResolveEnemyAction(opponent.Action, opponent.State, Player.Combatant);
                if (Phase != BattlePhase.EnemyTurn) return true;
                if (opponent.Alive) opponent.CompleteAction();
                break;
            }

            while (nextEnemy < opponents.Count && !opponents[nextEnemy].Alive) nextEnemy++;
            if (nextEnemy < opponents.Count) return false;

            // Vulnerability lasts a whole enemy phase, regardless of group size.
            if (expireVulnerable) Player.Combatant.TickVulnerable();
            PlanEnemyActions();
            return true;
        }

        private void PlanEnemyActions()
        {
            int alive = 0;
            foreach (var opponent in opponents)
                if (opponent.Alive) alive++;
            foreach (var opponent in opponents)
                if (opponent.Alive) opponent.Plan(alive == 1 && opponents.Count > 1);
            RefreshIntents();
        }

        private void RefreshIntents()
        {
            foreach (var opponent in opponents)
            {
                var action = opponent.Action;
                if (action == null) continue;
                int amount = action.Type == EnemyActionType.Attack
                    ? opponent.State.AttackDamage(action.Amount, Player.Combatant) : action.Amount;
                opponent.Intent.Show(action, amount);
            }
        }

        private void CheckBattleResult()
        {
            if (Phase == BattlePhase.Victory || Phase == BattlePhase.Defeat) return;
            bool anyAlive = false;
            foreach (var opponent in opponents)
            {
                if (opponent.Alive) anyAlive = true;
                else if (opponent.View.gameObject.activeSelf)
                {
                    opponent.ClearIntent();
                    opponent.View.gameObject.SetActive(false);
                }
            }

            if (Player.Combatant.CurrentHealth == 0 || !anyAlive)
            {
                bool victory = Player.Combatant.CurrentHealth > 0;
                turns.Finish(victory);
                foreach (var opponent in opponents) opponent.ClearIntent();
                statusLabel.text = victory ? "승리" : "패배";
            }
            else if (Phase == BattlePhase.PlayerTurn || Phase == BattlePhase.EnemyTurn)
                RefreshIntents();
        }

        private void RefreshEndTurnButton()
        {
            if (endTurnButton != null)
                endTurnButton.interactable = isActiveAndEnabled && Phase == BattlePhase.PlayerTurn;
        }

        private void RefreshEnergy() => energyLabel.text = string.Format(energyFormat, Player.CurrentEnergy, Player.BaseEnergy);
        private void Fail(string message)
        {
            if (statusLabel != null) statusLabel.text = message;
            Debug.LogError(message, this);
        }
        private void ReleaseState()
        {
            if (turns != null)
            {
                turns.PhaseChanged -= RefreshEndTurnButton;
                turns.ResolveNextEnemy = null;
                turns = null;
            }
            if (resolver != null)
            {
                resolver.CardPlayed -= OnCardPlayed;
                resolver.DamageDealt -= OnDamage;
                resolver = null;
            }
            foreach (var opponent in opponents)
            {
                opponent.State.Changed -= CheckBattleResult;
                if (opponent.View == null) continue;
                opponent.View.Unbind();
                opponent.View.gameObject.SetActive(false);
            }
            opponents.Clear();
            RefreshEndTurnButton();
            if (Player != null)
            {
                Player.Changed -= RefreshEnergy;
                Player.Combatant.Changed -= CheckBattleResult;
            }
            if (playerView != null) playerView.Unbind();
            Player = null;
            Piles = null;
        }
        private void OnDestroy() => ReleaseState();
    }
}
