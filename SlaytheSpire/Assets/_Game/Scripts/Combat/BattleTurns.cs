using System;
using Roguelike.Cards;

namespace Roguelike.Combat
{
    public enum BattlePhase { Inactive, PlayerTurn, EnemyTurn, Victory, Defeat }

    internal sealed class BattleTurns
    {
        private const int CardsPerTurn = 5;
        private const float EnemyLeadIn = .85f;
        private const float EnemyRecovery = .55f;
        private readonly PlayerBattleState player;
        private readonly CardPileState piles;
        private float nextActionAt;
        private bool enemyActed;

        public BattlePhase Phase { get; private set; }
        public int Number { get; private set; }
        public event Action PhaseChanged;
        public event Action EnemyActionDue;

        public BattleTurns(PlayerBattleState player, CardPileState piles)
        {
            this.player = player;
            this.piles = piles;
        }

        public void BeginPlayerTurn()
        {
            if (Phase != BattlePhase.Inactive && Phase != BattlePhase.EnemyTurn) return;
            var previous = Phase;
            player.Combatant.SetBlock(0);
            if (Phase != previous) return;
            player.SetEnergy(player.BaseEnergy);
            if (Phase != previous) return;
            Number++;
            SetPhase(BattlePhase.PlayerTurn);
            piles?.Draw(CardsPerTurn);
        }

        public void EndPlayerTurn(float now)
        {
            if (Phase != BattlePhase.PlayerTurn) return;
            enemyActed = false;
            nextActionAt = now + EnemyLeadIn;
            SetPhase(BattlePhase.EnemyTurn);
            player.Combatant.TickWeak();
            piles?.DiscardHand();
        }

        public void Tick(float now)
        {
            if (Phase != BattlePhase.EnemyTurn || now < nextActionAt) return;
            if (enemyActed)
            {
                BeginPlayerTurn();
                return;
            }
            enemyActed = true;
            nextActionAt = now + EnemyRecovery;
            EnemyActionDue?.Invoke();
        }

        public void Finish(bool victory) => SetPhase(victory ? BattlePhase.Victory : BattlePhase.Defeat);

        private void SetPhase(BattlePhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke();
        }
    }
}
