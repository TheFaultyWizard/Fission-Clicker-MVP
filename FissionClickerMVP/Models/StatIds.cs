namespace FissionClickerMVP.Models
{
    // every tweakable number in the game has an id here (or is made up on the fly in json)
    public static class StatIds
    {
        public const string ActivePointCount = "activePointCount";
        public const string GridSize = "gridSize";
        public const string Combo = "combo";

        public const string ElectronsPerClick = "electronsPerClick";
        public const string NeutronsPerClick = "neutronsPerClick";
        public const string ProtonsPerClick = "protonsPerClick";
        public const string PositronsPerClick = "positronsPerClick";
        public const string AntineutronsPerClick = "antineutronsPerClick";
        public const string AntiprotonsPerClick = "antiprotonsPerClick";
        
        public const string LinesDrawn = "linesDrawn";
        

        public static string PerClickFor(Currency currency)
        {
            var currencyName = currency.ToString();
            return char.ToLowerInvariant(currencyName[0]) + currencyName.Substring(1) + "PerClick";
        }
    }
}
