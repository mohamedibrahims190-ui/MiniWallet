using Microsoft.EntityFrameworkCore;
using MiniWallet.Data;
using MiniWallet.DTOs;
using MiniWallet.Enums;
using MiniWallet.Models;
using MiniWallet.Exceptions;
using Microsoft.Data.SqlClient;

namespace MiniWallet.Services;

public class WalletService : IWalletService
{
    private readonly WalletDbContext _dbContext;
    private readonly ILogger<WalletService> _logger;

    public WalletService(
        WalletDbContext dbContext,
        ILogger<WalletService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<WalletResponseDto> CreateWalletAsync(
    CreateWalletRequest request,
    CancellationToken cancellationToken = default)
    {
        var emailExists = await _dbContext.Wallets
            .AnyAsync(x => x.Email == request.Email, cancellationToken);

        if (emailExists)
        {
            throw new InvalidOperationException(
                "A wallet with this email already exists.");
        }

        var mobileExists = await _dbContext.Wallets
            .AnyAsync(x => x.MobileNumber == request.MobileNumber, cancellationToken);

        if (mobileExists)
        {
            throw new InvalidOperationException(
                "A wallet with this mobile number already exists.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var now = DateTime.UtcNow;

            var wallet = new Wallet
            {
                Name = request.Name.Trim(),
                Email = request.Email.Trim(),
                MobileNumber = request.MobileNumber.Trim(),
                Balance = request.InitialBalance,
                CreatedAt = now,
                UpdatedAt = now
            };

            _dbContext.Wallets.Add(wallet);

            await _dbContext.SaveChangesAsync(cancellationToken);

            if (request.InitialBalance > 0)
            {
                var initialTransaction = new WalletTransaction
                {
                    WalletId = wallet.Id,
                    Type = TransactionType.Credit,
                    Amount = request.InitialBalance,
                    BalanceBefore = 0,
                    BalanceAfter = request.InitialBalance,
                    ReferenceId = $"INIT-{wallet.Id}",
                    Status = TransactionStatus.Success,
                    CreatedAt = now
                };

                _dbContext.WalletTransactions.Add(initialTransaction);

                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Wallet created successfully. WalletId: {WalletId}",
                wallet.Id);

            return new WalletResponseDto
            {
                Id = wallet.Id,
                Name = wallet.Name,
                Email = wallet.Email,
                MobileNumber = wallet.MobileNumber,
                Balance = wallet.Balance,
                CreatedAt = wallet.CreatedAt
            };
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<TransactionResponseDto> CreditWalletAsync(
    int walletId,
    CreditWalletRequest request,
    CancellationToken cancellationToken = default)
    {
        var wallet = await _dbContext.Wallets
            .FirstOrDefaultAsync(x => x.Id == walletId, cancellationToken);

        if (wallet is null)
        {
            throw new WalletNotFoundException(
                $"Wallet with ID {walletId} was not found.");
        }

        var existingTransaction = await _dbContext.WalletTransactions
            .FirstOrDefaultAsync(
                x => x.ReferenceId == request.ReferenceId,
                cancellationToken);

        if (existingTransaction is not null)
        {
            if (existingTransaction.WalletId != walletId ||
                existingTransaction.Type != TransactionType.Credit ||
                existingTransaction.Amount != request.Amount)
            {
                throw new DuplicateReferenceException(
                    "The reference ID has already been used for a different transaction.");
            }

            return new TransactionResponseDto
            {
                Id = existingTransaction.Id,
                WalletId = existingTransaction.WalletId,
                Type = existingTransaction.Type.ToString(),
                Amount = existingTransaction.Amount,
                BalanceBefore = existingTransaction.BalanceBefore,
                BalanceAfter = existingTransaction.BalanceAfter,
                ReferenceId = existingTransaction.ReferenceId,
                Status = existingTransaction.Status.ToString(),
                CreatedAt = existingTransaction.CreatedAt
            };
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var balanceBefore = wallet.Balance;

            wallet.Balance += request.Amount;
            wallet.UpdatedAt = DateTime.UtcNow;

            var walletTransaction = new WalletTransaction
            {
                WalletId = wallet.Id,
                Type = TransactionType.Credit,
                Amount = request.Amount,
                BalanceBefore = balanceBefore,
                BalanceAfter = wallet.Balance,
                ReferenceId = request.ReferenceId,
                Status = TransactionStatus.Success,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.WalletTransactions.Add(walletTransaction);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Wallet credited successfully. WalletId: {WalletId}, Amount: {Amount}, ReferenceId: {ReferenceId}",
                walletId,
                request.Amount,
                request.ReferenceId);

            return new TransactionResponseDto
            {
                Id = walletTransaction.Id,
                WalletId = walletTransaction.WalletId,
                Type = walletTransaction.Type.ToString(),
                Amount = walletTransaction.Amount,
                BalanceBefore = walletTransaction.BalanceBefore,
                BalanceAfter = walletTransaction.BalanceAfter,
                ReferenceId = walletTransaction.ReferenceId,
                Status = walletTransaction.Status.ToString(),
                CreatedAt = walletTransaction.CreatedAt
            };
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync(cancellationToken);

            _logger.LogWarning(
                ex,
                "Concurrency conflict while crediting wallet. WalletId: {WalletId}, ReferenceId: {ReferenceId}",
                walletId,
                request.ReferenceId);

            throw new ConcurrencyConflictException(
                "The wallet was modified by another request. Please retry.");
        }
        catch (DbUpdateException ex) when (IsDuplicateReferenceException(ex))
        {
            await transaction.RollbackAsync(cancellationToken);

            _logger.LogWarning(
                ex,
                "Duplicate ReferenceId detected while crediting wallet. ReferenceId: {ReferenceId}",
                request.ReferenceId);

            throw new DuplicateReferenceException(
                "The reference ID has already been used.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<WalletBalanceResponseDto> GetBalanceAsync(
    int walletId,
    CancellationToken cancellationToken = default)
    {
        var wallet = await _dbContext.Wallets
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == walletId,
                cancellationToken);

        if (wallet is null)
        {
            throw new WalletNotFoundException(
                $"Wallet with ID {walletId} was not found.");
        }

        return new WalletBalanceResponseDto
        {
            WalletId = wallet.Id,
            Balance = wallet.Balance
        };
    }

    public async Task<TransactionResponseDto> DebitWalletAsync(
    int walletId,
    DebitWalletRequest request,
    CancellationToken cancellationToken = default)
    {
        var wallet = await _dbContext.Wallets
            .FirstOrDefaultAsync(x => x.Id == walletId, cancellationToken);

        if (wallet is null)
        {
            throw new WalletNotFoundException(
                $"Wallet with ID {walletId} was not found.");
        }

        var existingTransaction = await _dbContext.WalletTransactions
            .FirstOrDefaultAsync(
                x => x.ReferenceId == request.ReferenceId,
                cancellationToken);

        if (existingTransaction is not null)
        {
            if (existingTransaction.WalletId != walletId ||
                existingTransaction.Type != TransactionType.Debit ||
                existingTransaction.Amount != request.Amount)
            {
                throw new DuplicateReferenceException(
                    "The reference ID has already been used for a different transaction.");
            }

            return new TransactionResponseDto
            {
                Id = existingTransaction.Id,
                WalletId = existingTransaction.WalletId,
                Type = existingTransaction.Type.ToString(),
                Amount = existingTransaction.Amount,
                BalanceBefore = existingTransaction.BalanceBefore,
                BalanceAfter = existingTransaction.BalanceAfter,
                ReferenceId = existingTransaction.ReferenceId,
                Status = existingTransaction.Status.ToString(),
                CreatedAt = existingTransaction.CreatedAt
            };
        }

        if (wallet.Balance < request.Amount)
        {
            throw new InsufficientBalanceException(
                "Insufficient wallet balance.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var balanceBefore = wallet.Balance;

            wallet.Balance -= request.Amount;
            wallet.UpdatedAt = DateTime.UtcNow;

            var walletTransaction = new WalletTransaction
            {
                WalletId = wallet.Id,
                Type = TransactionType.Debit,
                Amount = request.Amount,
                BalanceBefore = balanceBefore,
                BalanceAfter = wallet.Balance,
                ReferenceId = request.ReferenceId,
                Status = TransactionStatus.Success,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.WalletTransactions.Add(walletTransaction);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Wallet debited successfully. WalletId: {WalletId}, Amount: {Amount}, ReferenceId: {ReferenceId}",
                walletId,
                request.Amount,
                request.ReferenceId);

            return new TransactionResponseDto
            {
                Id = walletTransaction.Id,
                WalletId = walletTransaction.WalletId,
                Type = walletTransaction.Type.ToString(),
                Amount = walletTransaction.Amount,
                BalanceBefore = walletTransaction.BalanceBefore,
                BalanceAfter = walletTransaction.BalanceAfter,
                ReferenceId = walletTransaction.ReferenceId,
                Status = walletTransaction.Status.ToString(),
                CreatedAt = walletTransaction.CreatedAt
            };
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync(cancellationToken);

            _logger.LogWarning(
                ex,
                "Concurrency conflict while debiting wallet. WalletId: {WalletId}, ReferenceId: {ReferenceId}",
                walletId,
                request.ReferenceId);

            throw new ConcurrencyConflictException(
                "The wallet was modified by another request. Please retry.");
        }
        catch (DbUpdateException ex) when (IsDuplicateReferenceException(ex))
        {
            await transaction.RollbackAsync(cancellationToken);

            _logger.LogWarning(
                ex,
                "Duplicate ReferenceId detected while debiting wallet. ReferenceId: {ReferenceId}",
                request.ReferenceId);

            throw new DuplicateReferenceException(
                "The reference ID has already been used.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static bool IsDuplicateReferenceException(DbUpdateException exception)
    {
        return exception.InnerException is SqlException sqlException
               && (sqlException.Number == 2601 ||
                   sqlException.Number == 2627);
    }

    public async Task<TransferResponseDto> TransferAsync(
    TransferWalletRequest request,
    CancellationToken cancellationToken = default)
    {
        if (request.FromWalletId == request.ToWalletId)
        {
            throw new InvalidOperationException(
                "Source and destination wallets must be different.");
        }

        if (request.Amount <= 0)
        {
            throw new InvalidOperationException(
                "Transfer amount must be greater than zero.");
        }

        var debitReferenceId = $"{request.ReferenceId}-DEBIT";
        var creditReferenceId = $"{request.ReferenceId}-CREDIT";

        var existingDebit = await _dbContext.WalletTransactions
            .FirstOrDefaultAsync(
                x => x.ReferenceId == debitReferenceId,
                cancellationToken);

        var existingCredit = await _dbContext.WalletTransactions
            .FirstOrDefaultAsync(
                x => x.ReferenceId == creditReferenceId,
                cancellationToken);

        if (existingDebit is not null || existingCredit is not null)
        {
            if (existingDebit is null || existingCredit is null)
            {
                throw new DuplicateReferenceException(
                    "The transfer reference is already partially processed.");
            }

            if (existingDebit.WalletId != request.FromWalletId ||
                existingCredit.WalletId != request.ToWalletId ||
                existingDebit.Amount != request.Amount ||
                existingCredit.Amount != request.Amount ||
                existingDebit.Type != TransactionType.Debit ||
                existingCredit.Type != TransactionType.Credit)
            {
                throw new DuplicateReferenceException(
                    "The transfer reference has already been used for a different transfer.");
            }

            return new TransferResponseDto
            {
                DebitTransactionId = existingDebit.Id,
                CreditTransactionId = existingCredit.Id,
                FromWalletId = request.FromWalletId,
                ToWalletId = request.ToWalletId,
                Amount = request.Amount,
                ReferenceId = request.ReferenceId,
                Status = TransactionStatus.Success.ToString(),
                CreatedAt = existingDebit.CreatedAt
            };
        }

        var fromWallet = await _dbContext.Wallets
            .FirstOrDefaultAsync(
                x => x.Id == request.FromWalletId,
                cancellationToken);

        if (fromWallet is null)
        {
            throw new WalletNotFoundException(
                $"Wallet with ID {request.FromWalletId} was not found.");
        }

        var toWallet = await _dbContext.Wallets
            .FirstOrDefaultAsync(
                x => x.Id == request.ToWalletId,
                cancellationToken);

        if (toWallet is null)
        {
            throw new WalletNotFoundException(
                $"Wallet with ID {request.ToWalletId} was not found.");
        }

        if (fromWallet.Balance < request.Amount)
        {
            throw new InsufficientBalanceException(
                "Insufficient wallet balance.");
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            var now = DateTime.UtcNow;

            var senderBalanceBefore = fromWallet.Balance;
            var receiverBalanceBefore = toWallet.Balance;

            fromWallet.Balance -= request.Amount;
            fromWallet.UpdatedAt = now;

            toWallet.Balance += request.Amount;
            toWallet.UpdatedAt = now;

            var debitTransaction = new WalletTransaction
            {
                WalletId = fromWallet.Id,
                Type = TransactionType.Debit,
                Amount = request.Amount,
                BalanceBefore = senderBalanceBefore,
                BalanceAfter = fromWallet.Balance,
                ReferenceId = debitReferenceId,
                Status = TransactionStatus.Success,
                CreatedAt = now
            };

            var creditTransaction = new WalletTransaction
            {
                WalletId = toWallet.Id,
                Type = TransactionType.Credit,
                Amount = request.Amount,
                BalanceBefore = receiverBalanceBefore,
                BalanceAfter = toWallet.Balance,
                ReferenceId = creditReferenceId,
                Status = TransactionStatus.Success,
                CreatedAt = now
            };

            _dbContext.WalletTransactions.Add(debitTransaction);
            _dbContext.WalletTransactions.Add(creditTransaction);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Wallet transfer completed. FromWalletId: {FromWalletId}, ToWalletId: {ToWalletId}, Amount: {Amount}, ReferenceId: {ReferenceId}",
                request.FromWalletId,
                request.ToWalletId,
                request.Amount,
                request.ReferenceId);

            return new TransferResponseDto
            {
                DebitTransactionId = debitTransaction.Id,
                CreditTransactionId = creditTransaction.Id,
                FromWalletId = request.FromWalletId,
                ToWalletId = request.ToWalletId,
                Amount = request.Amount,
                ReferenceId = request.ReferenceId,
                Status = TransactionStatus.Success.ToString(),
                CreatedAt = now
            };
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await transaction.RollbackAsync(cancellationToken);

            _logger.LogWarning(
                ex,
                "Concurrency conflict during wallet transfer. FromWalletId: {FromWalletId}, ToWalletId: {ToWalletId}, ReferenceId: {ReferenceId}",
                request.FromWalletId,
                request.ToWalletId,
                request.ReferenceId);

            throw new ConcurrencyConflictException(
                "One of the wallets was modified by another request. Please retry.");
        }
        catch (DbUpdateException ex) when (IsDuplicateReferenceException(ex))
        {
            await transaction.RollbackAsync(cancellationToken);

            _logger.LogWarning(
                ex,
                "Duplicate transfer ReferenceId detected. ReferenceId: {ReferenceId}",
                request.ReferenceId);

            throw new DuplicateReferenceException(
                "The transfer reference has already been used.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<TransactionHistoryResponseDto> GetTransactionHistoryAsync(
    int walletId,
    TransactionHistoryRequest request,
    CancellationToken cancellationToken = default)
    {
        var walletExists = await _dbContext.Wallets
            .AnyAsync(
                x => x.Id == walletId,
                cancellationToken);

        if (!walletExists)
        {
            throw new WalletNotFoundException(
                $"Wallet with ID {walletId} was not found.");
        }

        if (request.PageNumber < 1)
        {
            throw new InvalidOperationException(
                "Page number must be greater than or equal to 1.");
        }

        if (request.PageSize < 1 || request.PageSize > 100)
        {
            throw new InvalidOperationException(
                "Page size must be between 1 and 100.");
        }

        var query = _dbContext.WalletTransactions
            .AsNoTracking()
            .Where(x => x.WalletId == walletId);

        if (!string.IsNullOrWhiteSpace(request.Type))
        {
            if (!Enum.TryParse<TransactionType>(
                    request.Type,
                    true,
                    out var transactionType))
            {
                throw new InvalidOperationException(
                    "Invalid transaction type.");
            }

            query = query.Where(x => x.Type == transactionType);
        }

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<TransactionStatus>(
                    request.Status,
                    true,
                    out var transactionStatus))
            {
                throw new InvalidOperationException(
                    "Invalid transaction status.");
            }

            query = query.Where(x => x.Status == transactionStatus);
        }

        if (request.FromDate.HasValue)
        {
            query = query.Where(
                x => x.CreatedAt >= request.FromDate.Value);
        }

        if (request.ToDate.HasValue)
        {
            var toDateExclusive = request.ToDate.Value.Date.AddDays(1);

            query = query.Where(
                x => x.CreatedAt < toDateExclusive);
        }

        var totalCount = await query.CountAsync(
            cancellationToken);

        var transactions = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new TransactionResponseDto
            {
                Id = x.Id,
                WalletId = x.WalletId,
                Type = x.Type.ToString(),
                Amount = x.Amount,
                BalanceBefore = x.BalanceBefore,
                BalanceAfter = x.BalanceAfter,
                ReferenceId = x.ReferenceId,
                Status = x.Status.ToString(),
                CreatedAt = x.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var totalPages = (int)Math.Ceiling(
            totalCount / (double)request.PageSize);

        return new TransactionHistoryResponseDto
        {
            Items = transactions,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }
}