using BreakInfinity;
using FissionClickerMVP.Models;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;

namespace FissionClickerMVP.Services
{
    // register any of these in program.cs to tweak rewards, they run in registration order
    public interface IRewardModifier
    {
        BigDouble ModifyReward(Currency currency, BigDouble reward, StatBlock stats);
    }

    public class ScoringService
    {
        private readonly IEnumerable<IRewardModifier> rewardModifiers;
        public static List<SpecialUpgrade> SpecialUpgrades { get; } = new();

        private static readonly ScriptOptions SpecialUpgradeScriptOptions = ScriptOptions.Default
            .AddReferences(typeof(BigDouble).Assembly, typeof(Currency).Assembly)
            .AddImports("System", "BreakInfinity", "FissionClickerMVP.Models");

        public ScoringService(IEnumerable<IRewardModifier> rewardModifiers)
        {
            this.rewardModifiers = rewardModifiers;
        }

        public static void AddSpecialUpgrade(
            string id,
            string baseFunction,
            params BigDouble[] tierScales)
        {
            SpecialUpgrades.RemoveAll(upgrade =>
                string.Equals(upgrade.Id, id, StringComparison.OrdinalIgnoreCase));

            if (tierScales.Length == 0)
            {
                return;
            }

            var scriptText =
                "foreach (var tierScale in tierScales)\n" +
                "{\n" +
                baseFunction + "\n" +
                "}";

            var script = CSharpScript.Create(
                scriptText,
                SpecialUpgradeScriptOptions,
                typeof(SpecialUpgradeGlobals));

            var compileErrors = script.Compile()
                .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error)
                .Select(diagnostic => diagnostic.ToString())
                .ToList();

            if (compileErrors.Count > 0)
            {
                throw new InvalidOperationException(
                    $"special upgrade '{id}' did not compile: " + string.Join(" | ", compileErrors));
            }

            var scriptRunner = script.CreateDelegate();
            SpecialUpgrades.Add(new SpecialUpgrade(
                id,
                tierScales,
                globals => scriptRunner(globals).GetAwaiter().GetResult()));
        }

        public BigDouble CalculateSpecialUpgrades(Currency currency, BigDouble num, BigDouble currentElectrons)
        {
            var globals = new SpecialUpgradeGlobals
            {
                currency = currency,
                num = num,
                currentElectrons = currentElectrons
            };

            foreach (var specialUpgrade in SpecialUpgrades)
            {
                globals.tierScales = specialUpgrade.TierScales;
                specialUpgrade.Run(globals);
            }

            return globals.num.Round();
        }

        // reward = base per click * combo, then any modifiers get a go
        public Dictionary<Currency, BigDouble> CalculateClickReward(StatBlock stats, BigDouble currentElectrons)
        {
            var rewards = new Dictionary<Currency, BigDouble>();
            var comboMultiplier = stats.Get(StatIds.Combo);

            foreach (var currency in Enum.GetValues<Currency>())
            {
                var baseAmount = stats.Get(StatIds.PerClickFor(currency));
                var reward = CalculateSpecialUpgrades(currency, baseAmount * comboMultiplier, currentElectrons);

                foreach (var rewardModifier in rewardModifiers)
                {
                    reward = rewardModifier.ModifyReward(currency, reward, stats);
                }

                if (reward > BigDouble.Zero)
                {
                    rewards[currency] = reward;
                }
            }

            return rewards;
        }

        public class SpecialUpgradeGlobals
        {
            public Currency currency { get; set; }
            public BigDouble num { get; set; }
            public BigDouble currentElectrons { get; set; }
            public IReadOnlyList<BigDouble> tierScales { get; set; } = Array.Empty<BigDouble>();
        }

        public sealed class SpecialUpgrade
        {
            public string Id { get; }
            public IReadOnlyList<BigDouble> TierScales { get; }

            private readonly Action<SpecialUpgradeGlobals> run;

            public SpecialUpgrade(
                string id,
                IReadOnlyList<BigDouble> tierScales,
                Action<SpecialUpgradeGlobals> run)
            {
                Id = id;
                TierScales = tierScales;
                this.run = run;
            }

            public void Run(SpecialUpgradeGlobals globals)
            {
                run(globals);
            }
        }
    }
}
