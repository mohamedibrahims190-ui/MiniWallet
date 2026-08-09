namespace MiniWallet.DTOs;

public class TransferWalletRequest
{
    public int FromWalletId { get; set; }

    public int ToWalletId { get; set; }

    public decimal Amount { get; set; }

    public string ReferenceId { get; set; } = string.Empty;
}