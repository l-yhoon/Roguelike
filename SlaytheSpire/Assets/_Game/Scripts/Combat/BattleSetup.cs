using Roguelike.UI;
using UnityEngine;
using UnityEngine.UI;
using Roguelike.Core;
using Roguelike.Cards;

namespace Roguelike.Combat
{
    public enum BattlePhase { Inactive, PlayerTurn, EnemyTurn, Victory, Defeat }

    public sealed class BattleSetup : MonoBehaviour
    {
        private const int CardsPerTurn = 5;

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
        private bool playingCard;
        [SerializeField] private string energyFormat = "ENERGY  {0} / {1}";
        private int enemyActionIndex;
        private float enemyActionAt;
        private bool enemyActed;
        public int TurnNumber { get; private set; }
        public event System.Action<CardDefinition> CardPlayed;
        public event System.Action<Image, int> DamageShown;

        public string CharacterName => character == null ? "" : character.DisplayName;
        public CardPileState Piles { get; private set; }
        public event System.Action Initialized;
        public PlayerBattleState Player { get; private set; }
        public CombatantState Enemy { get; private set; }
        public EnemyDefinition SelectedEnemy { get; private set; }
        public EnemyAction CurrentEnemyAction { get; private set; }
        public BattlePhase Phase { get; private set; }
        public Image EnemyPortrait => enemyView.Portrait;
        public Image PlayerPortrait => playerView.Portrait;

        public CardDefinition FindCard(string id)
        {
            foreach (var card in cardDefinitions)
                if (card != null && card.Id == id) return card;
            return null;
        }

        public void ShowCardPrompt(string message)
        {
            if (Phase == BattlePhase.PlayerTurn) statusLabel.text = message;
        }

        public bool TryPlayCard(int index, CombatantState target)
        {
            if (playingCard || !isActiveAndEnabled || Phase != BattlePhase.PlayerTurn || Piles == null
                || index < 0 || index >= Piles.Hand.Count) return false;
            var card = FindCard(Piles.Hand[index]);
            if (card == null || card.EffectCount == 0 || card.Cost < 0 || card.Cost > Player.CurrentEnergy
                || target != (card.TargetsEnemy ? Enemy : Player.Combatant)) return false;

            playingCard = true;
            try
            {
                Player.SetEnergy(Player.CurrentEnergy - card.Cost);
                Piles.DiscardFromHand(index);
                CardPlayed?.Invoke(card);
                for (int i = 0; i < card.EffectCount && Phase == BattlePhase.PlayerTurn; i++)
                {
                    var effect = card.GetEffect(i);
                    switch (effect.Type)
                    {
                        case CardEffectType.Damage:
                            Attack(Player.Combatant, Enemy, EnemyPortrait, effect.Amount);
                            break;
                        case CardEffectType.Block:
                            Player.Combatant.SetBlock(Player.Combatant.Block + effect.Amount);
                            break;
                        case CardEffectType.Vulnerable:
                            Enemy.AddVulnerable(effect.Amount);
                            break;
                        case CardEffectType.Weak:
                            Enemy.AddWeak(effect.Amount);
                            break;
                        case CardEffectType.Strength:
                            Player.Combatant.AddStrength(effect.Amount);
                            break;
                    }
                }
                return true;
            }
            finally { playingCard = false; }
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

        private void Update()
        {
            if (Phase != BattlePhase.EnemyTurn || Time.time < enemyActionAt) return;
            if (enemyActed)
            {
                BeginPlayerTurn();
                return;
            }
            enemyActed = true;
            enemyActionAt = Time.time + .55f;
            ResolveEnemyTurn();
        }

        private void Attack(CombatantState attacker, CombatantState target, Image portrait, int amount)
        {
            int before = target.CurrentHealth;
            target.TakeDamage(attacker.AttackDamage(amount, target));
            int lost = before - target.CurrentHealth;
            if (lost > 0) DamageShown?.Invoke(portrait, lost);
        }

        public void EndTurn()
        {
            if (playingCard || !isActiveAndEnabled || Phase != BattlePhase.PlayerTurn) return;

            statusLabel.text = "";
            enemyActed = false;
            enemyActionAt = Time.time + .85f;
            SetPhase(BattlePhase.EnemyTurn);
            if (Player.Combatant.WeakTurns > 0) Player.Combatant.AddWeak(-1);
            Piles?.DiscardHand();
        }

        public void InitializeBattle()
        {
            ReleaseState();
            TurnNumber = 0;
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
            intentView.BindTarget(enemyView);
            enemyActionIndex = 0;
            ShowEnemyAction();
            Player.Changed += RefreshEnergy;
            Player.Combatant.Changed += CheckBattleResult;
            Enemy.Changed += CheckBattleResult;
            statusLabel.text = "";
            BeginPlayerTurn();
            Initialized?.Invoke();
        }

        private void BeginPlayerTurn()
        {
            if (Phase != BattlePhase.Inactive && Phase != BattlePhase.EnemyTurn) return;

            Player.Combatant.SetBlock(0);
            if (Phase == BattlePhase.Victory || Phase == BattlePhase.Defeat) return;

            Player.SetEnergy(Player.BaseEnergy);
            if (Phase == BattlePhase.Inactive || Phase == BattlePhase.EnemyTurn)
            {
                TurnNumber++;
                SetPhase(BattlePhase.PlayerTurn);
                Piles?.Draw(CardsPerTurn);
            }
        }

        private void ResolveEnemyTurn()
        {
            Enemy.SetBlock(0);
            if (Phase != BattlePhase.EnemyTurn) return;

            var action = CurrentEnemyAction;
            var hero = Player.Combatant;
            if (action.Type == EnemyActionType.Attack)
                Attack(Enemy, hero, PlayerPortrait, action.Amount);

            if (Phase != BattlePhase.EnemyTurn) return;

            // Tick existing vulnerability after the attack, before applying a new stack.
            if (hero.VulnerableTurns > 0) hero.AddVulnerable(-1);
            switch (action.Type)
            {
                case EnemyActionType.Block: Enemy.SetBlock(action.Amount); break;
                case EnemyActionType.Weak: hero.AddWeak(action.Amount); break;
                case EnemyActionType.Vulnerable: hero.AddVulnerable(action.Amount); break;
                case EnemyActionType.Strength: Enemy.AddStrength(action.Amount); break;
            }
            if (Phase != BattlePhase.EnemyTurn) return;
            if (Enemy.WeakTurns > 0) Enemy.AddWeak(-1);
            if (Enemy.VulnerableTurns > 0) Enemy.AddVulnerable(-1);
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
            SetPhase(result);
            CurrentEnemyAction = null;
            intentView.Clear();
            statusLabel.text = message;
        }

        private void SetPhase(BattlePhase phase)
        {
            Phase = phase;
            RefreshEndTurnButton();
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
            SetPhase(BattlePhase.Inactive);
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
