using FissionClickerMVP.Models;
using Microsoft.EntityFrameworkCore;

namespace FissionClickerMVP.Data
{
    // the sqlite database, connection string lives in appsettings.json under "GameDatabase"
    public class GameDbContext : DbContext
    {
        public GameDbContext(DbContextOptions<GameDbContext> options) : base(options)
        {
        }

        public DbSet<SaveSlot> SaveSlots => Set<SaveSlot>();
        public DbSet<SavedCurrency> SavedCurrencies => Set<SavedCurrency>();
        public DbSet<SavedUpgrade> SavedUpgrades => Set<SavedUpgrade>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SaveSlot>()
                .Property(slot => slot.Id)
                .ValueGeneratedNever();

            // one row per currency per slot
            modelBuilder.Entity<SavedCurrency>()
                .HasKey(currency => new { currency.SaveSlotId, currency.Currency });

            // one row per upgrade per slot
            modelBuilder.Entity<SavedUpgrade>()
                .HasKey(upgrade => new { upgrade.SaveSlotId, upgrade.UpgradeId });

            modelBuilder.Entity<SaveSlot>()
                .HasMany(slot => slot.Currencies)
                .WithOne()
                .HasForeignKey(currency => currency.SaveSlotId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SaveSlot>()
                .HasMany(slot => slot.Upgrades)
                .WithOne()
                .HasForeignKey(upgrade => upgrade.SaveSlotId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
