using Roguelike.UI;

namespace Roguelike.Combat
{
    public sealed class EnemyCombatant
    {
        private readonly int[] availableFrom;
        private int rotation;
        private int planned = -1;
        private int actionsTaken;

        public EnemyDefinition Definition { get; }
        public CombatantView View { get; }
        public EnemyIntentView Intent { get; }
        public CombatantState State { get; }
        public bool Alive => State.CurrentHealth > 0;
        public EnemyAction Action => planned < 0 ? null : Definition.GetAction(planned);

        internal EnemyCombatant(EnemyDefinition definition, CombatantView view, EnemyIntentView intent)
        {
            Definition = definition;
            View = view;
            Intent = intent;
            State = new CombatantState(definition.MaxHealth);
            availableFrom = new int[definition.ActionCount];
        }

        // Conditional actions interrupt but never advance the normal rotation.
        internal void Plan(bool lastSurvivor)
        {
            for (int i = 0; i < Definition.ActionCount; i++)
            {
                if (actionsTaken < availableFrom[i]) continue;
                var condition = Definition.GetAction(i).Condition;
                if ((condition == EnemyCondition.LastSurvivor && lastSurvivor)
                    || (condition == EnemyCondition.HalfHealthOrLess && State.CurrentHealth <= State.MaxHealth / 2))
                {
                    planned = i;
                    return;
                }
            }
            while (Definition.GetAction(rotation).Condition != EnemyCondition.Rotation)
                rotation = (rotation + 1) % Definition.ActionCount;
            planned = rotation;
        }

        internal void CompleteAction()
        {
            actionsTaken++;
            if (Action.Condition == EnemyCondition.Rotation)
                rotation = (planned + 1) % Definition.ActionCount;
            else
                availableFrom[planned] = Action.OncePerBattle ? int.MaxValue
                    : (int)System.Math.Min(int.MaxValue, (long)actionsTaken + Action.Cooldown);
            ClearIntent();
        }

        internal void ClearIntent()
        {
            planned = -1;
            Intent.Clear();
        }
    }
}
