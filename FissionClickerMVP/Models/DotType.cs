namespace FissionClickerMVP.Models
{
    // the colour of a dot decides what it does when hit
    // normal: plain reward
    // gold:   reward x goldDotMultiplier
    // red:    reward x (1 + redDotBonusPerDot for every other dot on the grid)
    // blue:   adds blueDotCombo extra combo when a line reaches it
    // violet: multiplies everything earned in the same click by violetDotMultiplier
    public enum DotType
    {
        Normal,
        Gold,
        Red,
        Blue,
        Violet
    }

    public readonly record struct ActiveDot(GridPoint Point, DotType Type);

    public static class DotTypes
    {
        // which stat holds the spawn chance (0 to 1) for each special colour, checked in this order
        // to add a colour: add it to the enum, give it a chance stat here, a css colour, and an effect in scoringservice
        public static readonly (DotType Type, string ChanceStat)[] SpawnChances =
        {
            (DotType.Gold, StatIds.GoldDotChance),
            (DotType.Red, StatIds.RedDotChance),
            (DotType.Blue, StatIds.BlueDotChance),
            (DotType.Violet, StatIds.VioletDotChance)
        };

        public static string GetLabel(DotType type)
        {
            return type.ToString().ToLowerInvariant();
        }
    }
}
