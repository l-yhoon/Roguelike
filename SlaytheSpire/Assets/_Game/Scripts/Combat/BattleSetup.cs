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
        private readonly List<CombatantView> opponents = new List<CombatantView>();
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
        private int enemyActionIndex;
        public int TurnNumber => turns?.Number ?? 0;
        public event System.Action<CardDefinition> CardPlayed;
        public event System.Action<Image, int> DamageShown;

        public string CharacterName => character == null ? "" : character.DisplayName;
        public CardPileState Piles { get; private set; }
        public event System.Action Initialized;
        public PlayerBattleState Player { get; private set; }
        public CombatantState Enemy { get; private set; }
        public EnemyDefinition SelectedEnemy { get; private set; }
        public EnemyAction CurrentEnemyAction { get; private set; }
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
            foreach (var view in opponents)
                if (view.Contains(position, camera)) return view;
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
            foreach (var view in opponents)
                if (view.State == target) return view;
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
            SelectedEnemy = selected;
            Enemy = new CombatantState(selected.MaxHealth);
            playerView.gameObject.SetActive(true);
            enemyView.gameObject.SetActive(true);
            playerView.Bind(character.DisplayName, character.Portrait, Player.Combatant);
            enemyView.Bind(selected.DisplayName, selected.Portrait, Enemy);
            opponents.Add(enemyView);
            resolver = new CombatResolver();
            resolver.CardPlayed += OnCardPlayed;
            resolver.DamageDealt += OnDamage;
            turns = new BattleTurns(Player, Piles);
            turns.PhaseChanged += RefreshEndTurnButton;
            turns.EnemyActionDue += ResolveEnemyTurn;
            intentView.BindTarget(enemyView);
            enemyActionIndex = 0;
            ShowEnemyAction();
            Player.Changed += RefreshEnergy;
            Player.Combatant.Changed += CheckBattleResult;
            Enemy.Changed += CheckBattleResult;
            statusLabel.text = "";
            turns.BeginPlayerTurn();
            Initialized?.Invoke();
        }

        private void OnCardPlayed(CardDefinition card) => CardPlayed?.Invoke(card);

        private void ResolveEnemyTurn()
        {
            resolver.ResolveEnemyAction(CurrentEnemyAction, Enemy, Player.Combatant);
            if (Phase != BattlePhase.EnemyTurn) return;
            enemyActionIndex = (enemyActionIndex + 1) % SelectedEnemy.ActionCount;
            ShowEnemyAction();
        }

        private void ShowEnemyAction()
        {
            CurrentEnemyAction = SelectedEnemy.GetAction(enemyActionIndex);
            RefreshIntent();
        }

        private void RefreshIntent()
        {
            var action = CurrentEnemyAction;
            int amount = action.Type == EnemyActionType.Attack
                ? Enemy.AttackDamage(action.Amount, Player.Combatant) : action.Amount;
            intentView.Show(action, amount);
        }

        private void CheckBattleResult()
        {
            if (Phase == BattlePhase.Victory || Phase == BattlePhase.Defeat) return;

            if (Player.Combatant.CurrentHealth == 0)
                FinishBattle(BattlePhase.Defeat, "패배");
            else if (Enemy.CurrentHealth == 0)
                FinishBattle(BattlePhase.Victory, "승리");
            else if (Phase == BattlePhase.PlayerTurn)
                RefreshIntent();
        }

        private void FinishBattle(BattlePhase result, string message)
        {
            turns.Finish(result == BattlePhase.Victory);
            CurrentEnemyAction = null;
            intentView.Clear();
            statusLabel.text = message;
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
                turns.EnemyActionDue -= ResolveEnemyTurn;
                turns = null;
            }
            if (resolver != null)
            {
                resolver.CardPlayed -= OnCardPlayed;
                resolver.DamageDealt -= OnDamage;
                resolver = null;
            }
            opponents.Clear();
            RefreshEndTurnButton();
            if (Player != null)
            {
                Player.Changed -= RefreshEnergy;
                Player.Combatant.Changed -= CheckBattleResult;
            }
            if (Enemy != null) Enemy.Changed -= CheckBattleResult;
            if (playerView != null) playerView.Unbind();
            if (enemyView != null) enemyView.Unbind();
            Player = null;
            Enemy = null;
            SelectedEnemy = null;
            CurrentEnemyAction = null;
            Piles = null;
        }
        private void OnDestroy() => ReleaseState();
    }
}
