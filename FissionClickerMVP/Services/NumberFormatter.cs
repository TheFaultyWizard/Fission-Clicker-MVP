using System.Globalization;
using BreakInfinity;

namespace FissionClickerMVP.Services
{
    public static class NumberFormatter
    {
        private const double PlainLimit = 1000000;

        // under a million: plain number with up to 2 decimals (1234.5)
        // bigger: mantissa e exponent (1.23e45), and once the exponent itself is huge it gets the same treatment (1.23e4.56e78)
        public static string Format(BigDouble value)
        {
            if (BigDouble.IsNaN(value))
            {
                return "nan";
            }

            if (BigDouble.IsInfinity(value))
            {
                return value > BigDouble.Zero ? "infinity" : "-infinity";
            }

            if (BigDouble.Abs(value) < PlainLimit)
            {
                var roundedValue = Math.Round(value.ToDouble(), 2);
                return roundedValue.ToString("0.##", CultureInfo.InvariantCulture);
            }

            var mantissa = Math.Round(value.Mantissa, 2);
            var exponent = value.Exponent;

            // 9.996 rounds to 10.00, which belongs to the next power of ten
            if (Math.Abs(mantissa) >= 10)
            {
                mantissa /= 10;
                exponent += 1;
            }

            var exponentText = exponent < PlainLimit
                ? exponent.ToString("0", CultureInfo.InvariantCulture)
                : Format(new BigDouble(exponent));

            return mantissa.ToString("0.##", CultureInfo.InvariantCulture) + "e" + exponentText;
        }
    }
}
