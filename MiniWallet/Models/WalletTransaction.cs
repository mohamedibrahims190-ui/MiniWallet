using MiniWallet.Enums;

namespace MiniWallet.Models
{
    public class WalletTransaction
    {
        public long Id { get; set; }

        public int WalletId { get; set; }

        public TransactionType Type { get; set; }

        public decimal Amount { get; set; }

        public decimal BalanceBefore { get; set; }

        public decimal BalanceAfter { get; set; }

        public string ReferenceId { get; set; } = string.Empty;

        public TransactionStatus Status { get; set; }

        public DateTime CreatedAt { get; set; }

        public Wallet Wallet { get; set; } = null!;
    }
}
