using BreakInfinity;
using FissionClickerMVP.Models;

namespace FissionClickerMVP.Services
{
    // the one place that owns the game state, the browser only ever asks for things
    public class GameService
    {
        private const int MaxRecentEvents = 5;
        private const int MaxGridSize = 50;

        private readonly object stateLock = new object();
        private readonly GameState gameState = new GameState();
        private readonly UpgradeLibrary upgradeLibrary;
        private readonly ScoringService scoringService;
        private readonly Random random = new Random();
        private readonly Dictionary<string, string> valueTextCache = new Dictionary<string, string>();

        private StatBlock currentStats = StatBlock.CreateDefault();

        // set whenever something worth saving changes, the autosave service clears it
        private bool hasUnsavedChanges;

        public GameService(UpgradeLibrary upgradeLibrary, ScoringService scoringService)
        {
            this.upgradeLibrary = upgradeLibrary;
            this.scoringService = scoringService;

            RecomputeStats();
            FillActivePoints(Array.Empty<GridPoint>());
        }

        public GameSnapshot GetSnapshot()
        {
            lock (stateLock)
            {
                return BuildSnapshot();
            }
        }

        // ---------- saving ----------

        // replaces the currencies and upgrade levels with ones from the database
        public void LoadSave(GameSaveData saveData)
        {
            lock (stateLock)
            {
                foreach (var currency in Enum.GetValues<Currency>())
                {
                    gameState.CurrencyAmounts[currency] = saveData.CurrencyAmounts.TryGetValue(currency, out var amount)
                        ? CurrencyMath.ToWhole(amount)
                        : BigDouble.Zero;
                }

                gameState.UpgradeLevels.Clear();
                foreach (var upgradeEntry in saveData.UpgradeLevels)
                {
                    gameState.UpgradeLevels[upgradeEntry.Key] = upgradeEntry.Value;
                }

                gameState.ActivePoints.Clear();
                RecomputeStats();
                FillActivePoints(Array.Empty<GridPoint>());
                hasUnsavedChanges = false;
            }
        }

        // a copy of what needs saving, or null if nothing changed since the last call
        public GameSaveData? TakeSaveDataIfChanged()
        {
            lock (stateLock)
            {
                if (!hasUnsavedChanges)
                {
                    return null;
                }

                var saveData = new GameSaveData();

                foreach (var currencyEntry in gameState.CurrencyAmounts)
                {
                    saveData.CurrencyAmounts[currencyEntry.Key] = currencyEntry.Value;
                }

                foreach (var upgradeEntry in gameState.UpgradeLevels)
                {
                    saveData.UpgradeLevels[upgradeEntry.Key] = upgradeEntry.Value;
                }

                hasUnsavedChanges = false;
                return saveData;
            }
        }

        // used when a save fails so the next autosave tries again
        public void MarkUnsaved()
        {
            lock (stateLock)
            {
                hasUnsavedChanges = true;
            }
        }

        // ---------- clicking ----------

        // one click is one phase: hit dots, draw lines, build combo, then pay out once and refill the dots
        public GameSnapshot ClickCell(GridPoint clickedPoint)
        {
            lock (stateLock)
            {
                var startDot = FindDot(clickedPoint);

                // clicking an empty cell does nothing
                if (startDot == null)
                {
                    return BuildSnapshot();
                }

                var phase = RunClickPhase(startDot.Value);
                PayOutPhase(phase);

                // dots only refresh once the whole phase is done
                gameState.ActivePoints.RemoveAll(dot => phase.WasHit(dot.Point));
                FillActivePoints(phase.HitPoints);

                // currency based upgrades scale with the new amounts
                RecomputeStats();
                hasUnsavedChanges = true;

                var snapshot = BuildSnapshot();
                snapshot.TriggeredLines = phase.Lines;
                return snapshot;
            }
        }

        // lines upgrade (lines and combo are one upgrade): the clicked dot draws a line to a random edge,
        // the first dot the line reaches is hit, adds combo, and draws its own line, until a line reaches no dot
        private ClickPhase RunClickPhase(ActiveDot startDot)
        {
            var phase = new ClickPhase { ComboCount = currentStats.Get(StatIds.Combo) };
            phase.Hit(startDot);

            if (currentStats.Get(StatIds.LinesDrawn) <= BigDouble.Zero)
            {
                return phase;
            }

            var currentPoint = startDot.Point;

            // every pass hits a new dot or stops, so this always ends
            while (true)
            {
                var line = LinePoints(currentPoint);
                phase.Lines.Add(line);

                var reachedDot = line
                    .Skip(1)
                    .Select(FindDot)
                    .FirstOrDefault(dot => dot.HasValue && !phase.WasHit(dot.Value.Point));

                if (reachedDot == null)
                {
                    break;
                }

                var nextDot = reachedDot.Value;
                phase.Hit(nextDot);
                phase.ComboCount = phase.ComboCount + currentStats.Get(StatIds.ComboPerHit);

                if (nextDot.Type == DotType.Blue)
                {
                    phase.ComboCount = phase.ComboCount + currentStats.Get(StatIds.BlueDotCombo);
                }

                currentPoint = nextDot.Point;
            }

            return phase;
        }

        // all hits are added up first, then the violet dots and the combo are applied to the total
        private void PayOutPhase(ClickPhase phase)
        {
            var otherDotCount = gameState.ActivePoints.Count - 1;
            var phaseTotals = new Dictionary<Currency, BigDouble>();

            foreach (var dot in phase.HitDots)
            {
                var hitRewards = scoringService.CalculateHitReward(currentStats, dot.Type, otherDotCount);

                foreach (var rewardEntry in hitRewards)
                {
                    phaseTotals[rewardEntry.Key] = phaseTotals.TryGetValue(rewardEntry.Key, out var total)
                        ? total + rewardEntry.Value
                        : rewardEntry.Value;
                }
            }

            var violetHits = phase.HitDots.Count(dot => dot.Type == DotType.Violet);
            var finalRewards = scoringService.FinishPhase(currentStats, phaseTotals, phase.ComboCount, violetHits);
            var rewardTexts = new List<string>();

            foreach (var rewardEntry in finalRewards.OrderBy(entry => entry.Key))
            {
                gameState.CurrencyAmounts[rewardEntry.Key] =
                    gameState.CurrencyAmounts[rewardEntry.Key] + rewardEntry.Value;

                rewardTexts.Add($"+{NumberFormatter.Format(rewardEntry.Value)} {CurrencyGroups.GetLabel(rewardEntry.Key)}");
            }

            gameState.LastComboCount = phase.ComboCount;

            if (rewardTexts.Count > 0)
            {
                var hitText = phase.HitDots.Count == 1 ? "1 hit" : $"{phase.HitDots.Count} hits";
                AddRecentEvent($"{hitText}, {BuildComboText(phase.ComboCount)}: {string.Join(", ", rewardTexts)}");
            }
        }

        private ActiveDot? FindDot(GridPoint point)
        {
            foreach (var dot in gameState.ActivePoints)
            {
                if (dot.Point == point)
                {
                    return dot;
                }
            }

            return null;
        }

        // bresenham line from the start point to a random edge cell, the start point is always first
        private List<GridPoint> LinePoints(GridPoint startPoint)
        {
            GridPoint endPoint = RandomEdgePoint(startPoint);
            
            int x0 = startPoint.Column;
            int y0 = startPoint.Row;
            int x1 = endPoint.Column;
            int y1 = endPoint.Row;

            //swaps x and y to allow slopes greater than 1
            bool steep = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
            if (steep) {
                (x0, y0) = (y0, x0);
                (x1, y1) = (y1, x1);
            }

            //flips points 0 and 1 to allow lines to go from right to left
            bool swapped = x0 > x1;
            if (swapped) {
                (x0, x1) = (x1, x0);
                (y0, y1) = (y1, y0);
            }

            int deltaX = x1 - x0;
            int deltaY = y1 - y0;

            // allows negative slopes
            int increment = deltaY < 0 ? -1 : 1;
            deltaY = Math.Abs(deltaY);
            
            int error = 2 * deltaY - deltaX;
            int y = y0;
            List<GridPoint> points = new List<GridPoint>();

            for (int x = x0; x <= x1; x++)
            {
                points.Add(steep ? new GridPoint(y, x) : new GridPoint(x, y));
                if (error > 0)
                {
                    y += increment;
                    error += 2 * (deltaY - deltaX);
                }
                else
                    error += 2 * deltaY;
            }

            if (swapped) points.Reverse();
            return points;
        }

        // any cell on the outer ring of the grid (rows and columns 0 to gridsize - 1), never the start point itself
        private GridPoint RandomEdgePoint(GridPoint startPoint)
        {
            var lastIndex = GetGridSize() - 1;
            var edgePoints = new HashSet<GridPoint>();

            for (int i = 0; i <= lastIndex; i++)
            {
                edgePoints.Add(new GridPoint(i, 0));
                edgePoints.Add(new GridPoint(i, lastIndex));
                edgePoints.Add(new GridPoint(0, i));
                edgePoints.Add(new GridPoint(lastIndex, i));
            }

            edgePoints.Remove(startPoint);

            if (edgePoints.Count == 0)
            {
                return startPoint;
            }

            return edgePoints.ElementAt(random.Next(edgePoints.Count));
        }

        // ---------- buying ----------

        public GameSnapshot BuyUpgrade(string upgradeId)
        {
            lock (stateLock)
            {
                var definition = upgradeLibrary.Find(upgradeId);

                if (definition != null && IsUnlocked(definition))
                {
                    var currentLevel = gameState.GetUpgradeLevel(definition.Id);
                    var costs = definition.GetCostsAtLevel(currentLevel);

                    if (!definition.IsMaxedAt(currentLevel) && CanAfford(costs))
                    {
                        foreach (var costEntry in costs)
                        {
                            gameState.CurrencyAmounts[costEntry.Key] =
                                CurrencyMath.Spend(gameState.CurrencyAmounts[costEntry.Key], costEntry.Value);
                        }

                        gameState.UpgradeLevels[definition.Id] = currentLevel + 1;
                        hasUnsavedChanges = true;

                        RecomputeStats();
                        FillActivePoints(Array.Empty<GridPoint>());
                        AddRecentEvent($"bought {definition.Name.ToLowerInvariant()} (level {currentLevel + 1})");
                    }
                }

                return BuildSnapshot();
            }
        }

        // every upgrade in "requires" has to be owned first
        private bool IsUnlocked(UpgradeDefinition definition)
        {
            return definition.Requires.All(requiredId => gameState.GetUpgradeLevel(requiredId) > 0);
        }

        private bool CanAfford(Dictionary<Currency, BigDouble> costs)
        {
            foreach (var costEntry in costs)
            {
                if (gameState.CurrencyAmounts[costEntry.Key] < costEntry.Value)
                {
                    return false;
                }
            }

            return true;
        }

        // ---------- stats and dots ----------

        private void RecomputeStats()
        {
            currentStats = ComputeStats(gameState.UpgradeLevels);
            valueTextCache.Clear();
        }

        private StatBlock ComputeStats(IReadOnlyDictionary<string, int> upgradeLevels)
        {
            var sources = new ScalingSources(gameState.CurrencyAmounts, upgradeLevels);
            return StatCalculator.Compute(upgradeLibrary.Definitions, upgradeLevels, sources);
        }

        private void AddRecentEvent(string eventText)
        {
            gameState.RecentEvents.Insert(0, eventText);

            if (gameState.RecentEvents.Count > MaxRecentEvents)
            {
                gameState.RecentEvents.RemoveRange(MaxRecentEvents, gameState.RecentEvents.Count - MaxRecentEvents);
            }
        }

        private int GetGridSize()
        {
            return ConvertStatToInt(currentStats.Get(StatIds.GridSize), 1, MaxGridSize);
        }

        // keeps the active dots matching the grid size and the active point count
        // new dots avoid the cells just hit if there is room elsewhere
        private void FillActivePoints(IReadOnlyCollection<GridPoint> pointsToAvoid)
        {
            var gridSize = GetGridSize();
            var cellCount = gridSize * gridSize;

            gameState.ActivePoints.RemoveAll(dot => dot.Point.Column >= gridSize || dot.Point.Row >= gridSize);

            var targetCount = ConvertStatToInt(currentStats.Get(StatIds.ActivePointCount), 1, cellCount);

            if (gameState.ActivePoints.Count > targetCount)
            {
                gameState.ActivePoints.RemoveRange(targetCount, gameState.ActivePoints.Count - targetCount);
            }

            // only avoid the old spots if there are definitely enough other free cells
            var canAvoidPoints = cellCount - pointsToAvoid.Count >= targetCount;

            while (gameState.ActivePoints.Count < targetCount)
            {
                var candidatePoint = new GridPoint(random.Next(gridSize), random.Next(gridSize));

                if (FindDot(candidatePoint) != null)
                {
                    continue;
                }

                if (canAvoidPoints && pointsToAvoid.Contains(candidatePoint))
                {
                    continue;
                }

                gameState.ActivePoints.Add(new ActiveDot(candidatePoint, RollDotType()));
            }
        }

        // each special colour gets its own slice of 0 to 1, anything left over is a normal dot
        private DotType RollDotType()
        {
            var roll = random.NextDouble();

            foreach (var (type, chanceStat) in DotTypes.SpawnChances)
            {
                var chance = Math.Clamp(currentStats.Get(chanceStat).ToDouble(), 0, 1);

                if (roll < chance)
                {
                    return type;
                }

                roll -= chance;
            }

            return DotType.Normal;
        }

        private static int ConvertStatToInt(BigDouble value, int minimum, int maximum)
        {
            var asDouble = value.ToDouble();

            if (double.IsNaN(asDouble))
            {
                return minimum;
            }

            return (int)Math.Clamp(Math.Floor(asDouble), minimum, maximum);
        }

        // ---------- snapshot ----------

        private string BuildComboText(BigDouble comboCount)
        {
            var symbol = OperationTiers.GetComboSymbol(ScoringService.GetComboOperation(currentStats));
            return $"combo {symbol}{NumberFormatter.Format(comboCount)}";
        }

        private GameSnapshot BuildSnapshot()
        {
            if (!gameState.AntiCurrencyUnlocked)
            {
                gameState.AntiCurrencyUnlocked = CurrencyGroups.Anti
                    .Any(currency => gameState.CurrencyAmounts[currency] > BigDouble.Zero);
            }

            var snapshot = new GameSnapshot
            {
                GridSize = GetGridSize(),
                ActivePoints = gameState.ActivePoints
                    .Select(dot => new ActiveDotView
                    {
                        Column = dot.Point.Column,
                        Row = dot.Point.Row,
                        Type = DotTypes.GetLabel(dot.Type)
                    })
                    .ToList(),
                NormalCurrencies = BuildCurrencyViews(CurrencyGroups.Normal),
                AntiCurrencies = BuildCurrencyViews(CurrencyGroups.Anti),
                ShowAntiCurrencies = gameState.AntiCurrencyUnlocked,
                ComboText = BuildComboText(gameState.LastComboCount),
                RecentEvents = new List<string>(gameState.RecentEvents),
                Upgrades = BuildUpgradeCards()
            };

            return snapshot;
        }

        private List<CurrencyView> BuildCurrencyViews(Currency[] currencies)
        {
            return currencies
                .Select(currency => new CurrencyView
                {
                    Label = CurrencyGroups.GetLabel(currency),
                    Amount = NumberFormatter.Format(gameState.CurrencyAmounts[currency])
                })
                .ToList();
        }

        private class SortableUpgradeCard
        {
            public UpgradeCardView Card = new UpgradeCardView();
            public int CostTier;
            public BigDouble TotalCost = BigDouble.Zero;
        }

        // cheapest first, cards that need a higher tier currency (electron < neutron < proton...) come later
        // inside a tier it goes by the total amount asked for, locked and maxed upgrades are hidden
        private List<UpgradeCardView> BuildUpgradeCards()
        {
            var sortableCards = new List<SortableUpgradeCard>();

            foreach (var definition in upgradeLibrary.Definitions)
            {
                var currentLevel = gameState.GetUpgradeLevel(definition.Id);

                if (definition.IsMaxedAt(currentLevel) || !IsUnlocked(definition))
                {
                    continue;
                }

                var costs = definition.GetCostsAtLevel(currentLevel);
                var costTexts = new List<string>();
                var totalCost = BigDouble.Zero;
                var highestCurrencyIndex = -1;

                foreach (var costEntry in costs.OrderBy(entry => entry.Key))
                {
                    costTexts.Add($"{NumberFormatter.Format(costEntry.Value)} {CurrencyGroups.GetLabel(costEntry.Key)}");
                    totalCost = totalCost + costEntry.Value;
                    highestCurrencyIndex = Math.Max(highestCurrencyIndex, (int)costEntry.Key);
                }

                var levelText = definition.MaxLevel.HasValue
                    ? $"lv {currentLevel}/{definition.MaxLevel.Value}"
                    : $"lv {currentLevel}";

                sortableCards.Add(new SortableUpgradeCard
                {
                    CostTier = highestCurrencyIndex,
                    TotalCost = totalCost,
                    Card = new UpgradeCardView
                    {
                        Id = definition.Id,
                        Name = definition.Name,
                        Description = definition.Description,
                        LevelText = levelText,
                        CostText = costTexts.Count > 0 ? string.Join(", ", costTexts) : "free",
                        ValueText = BuildValueText(definition, currentLevel),
                        CanAfford = CanAfford(costs)
                    }
                });
            }

            sortableCards.Sort((left, right) =>
            {
                var tierComparison = left.CostTier.CompareTo(right.CostTier);
                if (tierComparison != 0)
                {
                    return tierComparison;
                }

                if (left.TotalCost < right.TotalCost)
                {
                    return -1;
                }

                if (left.TotalCost > right.TotalCost)
                {
                    return 1;
                }

                return 0;
            });

            return sortableCards.Select(sortable => sortable.Card).ToList();
        }

        // shows "current -> after buying" for the upgrade's main stat
        private string BuildValueText(UpgradeDefinition definition, int currentLevel)
        {
            if (valueTextCache.TryGetValue(definition.Id, out var cachedText))
            {
                return cachedText;
            }

            var statId = definition.ValueStat ?? definition.Effects.FirstOrDefault()?.Stat;
            var valueText = "";

            if (statId != null)
            {
                var levelsAfterBuying = new Dictionary<string, int>(gameState.UpgradeLevels, StringComparer.OrdinalIgnoreCase);
                levelsAfterBuying[definition.Id] = currentLevel + 1;

                var statsAfterBuying = ComputeStats(levelsAfterBuying);
                var label = definition.ValueLabel ?? statId;

                valueText = $"{NumberFormatter.Format(currentStats.Get(statId))} \u2192 " +
                            $"{NumberFormatter.Format(statsAfterBuying.Get(statId))} {label}";
            }

            valueTextCache[definition.Id] = valueText;
            return valueText;
        }
    }
}
