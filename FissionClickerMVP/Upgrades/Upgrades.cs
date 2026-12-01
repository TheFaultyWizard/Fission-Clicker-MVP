using BreakInfinity;
using FissionClickerMVP.Models;
using FissionClickerMVP.Services;

namespace FissionClickerMVP.Upgrades
{
    // c# upgrades live here, any .cs file in this folder works
    // to add one: make a class with iupgradehandler, tag it with [upgradehandler("someid")],
    // then put "handler": "someid" on an upgrade in any json file in this folder
    //
    // apply runs every time stats are rebuilt, and only if the upgrade is owned (level 1 or more)
    // change stats through context.stats (addflat, addmultiplier, setoverride) and never touch the game state directly

    [UpgradeHandler("expandedGrid")]
    public class ExpandedGridHandler : IUpgradeHandler
    {
        public void Apply(UpgradeApplyContext context)
        {
            // each level adds one row and one column, so level 1 turns 10x10 into 11x11
            context.Stats.AddFlat(StatIds.GridSize, context.Level);
        }
    }

    [UpgradeHandler("electronPercentBooster")]
    public class ElectronPercentHandler : IUpgradeHandler
    {
        public void Apply(UpgradeApplyContext context)
        {
            var tierScales = Enumerable.Repeat(
                BigDouble.Parse("0.003"),
                context.Level)
                .ToArray();

            ScoringService.AddSpecialUpgrade(
                "electronPercentBooster",
                "if (currency == Currency.Electrons) " +
                "num += currentElectrons * tierScale;",
                tierScales);
        }
    }
}
