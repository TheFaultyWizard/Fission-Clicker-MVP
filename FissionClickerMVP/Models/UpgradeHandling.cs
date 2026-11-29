namespace FissionClickerMVP.Models
{
    // what a c# upgrade (handler or in-json script) gets to work with
    // in a json script these two properties are usable directly: stats and level
    public class UpgradeApplyContext
    {
        public StatBlock Stats { get; }
        public int Level { get; }
        public UpgradeDefinition Definition { get; }

        public UpgradeApplyContext(StatBlock stats, int level, UpgradeDefinition definition)
        {
            Stats = stats;
            Level = level;
            Definition = definition;
        }
    }

    // implement this and tag the class with [upgradehandler("someid")], then put "handler": "someid" in the json
    public interface IUpgradeHandler
    {
        void Apply(UpgradeApplyContext context);
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class UpgradeHandlerAttribute : Attribute
    {
        public string HandlerId { get; }

        public UpgradeHandlerAttribute(string handlerId)
        {
            HandlerId = handlerId;
        }
    }
}
