using Microsoft.EntityFrameworkCore;
using MiniWallet.Models;

namespace MiniWallet.Data
{
    public class WalletDbContext : DbContext
    {
        public WalletDbContext(DbContextOptions<WalletDbContext> options) : base(options)
        {

        }
        public DbSet<Wallet> Wallets => Set<Wallet>();

        public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Wallet>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Balance)
                    .HasPrecision(18, 2);

                entity.Property(x => x.RowVersion)
                    .IsRowVersion();

                entity.HasIndex(x => x.Email)
                    .IsUnique();

                entity.HasIndex(x => x.MobileNumber)
                    .IsUnique();
            });

            modelBuilder.Entity<WalletTransaction>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Amount)
                    .HasPrecision(18, 2);

                entity.Property(x => x.BalanceBefore)
                    .HasPrecision(18, 2);

                entity.Property(x => x.BalanceAfter)
                    .HasPrecision(18, 2);

                entity.HasIndex(x => x.ReferenceId)
                    .IsUnique();

                entity.HasIndex(x => new
                {
                    x.WalletId,
                    x.CreatedAt,
                    x.Id
                });

                entity.HasOne(x => x.Wallet)
                    .WithMany(x => x.Transactions)
                    .HasForeignKey(x => x.WalletId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
