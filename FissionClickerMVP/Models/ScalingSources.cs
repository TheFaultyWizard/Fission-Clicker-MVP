using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // the outside values an upgrade effect can scale with, through "source" in the json
    // a source can be: a currency name ("neutrons"), "totalUpgradeLevels", or any stat id ("gridSize")
    public class ScalingSources
    {
        public const string TotalUpgradeLevels = "totalUpgradeLevels";

        private readonly IReadOnlyDictionary<Currency, BigDouble> currencyAmounts;
        private readonly int totalUpgradeLevels;

        public ScalingSources(
            IReadOnlyDictionary<Currency, BigDouble> currencyAmounts,
            IReadOnlyDictionary<string, int> upgradeLevels)
        {
            this.currencyAmounts = currencyAmounts;
            totalUpgradeLevels = upgradeLevels.Values.Sum();
        }

        public BigDouble Resolve(string source, StatBlock stats)
        {
            if (string.Equals(source, TotalUpgradeLevels, StringComparison.OrdinalIgnoreCase))
            {
                return totalUpgradeLevels;
            }

            if (CurrencyGroups.TryParse(source, out var currency))
            {
                return currencyAmounts.TryGetValue(currency, out var amount) ? amount : BigDouble.Zero;
            }

            return stats.Get(source);
        }
    }
}
