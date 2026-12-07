using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // policy: currency amounts are always whole numbers, every reward and cost goes through towhole
    // policy: an overflow never crashes, it becomes infinity
    public static class CurrencyMath
    {
        // floors to a whole number, but snaps float noise like 8.9999999999 up to 9 first
        // nan only comes out of infinity math (overflow), so it is treated as infinity
        public static BigDouble ToWhole(BigDouble value)
        {
            if (BigDouble.IsNaN(value))
            {
                return BigDouble.PositiveInfinity;
            }

            if (BigDouble.IsInfinity(value))
            {
                return value;
            }

            var rounded = BigDouble.Round(value);
            var tolerance = BigDouble.Max(BigDouble.One, BigDouble.Abs(value)) * 1e-9;

            if (BigDouble.Abs(value - rounded) <= tolerance)
            {
                return rounded;
            }

            return BigDouble.Floor(value);
        }

        // spending from an infinite amount leaves it infinite instead of turning into nan
        public static BigDouble Spend(BigDouble amount, BigDouble cost)
        {
            if (BigDouble.IsPositiveInfinity(amount))
            {
                return amount;
            }

            return ToWhole(BigDouble.Max(BigDouble.Zero, amount - cost));
        }
    }

    public enum Currency
    {
        Electrons,
        Neutrons,
        Protons,
        Positrons,
        Antineutrons,
        Antiprotons
    }

    public static class CurrencyGroups
    {
        // the top bar shows these three
        public static readonly Currency[] Normal =
        {
            Currency.Electrons, Currency.Neutrons, Currency.Protons
        };

        // the second bar shows these once any of them are owned
        public static readonly Currency[] Anti =
        {
            Currency.Positrons, Currency.Antineutrons, Currency.Antiprotons
        };

        public static string GetLabel(Currency currency)
        {
            return currency.ToString().ToLowerInvariant();
        }

        // matches by name only, so numbers like "1" are not treated as a currency
        public static bool TryParse(string name, out Currency currency)
        {
            foreach (var candidate in Enum.GetValues<Currency>())
            {
                if (string.Equals(candidate.ToString(), name, StringComparison.OrdinalIgnoreCase))
                {
                    currency = candidate;
                    return true;
                }
            }

            currency = default;
            return false;
        }
    }
}
