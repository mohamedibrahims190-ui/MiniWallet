namespace MiniWallet.DTOs;

public class TransferResponseDto
{
    public long DebitTransactionId { get; set; }

    public long CreditTransactionId { get; set; }

    public int FromWalletId { get; set; }

    public int ToWalletId { get; set; }

    public decimal Amount { get; set; }

    public string ReferenceId { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}