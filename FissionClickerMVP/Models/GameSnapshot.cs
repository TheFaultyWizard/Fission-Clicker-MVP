namespace FissionClickerMVP.Models
{
    // what the browser gets after every action, numbers are already formatted as text
    public class GameSnapshot
    {
        public int GridSize { get; set; }
        public List<ActiveDotView> ActivePoints { get; set; } = new List<ActiveDotView>();

        // only filled in on a click answer: the cells each line went over, the page flashes them
        public List<List<GridPoint>> TriggeredLines { get; set; } = new List<List<GridPoint>>();
        public List<CurrencyView> NormalCurrencies { get; set; } = new List<CurrencyView>();
        public List<CurrencyView> AntiCurrencies { get; set; } = new List<CurrencyView>();
        public bool ShowAntiCurrencies { get; set; }
        public string ComboText { get; set; } = "";
        public List<string> RecentEvents { get; set; } = new List<string>();
        public List<UpgradeCardView> Upgrades { get; set; } = new List<UpgradeCardView>();
    }

    public class ActiveDotView
    {
        public int Column { get; set; }
        public int Row { get; set; }
        public string Type { get; set; } = "";
    }

    public class CurrencyView
    {
        public string Label { get; set; } = "";
        public string Amount { get; set; } = "";
    }

    public class UpgradeCardView
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string LevelText { get; set; } = "";
        public string CostText { get; set; } = "";
        public string ValueText { get; set; } = "";
        public bool CanAfford { get; set; }
    }

    public class GameViewModel
    {
        public string InitialSnapshotJson { get; set; } = "";
    }

    public record ClickRequest(int Column, int Row);

    public record BuyRequest(string? UpgradeId);
}
