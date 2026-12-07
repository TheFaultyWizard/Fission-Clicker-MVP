namespace FissionClickerMVP.Models
{
    // the levels of operations upgrades can use, in order
    // policy: combo is always the gateway into the next level. one combo upgrade unlocks each level above add
    // (it says so with "unlocksOperation"), and every other upgrade at that level has to require it.
    // upgradelibrary checks this when the game starts.
    // the comboOperation stat uses these numbers too: 1 = multiply by the combo, 2 = raise to the combo
    public enum OperationTier
    {
        Add = 0,
        Multiply = 1,
        Power = 2
    }

    public static class OperationTiers
    {
        public static OperationTier Parse(string name, string upgradeId)
        {
            if (Enum.TryParse<OperationTier>(name, true, out var tier) && Enum.IsDefined(tier) && !char.IsDigit(name[0]))
            {
                return tier;
            }

            throw new InvalidOperationException($"upgrade '{upgradeId}' has an unknown operation '{name}'");
        }

        // the tier an effect mode works at, "set" counts as add
        public static OperationTier FromEffectMode(string mode)
        {
            switch (mode.ToLowerInvariant())
            {
                case "multiply":
                    return OperationTier.Multiply;
                case "power":
                    return OperationTier.Power;
                default:
                    return OperationTier.Add;
            }
        }

        public static string GetComboSymbol(OperationTier tier)
        {
            return tier == OperationTier.Power ? "^" : "x";
        }
    }
}
