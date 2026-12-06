using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // a plain copy of everything that gets saved, passed between the game service and the database
    // keeps the game service from knowing anything about sqlite
    public class GameSaveData
    {
        public Dictionary<Currency, BigDouble> CurrencyAmounts { get; } =
            new Dictionary<Currency, BigDouble>();

        public Dictionary<string, int> UpgradeLevels { get; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }
}
