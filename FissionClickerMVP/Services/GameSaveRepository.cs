using BreakInfinity;
using FissionClickerMVP.Data;
using FissionClickerMVP.Models;
using Microsoft.EntityFrameworkCore;

namespace FissionClickerMVP.Services
{
    // reads and writes gamesavedata to sqlite, the only class that touches the save tables
    public class GameSaveRepository
    {
        // only one player for now, more slots can be added later by passing a different id
        public const int DefaultSlotId = 1;

        private readonly IDbContextFactory<GameDbContext> contextFactory;

        public GameSaveRepository(IDbContextFactory<GameDbContext> contextFactory)
        {
            this.contextFactory = contextFactory;
        }

        // makes the database file and tables if they are missing
        public void EnsureDatabase()
        {
            using var context = contextFactory.CreateDbContext();
            context.Database.EnsureCreated();
        }

        // returns null when there is no save yet
        public GameSaveData? Load(int slotId = DefaultSlotId)
        {
            using var context = contextFactory.CreateDbContext();

            var slot = context.SaveSlots
                .AsNoTracking()
                .Include(saveSlot => saveSlot.Currencies)
                .Include(saveSlot => saveSlot.Upgrades)
                .FirstOrDefault(saveSlot => saveSlot.Id == slotId);

            if (slot == null)
            {
                return null;
            }

            var saveData = new GameSaveData();

            foreach (var savedCurrency in slot.Currencies)
            {
                // a currency that no longer exists in the enum is just skipped
                if (Enum.TryParse<Currency>(savedCurrency.Currency, true, out var currency))
                {
                    saveData.CurrencyAmounts[currency] = CurrencyMath.ToWhole(
                        BigDouble.Normalize(savedCurrency.Mantissa, savedCurrency.Exponent));
                }
            }

            foreach (var savedUpgrade in slot.Upgrades)
            {
                saveData.UpgradeLevels[savedUpgrade.UpgradeId] = savedUpgrade.Level;
            }

            return saveData;
        }

        public async Task SaveAsync(GameSaveData saveData, int slotId = DefaultSlotId, CancellationToken cancellationToken = default)
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

            var slot = await context.SaveSlots
                .Include(saveSlot => saveSlot.Currencies)
                .Include(saveSlot => saveSlot.Upgrades)
                .FirstOrDefaultAsync(saveSlot => saveSlot.Id == slotId, cancellationToken);

            if (slot == null)
            {
                slot = new SaveSlot { Id = slotId };
                context.SaveSlots.Add(slot);
            }

            slot.LastSavedUtc = DateTime.UtcNow;

            SyncCurrencies(slot, saveData);
            SyncUpgrades(slot, saveData);

            await context.SaveChangesAsync(cancellationToken);
        }

        // update rows that exist, add the new ones, drop the ones that are gone
        private static void SyncCurrencies(SaveSlot slot, GameSaveData saveData)
        {
            var currencyNames = saveData.CurrencyAmounts.Keys
                .Select(currency => currency.ToString())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            slot.Currencies.RemoveAll(savedCurrency => !currencyNames.Contains(savedCurrency.Currency));

            foreach (var currencyEntry in saveData.CurrencyAmounts)
            {
                var currencyName = currencyEntry.Key.ToString();
                var savedCurrency = slot.Currencies.FirstOrDefault(row =>
                    string.Equals(row.Currency, currencyName, StringComparison.OrdinalIgnoreCase));

                if (savedCurrency == null)
                {
                    savedCurrency = new SavedCurrency { SaveSlotId = slot.Id, Currency = currencyName };
                    slot.Currencies.Add(savedCurrency);
                }

                // towhole turns nan into infinity, sqlite cannot store nan in a not null column
                var amount = CurrencyMath.ToWhole(currencyEntry.Value);
                savedCurrency.Mantissa = amount.Mantissa;
                savedCurrency.Exponent = amount.Exponent;
            }
        }

        private static void SyncUpgrades(SaveSlot slot, GameSaveData saveData)
        {
            slot.Upgrades.RemoveAll(savedUpgrade => !saveData.UpgradeLevels.ContainsKey(savedUpgrade.UpgradeId));

            foreach (var upgradeEntry in saveData.UpgradeLevels)
            {
                var savedUpgrade = slot.Upgrades.FirstOrDefault(row =>
                    string.Equals(row.UpgradeId, upgradeEntry.Key, StringComparison.OrdinalIgnoreCase));

                if (savedUpgrade == null)
                {
                    savedUpgrade = new SavedUpgrade { SaveSlotId = slot.Id, UpgradeId = upgradeEntry.Key };
                    slot.Upgrades.Add(savedUpgrade);
                }

                savedUpgrade.Level = upgradeEntry.Value;
            }
        }
    }
}
