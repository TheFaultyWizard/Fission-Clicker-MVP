using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // everything that gets saved for a player (no database yet, it just lives in memory)
    public class GameState
    {
        public Dictionary<Currency, BigDouble> CurrencyAmounts { get; } =
            new Dictionary<Currency, BigDouble>();

        public Dictionary<string, int> UpgradeLevels { get; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public List<GridPoint> ActivePoints { get; } = new List<GridPoint>();

        public List<string> RecentEvents { get; } = new List<string>();

        public bool AntiCurrencyUnlocked { get; set; }

        public GameState()
        {
            foreach (var currency in Enum.GetValues<Currency>())
            {
                CurrencyAmounts[currency] = BigDouble.Zero;
            }
        }

        public int GetUpgradeLevel(string upgradeId)
        {
            return UpgradeLevels.TryGetValue(upgradeId, out var level) ? level : 0;
        }
    }
}
