namespace FissionClickerMVP.Models
{
    // every tweakable number in the game has an id here (or is made up on the fly in json)
    public static class StatIds
    {
        public const string ActivePointCount = "activePointCount";
        public const string GridSize = "gridSize";

        // linesDrawn: above 0 turns on lines, which build the combo (combo and lines are one upgrade)
        // combo: the count every phase starts at, each dot a line reaches adds comboPerHit
        // comboOperation: what the combo does to a click's total, see operationtier.cs
        public const string LinesDrawn = "linesDrawn";
        public const string Combo = "combo";
        public const string ComboPerHit = "comboPerHit";
        public const string ComboOperation = "comboOperation";

        // a gateway upgrade has to change one of these, that is what makes it a combo upgrade
        public static readonly string[] ComboStats = { LinesDrawn, Combo, ComboPerHit, ComboOperation };

        public const string ElectronsPerClick = "electronsPerClick";
        public const string NeutronsPerClick = "neutronsPerClick";
        public const string ProtonsPerClick = "protonsPerClick";
        public const string PositronsPerClick = "positronsPerClick";
        public const string AntineutronsPerClick = "antineutronsPerClick";
        public const string AntiprotonsPerClick = "antiprotonsPerClick";

        // dot colours, chances are 0 to 1, see dottype.cs for what each one does
        public const string GoldDotChance = "goldDotChance";
        public const string GoldDotMultiplier = "goldDotMultiplier";
        public const string RedDotChance = "redDotChance";
        public const string RedDotBonusPerDot = "redDotBonusPerDot";
        public const string BlueDotChance = "blueDotChance";
        public const string BlueDotCombo = "blueDotCombo";
        public const string VioletDotChance = "violetDotChance";
        public const string VioletDotMultiplier = "violetDotMultiplier";

        public static string PerClickFor(Currency currency)
        {
            var currencyName = currency.ToString();
            return char.ToLowerInvariant(currencyName[0]) + currencyName.Substring(1) + "PerClick";
        }
    }
}
