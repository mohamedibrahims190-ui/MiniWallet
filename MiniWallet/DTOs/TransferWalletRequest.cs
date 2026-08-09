using System.ComponentModel.DataAnnotations;

namespace MiniWallet.DTOs;

public class TransferWalletRequest
{
    [Range(1, int.MaxValue)]
    public int FromWalletId { get; set; }

    [Range(1, int.MaxValue)]
    public int ToWalletId { get; set; }

    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal Amount { get; set; }

    [Required]
    [MaxLength(100)]
    public string ReferenceId { get; set; } = string.Empty;
}