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
            FillActivePoints(null);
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
                        ? amount
                        : BigDouble.Zero;
                }

                gameState.UpgradeLevels.Clear();
                foreach (var upgradeEntry in saveData.UpgradeLevels)
                {
                    gameState.UpgradeLevels[upgradeEntry.Key] = upgradeEntry.Value;
                }

                gameState.ActivePoints.Clear();
                RecomputeStats();
                FillActivePoints(null);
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

        // ---------- actions ----------

        public GameSnapshot ClickCell(int column, int row)
        {
            lock (stateLock)
            {
                return ActivateCell(column, row);
            }
        }

        // call with statelock held
        private GameSnapshot ActivateCell(int column, int row)
        {
            var clickedPoint = new GridPoint(column, row);
            var hitIndex = gameState.ActivePoints.IndexOf(clickedPoint);

            // clicking an empty cell does nothing
            if (hitIndex >= 0)
            {
                var rewards = scoringService.CalculateClickReward(
                    currentStats,
                    gameState.CurrencyAmounts[Currency.Electrons]);
                var rewardTexts = new List<string>();

                foreach (var rewardEntry in rewards.OrderBy(entry => entry.Key))
                {
                    gameState.CurrencyAmounts[rewardEntry.Key] =
                        gameState.CurrencyAmounts[rewardEntry.Key] + rewardEntry.Value;

                    rewardTexts.Add($"+{NumberFormatter.Format(rewardEntry.Value)} {CurrencyGroups.GetLabel(rewardEntry.Key)}");
                }

                gameState.ActivePoints.RemoveAt(hitIndex);
                FillActivePoints(clickedPoint);
                hasUnsavedChanges = true;

                if (rewardTexts.Count > 0)
                {
                    AddRecentEvent(string.Join(", ", rewardTexts));
                }
            }

            return BuildSnapshot();
        }

        public GameSnapshot BuyUpgrade(string upgradeId)
        {
            lock (stateLock)
            {
                var definition = upgradeLibrary.Find(upgradeId);

                if (definition != null)
                {
                    var currentLevel = gameState.GetUpgradeLevel(definition.Id);
                    var costs = definition.GetCostsAtLevel(currentLevel);

                    if (!definition.IsMaxedAt(currentLevel) && CanAfford(costs))
                    {
                        foreach (var costEntry in costs)
                        {
                            gameState.CurrencyAmounts[costEntry.Key] =
                                gameState.CurrencyAmounts[costEntry.Key] - costEntry.Value;
                        }

                        gameState.UpgradeLevels[definition.Id] = currentLevel + 1;
                        hasUnsavedChanges = true;

                        RecomputeStats();
                        FillActivePoints(null);
                        AddRecentEvent($"bought {definition.Name.ToLowerInvariant()} (level {currentLevel + 1})");
                    }
                }

                return BuildSnapshot();
            }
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

        private void RecomputeStats()
        {
            currentStats = StatCalculator.Compute(upgradeLibrary.Definitions, gameState.UpgradeLevels);
            valueTextCache.Clear();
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

        // keeps the active points matching the grid size and the active point count
        private void FillActivePoints(GridPoint? pointToAvoid)
        {
            var gridSize = GetGridSize();
            var cellCount = gridSize * gridSize;

            gameState.ActivePoints.RemoveAll(point => point.Column >= gridSize || point.Row >= gridSize);

            var targetCount = ConvertStatToInt(currentStats.Get(StatIds.ActivePointCount), 1, cellCount);

            if (gameState.ActivePoints.Count > targetCount)
            {
                gameState.ActivePoints.RemoveRange(targetCount, gameState.ActivePoints.Count - targetCount);
            }

            // only avoid the old spot if there is definitely another free cell to use
            var canAvoidPoint = pointToAvoid.HasValue && cellCount > targetCount;

            while (gameState.ActivePoints.Count < targetCount)
            {
                var candidatePoint = new GridPoint(random.Next(gridSize), random.Next(gridSize));

                if (gameState.ActivePoints.Contains(candidatePoint))
                {
                    continue;
                }

                if (canAvoidPoint && candidatePoint == pointToAvoid!.Value)
                {
                    continue;
                }

                gameState.ActivePoints.Add(candidatePoint);
            }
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
                ActivePoints = new List<GridPoint>(gameState.ActivePoints),
                NormalCurrencies = BuildCurrencyViews(CurrencyGroups.Normal),
                AntiCurrencies = BuildCurrencyViews(CurrencyGroups.Anti),
                ShowAntiCurrencies = gameState.AntiCurrencyUnlocked,
                ComboText = "combo x" + NumberFormatter.Format(currentStats.Get(StatIds.Combo)),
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
        // inside a tier it goes by the total amount asked for
        private List<UpgradeCardView> BuildUpgradeCards()
        {
            var sortableCards = new List<SortableUpgradeCard>();

            foreach (var definition in upgradeLibrary.Definitions)
            {
                var currentLevel = gameState.GetUpgradeLevel(definition.Id);

                if (definition.IsMaxedAt(currentLevel))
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

                var statsAfterBuying = StatCalculator.Compute(upgradeLibrary.Definitions, levelsAfterBuying);
                var label = definition.ValueLabel ?? statId;

                valueText = $"{NumberFormatter.Format(currentStats.Get(statId))} \u2192 " +
                            $"{NumberFormatter.Format(statsAfterBuying.Get(statId))} {label}";
            }

            valueTextCache[definition.Id] = valueText;
            return valueText;
        }
    }
}
