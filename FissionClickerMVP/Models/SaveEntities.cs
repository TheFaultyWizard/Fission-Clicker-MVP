namespace FissionClickerMVP.Models
{
    // these are the rows in the sqlite database, one save slot owns its currencies and upgrades
    // to save something new: add a property (or a new child table) here, then fill it in gamesaverepository
    public class SaveSlot
    {
        public int Id { get; set; }
        public DateTime LastSavedUtc { get; set; }

        public List<SavedCurrency> Currencies { get; set; } = new List<SavedCurrency>();
        public List<SavedUpgrade> Upgrades { get; set; } = new List<SavedUpgrade>();
    }

    // bigdouble is stored as mantissa + exponent so huge numbers round trip exactly
    public class SavedCurrency
    {
        public int SaveSlotId { get; set; }

        // stored by name so reordering the currency enum never breaks old saves
        public string Currency { get; set; } = "";

        // the exponent is a double to match bigdouble, old saves stored as whole numbers still read fine
        public double Mantissa { get; set; }
        public double Exponent { get; set; }
    }

    public class SavedUpgrade
    {
        public int SaveSlotId { get; set; }
        public string UpgradeId { get; set; } = "";
        public int Level { get; set; }
    }
}
