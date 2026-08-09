using MiniWallet.DTOs;

namespace MiniWallet.Services;

public interface IWalletService
{
    Task<WalletResponseDto> CreateWalletAsync(
        CreateWalletRequest request,
        CancellationToken cancellationToken = default);

    Task<WalletBalanceResponseDto> GetBalanceAsync(
    int walletId,
    CancellationToken cancellationToken = default);

    Task<TransactionResponseDto> CreditWalletAsync(
       int walletId,
       CreditWalletRequest request,
       CancellationToken cancellationToken = default);

    Task<TransactionResponseDto> DebitWalletAsync(
    int walletId,
    DebitWalletRequest request,
    CancellationToken cancellationToken = default);

    Task<TransferResponseDto> TransferAsync(
    TransferWalletRequest request,
    CancellationToken cancellationToken = default);

    Task<TransactionHistoryResponseDto> GetTransactionHistoryAsync(
    int walletId,
    TransactionHistoryRequest request,
    CancellationToken cancellationToken = default);
}