using BreakInfinity;
using FissionClickerMVP.Models;

namespace FissionClickerMVP.Services
{
    public static class StatCalculator
    {
        // builds a fresh stat block from the owned upgrade levels
        // order is: json effects, then the c# handler, then the in-json script
        public static StatBlock Compute(
            IEnumerable<UpgradeDefinition> definitions,
            IReadOnlyDictionary<string, int> upgradeLevels)
        {
            var statBlock = StatBlock.CreateDefault();

            foreach (var definition in definitions)
            {
                if (!upgradeLevels.TryGetValue(definition.Id, out var level) || level <= 0)
                {
                    continue;
                }

                foreach (var effect in definition.Effects)
                {
                    ApplyEffect(statBlock, effect, level);
                }

                var context = new UpgradeApplyContext(statBlock, level, definition);
                definition.ResolvedHandler?.Apply(context);
                definition.CompiledScript?.Invoke(context);
            }

            return statBlock;
        }

        private static void ApplyEffect(StatBlock statBlock, UpgradeEffect effect, int level)
        {
            switch (effect.Mode.ToLowerInvariant())
            {
                case "add":
                    statBlock.AddFlat(effect.Stat, effect.PerLevel * (double)level);
                    break;
                case "multiply":
                    statBlock.AddMultiplier(effect.Stat, BigDouble.Pow(effect.PerLevel, (double)level));
                    break;
                case "set":
                    statBlock.SetOverride(effect.Stat, effect.PerLevel);
                    break;
            }
        }
    }
}
