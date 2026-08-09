using Microsoft.AspNetCore.Mvc;
using MiniWallet.DTOs;
using MiniWallet.Services;

namespace MiniWallet.Controllers;

[ApiController]
[Route("api/wallets")]
public class WalletController : ControllerBase
{
    private readonly IWalletService _walletService;

    public WalletController(IWalletService walletService)
    {
        _walletService = walletService;
    }

    [HttpPost]
    public async Task<ActionResult<WalletResponseDto>> CreateWallet(
        CreateWalletRequest request,
        CancellationToken cancellationToken)
    {
        var wallet = await _walletService.CreateWalletAsync(
            request,
            cancellationToken);

        return CreatedAtAction(
            nameof(GetBalance),
            new { id = wallet.Id },
            wallet);
    }

    [HttpGet("{id}/balance")]
    public async Task<ActionResult<WalletBalanceResponseDto>> GetBalance(
        int id,
        CancellationToken cancellationToken)
    {
        var result = await _walletService.GetBalanceAsync(
            id,
            cancellationToken);

        return Ok(result);
    }

    [HttpPost("{id}/credit")]
    public async Task<ActionResult<TransactionResponseDto>> CreditWallet(
    int id,
    CreditWalletRequest request,
    CancellationToken cancellationToken)
    {
        var transaction = await _walletService.CreditWalletAsync(
            id,
            request,
            cancellationToken);

        return Ok(transaction);
    }

    [HttpPost("{id}/debit")]
    public async Task<ActionResult<TransactionResponseDto>> DebitWallet(
    int id,
    DebitWalletRequest request,
    CancellationToken cancellationToken)
    {
        var transaction = await _walletService.DebitWalletAsync(
            id,
            request,
            cancellationToken);

        return Ok(transaction);
    }

    [HttpPost("transfer")]
    public async Task<ActionResult<TransferResponseDto>> Transfer(
    TransferWalletRequest request,
    CancellationToken cancellationToken)
    {
        var result = await _walletService.TransferAsync(
            request,
            cancellationToken);

        return Ok(result);
    }

    [HttpGet("{walletId}/transactions")]
    public async Task<ActionResult<TransactionHistoryResponseDto>> GetTransactionHistory(
    int walletId,
    [FromQuery] TransactionHistoryRequest request,
    CancellationToken cancellationToken)
    {
        var result = await _walletService.GetTransactionHistoryAsync(
            walletId,
            request,
            cancellationToken);

        return Ok(result);
    }
}