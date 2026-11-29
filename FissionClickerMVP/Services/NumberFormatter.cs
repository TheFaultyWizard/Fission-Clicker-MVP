using System.Globalization;
using BreakInfinity;

namespace FissionClickerMVP.Services
{
    public static class NumberFormatter
    {
        public static string Format(BigDouble value)
        {
            // small numbers read nicer as plain numbers, big ones use the library's own notation
            if (value < 1000000)
            {
                var roundedValue = Math.Round(value.ToDouble(), 2);
                return roundedValue.ToString("0.##", CultureInfo.InvariantCulture);
            }

            return value.ToString();
        }
    }
}
