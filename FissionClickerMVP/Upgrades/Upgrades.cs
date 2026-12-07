using FissionClickerMVP.Models;

namespace FissionClickerMVP.Upgrades
{
    // c# upgrades live here, any .cs file in this folder works
    // to add one: make a class with iupgradehandler, tag it with [upgradehandler("someid")],
    // then put "handler": "someid" on an upgrade in any json file in this folder
    //
    // apply runs every time stats are rebuilt, and only if the upgrade is owned (level 1 or more)
    // change stats through context.stats (addflat, addmultiplier, addpower, setoverride) and never touch the game state directly
    // context.sources.resolve("neutrons", context.stats) reads a currency, "totalUpgradeLevels" or a stat for cross-scaling
    //
    // most upgrades do not need c# at all: json effects cover add, multiply, power, set and scaling with a "source"

    [UpgradeHandler("expandedGrid")]
    public class ExpandedGridHandler : IUpgradeHandler
    {
        public void Apply(UpgradeApplyContext context)
        {
            // each level adds one row and one column, so level 1 turns 5x5 into 6x6
            context.Stats.AddFlat(StatIds.GridSize, context.Level);
        }
    }
}
