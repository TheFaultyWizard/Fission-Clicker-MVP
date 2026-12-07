using BreakInfinity;
using FissionClickerMVP.Models;

namespace FissionClickerMVP.Services
{
    public static class StatCalculator
    {
        // builds a fresh stat block from the owned upgrade levels, in two passes:
        // 1. for each owned upgrade: plain json effects, then the c# handler, then the in-json script
        // 2. effects with a "source" (cross-scaling), so they read stats after every plain effect is in
        public static StatBlock Compute(
            IEnumerable<UpgradeDefinition> definitions,
            IReadOnlyDictionary<string, int> upgradeLevels,
            ScalingSources sources)
        {
            var statBlock = StatBlock.CreateDefault();
            var ownedUpgrades = new List<(UpgradeDefinition Definition, int Level)>();

            foreach (var definition in definitions)
            {
                if (upgradeLevels.TryGetValue(definition.Id, out var level) && level > 0)
                {
                    ownedUpgrades.Add((definition, level));
                }
            }

            foreach (var (definition, level) in ownedUpgrades)
            {
                foreach (var effect in definition.Effects.Where(effect => effect.Source == null))
                {
                    ApplyEffect(statBlock, effect, level);
                }

                var context = new UpgradeApplyContext(statBlock, level, definition, sources);
                definition.ResolvedHandler?.Apply(context);
                definition.CompiledScript?.Invoke(context);
            }

            foreach (var (definition, level) in ownedUpgrades)
            {
                foreach (var effect in definition.Effects.Where(effect => effect.Source != null))
                {
                    ApplyScaledEffect(statBlock, effect, level, sources);
                }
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
                case "power":
                    statBlock.AddPower(effect.Stat, BigDouble.Pow(effect.PerLevel, (double)level));
                    break;
                case "set":
                    statBlock.SetOverride(effect.Stat, effect.PerLevel);
                    break;
            }
        }

        // amount = perlevel * level * transform(source), multiply and power use 1 + amount
        private static void ApplyScaledEffect(StatBlock statBlock, UpgradeEffect effect, int level, ScalingSources sources)
        {
            var sourceValue = Transform(sources.Resolve(effect.Source!, statBlock), effect.Transform);
            var amount = effect.PerLevel * (double)level * sourceValue;

            switch (effect.Mode.ToLowerInvariant())
            {
                case "add":
                    statBlock.AddFlat(effect.Stat, amount);
                    break;
                case "multiply":
                    statBlock.AddMultiplier(effect.Stat, BigDouble.One + amount);
                    break;
                case "power":
                    statBlock.AddPower(effect.Stat, BigDouble.One + amount);
                    break;
                case "set":
                    statBlock.SetOverride(effect.Stat, amount);
                    break;
            }
        }

        public static readonly string[] ValidTransforms = { "none", "log10", "sqrt" };

        private static BigDouble Transform(BigDouble value, string transform)
        {
            if (value < BigDouble.Zero)
            {
                value = BigDouble.Zero;
            }

            switch (transform.ToLowerInvariant())
            {
                case "log10":
                    // log10(1 + x) so 0 gives 0 and it never goes negative
                    return BigDouble.Log10(value + BigDouble.One);
                case "sqrt":
                    return BigDouble.Sqrt(value);
                default:
                    return value;
            }
        }
    }
}
