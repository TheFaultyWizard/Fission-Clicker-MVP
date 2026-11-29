namespace FissionClickerMVP.Models
{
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
    }
}
