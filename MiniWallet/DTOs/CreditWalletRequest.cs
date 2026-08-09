using System.ComponentModel.DataAnnotations;

namespace MiniWallet.DTOs;

public class CreditWalletRequest
{
    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal Amount { get; set; }

    [Required]
    [MaxLength(100)]
    public string ReferenceId { get; set; } = string.Empty;
}