using System.Text.Json.Serialization;
using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // cost of the next level = floor(base * growth ^ currentlevel + additiveperlevel * currentlevel)
    public class CostFormula
    {
        public BigDouble Base { get; set; } = BigDouble.Zero;
        public BigDouble Growth { get; set; } = BigDouble.One;
        public BigDouble AdditivePerLevel { get; set; } = BigDouble.Zero;

        public BigDouble CostAtLevel(int currentLevel)
        {
            var scaledCost = Base * BigDouble.Pow(Growth, (double)currentLevel);
            var linearCost = AdditivePerLevel * (double)currentLevel;
            return BigDouble.Floor(scaledCost + linearCost);
        }
    }

    // one simple stat change, mode is "add", "multiply" or "set"
    // add: perlevel * level, multiply: perlevel ^ level, set: perlevel (while level > 0)
    public class UpgradeEffect
    {
        public string Stat { get; set; } = "";
        public string Mode { get; set; } = "add";
        public BigDouble PerLevel { get; set; } = BigDouble.One;
    }

    public class UpgradeDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";

        // leave out for unlimited levels
        public int? MaxLevel { get; set; }

        // keys are currency names like "electrons"
        public Dictionary<string, CostFormula> Costs { get; set; } = new Dictionary<string, CostFormula>();

        public List<UpgradeEffect> Effects { get; set; } = new List<UpgradeEffect>();

        // optional, id of a c# handler class
        public string? Handler { get; set; }

        // optional, lines of c# that run with stats and level available
        public List<string>? Script { get; set; }

        // which stat the card previews, defaults to the first effect's stat
        public string? ValueStat { get; set; }
        public string? ValueLabel { get; set; }

        // filled in by the library when it loads
        [JsonIgnore]
        public Dictionary<Currency, CostFormula> ParsedCosts { get; } = new Dictionary<Currency, CostFormula>();

        [JsonIgnore]
        public IUpgradeHandler? ResolvedHandler { get; set; }

        [JsonIgnore]
        public Action<UpgradeApplyContext>? CompiledScript { get; set; }

        public bool IsMaxedAt(int level)
        {
            return MaxLevel.HasValue && level >= MaxLevel.Value;
        }

        public Dictionary<Currency, BigDouble> GetCostsAtLevel(int level)
        {
            var costs = new Dictionary<Currency, BigDouble>();
            foreach (var costEntry in ParsedCosts)
            {
                costs[costEntry.Key] = costEntry.Value.CostAtLevel(level);
            }
            return costs;
        }
    }
}
