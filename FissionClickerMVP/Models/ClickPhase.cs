using BreakInfinity;

namespace FissionClickerMVP.Models
{
    // everything that happened during one click: the dots hit, the lines drawn and the combo built up
    // dots are only removed and refilled after the phase is over
    public class ClickPhase
    {
        public List<ActiveDot> HitDots { get; } = new List<ActiveDot>();
        public HashSet<GridPoint> HitPoints { get; } = new HashSet<GridPoint>();

        // every cell each line passed over, in order, so the page can flash them
        public List<List<GridPoint>> Lines { get; } = new List<List<GridPoint>>();

        public BigDouble ComboCount { get; set; } = BigDouble.One;

        public void Hit(ActiveDot dot)
        {
            if (HitPoints.Add(dot.Point))
            {
                HitDots.Add(dot);
            }
        }

        public bool WasHit(GridPoint point)
        {
            return HitPoints.Contains(point);
        }
    }
}
