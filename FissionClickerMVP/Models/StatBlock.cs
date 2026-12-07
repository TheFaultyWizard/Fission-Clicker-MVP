using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // a bag of named numbers, final value = ((base + flat bonuses) * multipliers) ^ powers, unless overridden
    // it gets rebuilt from scratch whenever upgrades change so nothing ever drifts
    public class StatBlock
    {
        private class StatEntry
        {
            public BigDouble BaseValue = BigDouble.Zero;
            public BigDouble FlatBonus = BigDouble.Zero;
            public BigDouble Multiplier = BigDouble.One;
            public BigDouble Power = BigDouble.One;
            public BigDouble? OverrideValue = null;
        }

        private readonly Dictionary<string, StatEntry> statEntries =
            new Dictionary<string, StatEntry>(StringComparer.OrdinalIgnoreCase);

        public static StatBlock CreateDefault()
        {
            var statBlock = new StatBlock();

            statBlock.DefineBase(StatIds.ActivePointCount, 3);
            // starts small with big cells, the grid upgrade adds rows and columns and the cells shrink to fit
            statBlock.DefineBase(StatIds.GridSize, 5);
            statBlock.DefineBase(StatIds.LinesDrawn, 0);
            statBlock.DefineBase(StatIds.Combo, 1);
            statBlock.DefineBase(StatIds.ComboPerHit, 1);
            statBlock.DefineBase(StatIds.ComboOperation, (int)OperationTier.Multiply);

            statBlock.DefineBase(StatIds.ElectronsPerClick, 1);
            statBlock.DefineBase(StatIds.NeutronsPerClick, 0);
            statBlock.DefineBase(StatIds.ProtonsPerClick, 0);
            statBlock.DefineBase(StatIds.PositronsPerClick, 0);
            statBlock.DefineBase(StatIds.AntineutronsPerClick, 0);
            statBlock.DefineBase(StatIds.AntiprotonsPerClick, 0);

            statBlock.DefineBase(StatIds.GoldDotChance, 0);
            statBlock.DefineBase(StatIds.GoldDotMultiplier, 2);
            statBlock.DefineBase(StatIds.RedDotChance, 0);
            statBlock.DefineBase(StatIds.RedDotBonusPerDot, 0.1);
            statBlock.DefineBase(StatIds.BlueDotChance, 0);
            statBlock.DefineBase(StatIds.BlueDotCombo, 0.5);
            statBlock.DefineBase(StatIds.VioletDotChance, 0);
            statBlock.DefineBase(StatIds.VioletDotMultiplier, 1.5);

            return statBlock;
        }

        public void DefineBase(string statId, BigDouble baseValue)
        {
            GetOrCreateEntry(statId).BaseValue = baseValue;
        }

        public void AddFlat(string statId, BigDouble amount)
        {
            var entry = GetOrCreateEntry(statId);
            entry.FlatBonus = entry.FlatBonus + amount;
        }

        public void AddMultiplier(string statId, BigDouble factor)
        {
            var entry = GetOrCreateEntry(statId);
            entry.Multiplier = entry.Multiplier * factor;
        }

        // powers stack by multiplying, (x ^ a) ^ b = x ^ (a * b)
        public void AddPower(string statId, BigDouble power)
        {
            var entry = GetOrCreateEntry(statId);
            entry.Power = entry.Power * power;
        }

        public void SetOverride(string statId, BigDouble value)
        {
            GetOrCreateEntry(statId).OverrideValue = value;
        }

        public BigDouble Get(string statId)
        {
            if (!statEntries.TryGetValue(statId, out var entry))
            {
                return BigDouble.Zero;
            }

            if (entry.OverrideValue.HasValue)
            {
                return entry.OverrideValue.Value;
            }

            var value = (entry.BaseValue + entry.FlatBonus) * entry.Multiplier;
            return entry.Power == BigDouble.One ? value : BigDouble.Pow(value, entry.Power);
        }

        private StatEntry GetOrCreateEntry(string statId)
        {
            if (!statEntries.TryGetValue(statId, out var entry))
            {
                entry = new StatEntry();
                statEntries[statId] = entry;
            }

            return entry;
        }
    }
}
