using BreakInfinity;
using FissionClickerMVP.Models;

namespace FissionClickerMVP.Services
{
    // register any of these in program.cs to tweak rewards, they run in registration order
    public interface IRewardModifier
    {
        BigDouble ModifyReward(Currency currency, BigDouble reward, StatBlock stats);
    }

    public class ScoringService
    {
        private readonly IEnumerable<IRewardModifier> rewardModifiers;

        public ScoringService(IEnumerable<IRewardModifier> rewardModifiers)
        {
            this.rewardModifiers = rewardModifiers;
        }

        // reward = base per click * combo, then any modifiers get a go
        public Dictionary<Currency, BigDouble> CalculateClickReward(StatBlock stats)
        {
            var rewards = new Dictionary<Currency, BigDouble>();
            var comboMultiplier = stats.Get(StatIds.Combo);

            foreach (var currency in Enum.GetValues<Currency>())
            {
                var baseAmount = stats.Get(StatIds.PerClickFor(currency));
                var reward = baseAmount * comboMultiplier;

                foreach (var rewardModifier in rewardModifiers)
                {
                    reward = rewardModifier.ModifyReward(currency, reward, stats);
                }

                if (reward > BigDouble.Zero)
                {
                    rewards[currency] = reward;
                }
            }

            return rewards;
        }
    }
}
