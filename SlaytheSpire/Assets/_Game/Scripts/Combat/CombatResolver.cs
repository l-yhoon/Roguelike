using System;
using Roguelike.Cards;

namespace Roguelike.Combat
{
    internal sealed class CombatResolver
    {
        public event Action<CombatantState, int> DamageDealt;
        public event Action<CardDefinition> CardPlayed;
        public bool PlayingCard { get; private set; }

        public bool TryPlay(CardDefinition card, int index, CardPileState piles,
            PlayerBattleState player, CombatantState target)
        {
            if (PlayingCard || card == null || card.EffectCount == 0 || card.Cost < 0
                || card.Cost > player.CurrentEnergy || target == null || target.CurrentHealth == 0
                || index < 0 || index >= piles.Hand.Count || piles.Hand[index] != card.Id) return false;

            PlayingCard = true;
            try
            {
                player.SetEnergy(player.CurrentEnergy - card.Cost);
                piles.DiscardFromHand(index);
                CardPlayed?.Invoke(card);
                var hero = player.Combatant;
                for (int i = 0; i < card.EffectCount && hero.CurrentHealth > 0 && target.CurrentHealth > 0; i++)
                {
                    var effect = card.GetEffect(i);
                    switch (effect.Type)
                    {
                        case CardEffectType.Damage: Attack(hero, target, effect.Amount); break;
                        case CardEffectType.Block: hero.SetBlock(hero.Block + effect.Amount); break;
                        case CardEffectType.Vulnerable: target.AddVulnerable(effect.Amount); break;
                        case CardEffectType.Weak: target.AddWeak(effect.Amount); break;
                        case CardEffectType.Strength: hero.AddStrength(effect.Amount); break;
                    }
                }
                return true;
            }
            finally { PlayingCard = false; }
        }

        public void ResolveEnemyAction(EnemyAction action, CombatantState enemy, CombatantState hero)
        {
            enemy.SetBlock(0);
            if (enemy.CurrentHealth == 0 || hero.CurrentHealth == 0) return;
            if (action.Type == EnemyActionType.Attack) Attack(enemy, hero, action.Amount);
            if (hero.CurrentHealth == 0) return;
            // An incoming debuff must survive until the next enemy action.
            hero.TickVulnerable();
            switch (action.Type)
            {
                case EnemyActionType.Block: enemy.SetBlock(action.Amount); break;
                case EnemyActionType.Weak: hero.AddWeak(action.Amount); break;
                case EnemyActionType.Vulnerable: hero.AddVulnerable(action.Amount); break;
                case EnemyActionType.Strength: enemy.AddStrength(action.Amount); break;
            }
            enemy.TickWeak();
            enemy.TickVulnerable();
        }

        private void Attack(CombatantState attacker, CombatantState target, int amount)
        {
            int before = target.CurrentHealth;
            target.TakeDamage(attacker.AttackDamage(amount, target));
            int lost = before - target.CurrentHealth;
            if (lost > 0) DamageDealt?.Invoke(target, lost);
        }
    }
}
