using BreakInfinity;
using FissionClickerMVP.Models;

namespace FissionClickerMVP.Services
{
    // register any of these in program.cs to tweak rewards, they run in registration order on a phase's final totals
    public interface IRewardModifier
    {
        BigDouble ModifyReward(Currency currency, BigDouble reward, StatBlock stats);
    }

    // works out rewards: each dot hit gives its own reward, a click phase adds them all up,
    // then the violet dots and the combo are applied to the total
    public class ScoringService
    {
        private readonly IEnumerable<IRewardModifier> rewardModifiers;

        public ScoringService(IEnumerable<IRewardModifier> rewardModifiers)
        {
            this.rewardModifiers = rewardModifiers;
        }

        // reward for one dot = per click stat * the dot's colour multiplier
        public Dictionary<Currency, BigDouble> CalculateHitReward(StatBlock stats, DotType dotType, int otherDotCount)
        {
            var rewards = new Dictionary<Currency, BigDouble>();
            var dotMultiplier = GetDotMultiplier(stats, dotType, otherDotCount);

            foreach (var currency in Enum.GetValues<Currency>())
            {
                var reward = stats.Get(StatIds.PerClickFor(currency)) * dotMultiplier;

                if (reward > BigDouble.Zero)
                {
                    rewards[currency] = reward;
                }
            }

            return rewards;
        }

        // the phase total (all hits added together) * violet multiplier, then the combo operation,
        // then rounded down to a whole amount (currencies are always whole)
        public Dictionary<Currency, BigDouble> FinishPhase(
            StatBlock stats,
            Dictionary<Currency, BigDouble> phaseTotals,
            BigDouble comboCount,
            int violetHits)
        {
            var finalRewards = new Dictionary<Currency, BigDouble>();
            var violetMultiplier = BigDouble.Pow(stats.Get(StatIds.VioletDotMultiplier), (double)violetHits);
            var comboOperation = GetComboOperation(stats);

            foreach (var totalEntry in phaseTotals)
            {
                var reward = ApplyCombo(totalEntry.Value * violetMultiplier, comboCount, comboOperation);

                foreach (var rewardModifier in rewardModifiers)
                {
                    reward = rewardModifier.ModifyReward(totalEntry.Key, reward, stats);
                }

                reward = CurrencyMath.ToWhole(reward);

                if (reward > BigDouble.Zero)
                {
                    finalRewards[totalEntry.Key] = reward;
                }
            }

            return finalRewards;
        }

        // combo starts at multiply and never goes below it
        public static OperationTier GetComboOperation(StatBlock stats)
        {
            return stats.Get(StatIds.ComboOperation) >= (int)OperationTier.Power
                ? OperationTier.Power
                : OperationTier.Multiply;
        }

        private static BigDouble ApplyCombo(BigDouble total, BigDouble comboCount, OperationTier operation)
        {
            switch (operation)
            {
                case OperationTier.Power:
                    return BigDouble.Pow(total, comboCount);
                default:
                    return total * comboCount;
            }
        }

        private static BigDouble GetDotMultiplier(StatBlock stats, DotType dotType, int otherDotCount)
        {
            switch (dotType)
            {
                case DotType.Gold:
                    return stats.Get(StatIds.GoldDotMultiplier);
                case DotType.Red:
                    return BigDouble.One + stats.Get(StatIds.RedDotBonusPerDot) * (double)otherDotCount;
                default:
                    // blue and violet work on the whole phase instead, so their own hit is a normal one
                    return BigDouble.One;
            }
        }
    }
}
