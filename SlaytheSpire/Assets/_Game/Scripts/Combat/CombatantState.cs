using System;
using UnityEngine;

namespace Roguelike.Combat
{
    // Runtime values only. Never write combat changes back to a definition asset.
    public sealed class CombatantState
    {
        public int MaxHealth { get; }
        public int CurrentHealth { get; private set; }
        public int Block { get; private set; }
        public int VulnerableTurns { get; private set; }
        public int WeakTurns { get; private set; }
        public int Strength { get; private set; }
        public event Action Changed;

        public void AddVulnerable(int turns)
        {
            VulnerableTurns = AddClamped(VulnerableTurns, turns);
            Changed?.Invoke();
        }

        public void AddWeak(int turns)
        {
            WeakTurns = AddClamped(WeakTurns, turns);
            Changed?.Invoke();
        }

        public void AddStrength(int amount)
        {
            Strength = AddClamped(Strength, amount);
            Changed?.Invoke();
        }

        private static int AddClamped(int current, int amount) =>
            (int)Math.Max(0L, Math.Min(int.MaxValue, (long)current + amount));

        public int AttackDamage(int baseDamage, CombatantState target)
        {
            // Round only once, after all modifiers and before block.
            long damage = Math.Max(0L, (long)baseDamage + Strength);
            int weakFactor = WeakTurns > 0 ? 3 : 4;
            int vulnerableFactor = target.VulnerableTurns > 0 ? 3 : 2;
            return (int)Math.Min(int.MaxValue, damage * weakFactor * vulnerableFactor / 8);
        }

        public void TakeAttack(int damage)
        {
            if (damage <= 0) return;
            TakeDamage(VulnerableTurns > 0 ? (int)Math.Min(int.MaxValue, damage * 3L / 2) : damage);
        }

        public CombatantState(int maxHealth)
        {
            if (maxHealth <= 0) throw new ArgumentOutOfRangeException(nameof(maxHealth));
            MaxHealth = maxHealth;
            CurrentHealth = maxHealth;
        }

        public void SetHealth(int value)
        {
            CurrentHealth = Mathf.Clamp(value, 0, MaxHealth);
            Changed?.Invoke();
        }

        public void SetBlock(int value)
        {
            Block = Mathf.Max(0, value);
            Changed?.Invoke();
        }

        public void TakeDamage(int amount)
        {
            if (amount <= 0 || CurrentHealth == 0) return;

            int absorbed = Mathf.Min(Block, amount);
            Block -= absorbed;
            CurrentHealth = Mathf.Max(0, CurrentHealth - (amount - absorbed));
            Changed?.Invoke();
        }
    }

    public sealed class PlayerBattleState
    {
        public CombatantState Combatant { get; }
        public int BaseEnergy { get; }
        public int CurrentEnergy { get; private set; }
        public event Action Changed;

        public PlayerBattleState(CharacterDefinition definition)
        {
            if (definition == null || !definition.IsValid)
                throw new ArgumentException("A valid character definition is required.");
            Combatant = new CombatantState(definition.MaxHealth);
            BaseEnergy = definition.BaseEnergy;
            CurrentEnergy = BaseEnergy;
        }

        public void SetEnergy(int value)
        {
            CurrentEnergy = Mathf.Max(0, value);
            Changed?.Invoke();
        }
    }
}
