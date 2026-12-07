using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // a bag of named numbers, final value = (base + flat bonuses) * multipliers, unless overridden
    // it gets rebuilt from scratch whenever upgrades change so nothing ever drifts
    public class StatBlock
    {
        private class StatEntry
        {
            public BigDouble BaseValue = BigDouble.Zero;
            public BigDouble FlatBonus = BigDouble.Zero;
            public BigDouble Multiplier = BigDouble.One;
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
            statBlock.DefineBase(StatIds.Combo, 1);

            statBlock.DefineBase(StatIds.ElectronsPerClick, 1);
            statBlock.DefineBase(StatIds.NeutronsPerClick, 0);
            statBlock.DefineBase(StatIds.ProtonsPerClick, 0);
            statBlock.DefineBase(StatIds.PositronsPerClick, 0);
            statBlock.DefineBase(StatIds.AntineutronsPerClick, 0);
            statBlock.DefineBase(StatIds.AntiprotonsPerClick, 0);
            
            statBlock.DefineBase(StatIds.LinesDrawn, 0);
            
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

            return (entry.BaseValue + entry.FlatBonus) * entry.Multiplier;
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
