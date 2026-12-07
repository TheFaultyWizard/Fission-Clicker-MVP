using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // the live game for a player, currencies and upgrade levels get saved to the database
    public class GameState
    {
        public Dictionary<Currency, BigDouble> CurrencyAmounts { get; } =
            new Dictionary<Currency, BigDouble>();

        public Dictionary<string, int> UpgradeLevels { get; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public List<ActiveDot> ActivePoints { get; } = new List<ActiveDot>();

        // combo reached in the last click, shown in the event bar
        public BigDouble LastComboCount { get; set; } = BigDouble.One;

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
