using System;

namespace Roguelike.Combat
{
    internal sealed class CombatStatuses
    {
        public int Vulnerable { get; private set; }
        public int Weak { get; private set; }
        public int Strength { get; private set; }

        public void AddVulnerable(int turns) => Vulnerable = Add(Vulnerable, turns);
        public void AddWeak(int turns) => Weak = Add(Weak, turns);
        public void AddStrength(int amount) => Strength = Add(Strength, amount);

        private static int Add(int current, int amount) =>
            (int)Math.Max(0L, Math.Min(int.MaxValue, (long)current + amount));

        // Round once after both multipliers, before the target absorbs damage.
        public static int Damage(int baseDamage, CombatStatuses attacker, CombatStatuses target)
        {
            long damage = Math.Max(0L, (long)baseDamage + (attacker?.Strength ?? 0));
            int weakFactor = attacker?.Weak > 0 ? 3 : 4;
            int vulnerableFactor = target.Vulnerable > 0 ? 3 : 2;
            return (int)Math.Min(int.MaxValue, damage * weakFactor * vulnerableFactor / 8);
        }
    }
}
