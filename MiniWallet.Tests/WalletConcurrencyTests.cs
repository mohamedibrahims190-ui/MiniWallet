using Microsoft.EntityFrameworkCore;
using MiniWallet.Data;
using MiniWallet.DTOs;
using MiniWallet.Enums;
using MiniWallet.Exceptions;
using MiniWallet.Models;
using MiniWallet.Services;
using Xunit;

namespace MiniWallet.Tests;

public class WalletConcurrencyTests
{
    [Fact]
    public async Task TwoConcurrentDebits_ShouldAllowOnlyOneToSucceed()
    {
        // Arrange
        await using (var setupContext = TestDatabaseFactory.CreateContext())
        {
            await setupContext.Database.EnsureDeletedAsync();
            await setupContext.Database.EnsureCreatedAsync();

            var wallet = new Wallet
            {
                Name = "Concurrency Test",
                Email = "concurrency@test.com",
                MobileNumber = "9999999999",
                Balance = 400m,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            setupContext.Wallets.Add(wallet);

            await setupContext.SaveChangesAsync();
        }

        // Create two completely separate DbContext instances.
        await using var context1 = TestDatabaseFactory.CreateContext();
        await using var context2 = TestDatabaseFactory.CreateContext();

        var wallet1 = await context1.Wallets
            .SingleAsync(x => x.Email == "concurrency@test.com");

        var wallet2 = await context2.Wallets
            .SingleAsync(x => x.Email == "concurrency@test.com");

        // Both contexts must have the same RowVersion.
        Assert.Equal(wallet1.RowVersion, wallet2.RowVersion);

        // Arrange two independent wallet services.
        var service1 = new WalletService(
            context1,
            new TestLogger<WalletService>());

        var service2 = new WalletService(
            context2,
            new TestLogger<WalletService>());

        var request1 = new DTOs.DebitWalletRequest
        {
            Amount = 300m,
            ReferenceId = "CONCURRENT-DEBIT-1"
        };

        var request2 = new DTOs.DebitWalletRequest
        {
            Amount = 300m,
            ReferenceId = "CONCURRENT-DEBIT-2"
        };

        // Act
        var task1 = service1.DebitWalletAsync(
            wallet1.Id,
            request1);

        var task2 = service2.DebitWalletAsync(
            wallet2.Id,
            request2);

        var results = await Task.WhenAll(
            CaptureResult(task1),
            CaptureResult(task2));

        // Assert
        var successfulResults = results
            .Count(x => x.Success);

        var concurrencyFailures = results
            .Count(x => x.Exception is ConcurrencyConflictException);

        Assert.Equal(1, successfulResults);
        Assert.Equal(1, concurrencyFailures);

        // Verify final balance.
        await using var verificationContext =
            TestDatabaseFactory.CreateContext();

        var finalWallet = await verificationContext.Wallets
            .SingleAsync(x => x.Id == wallet1.Id);

        Assert.Equal(100m, finalWallet.Balance);

        var transactionCount =
            await verificationContext.WalletTransactions
                .CountAsync(x => x.WalletId == wallet1.Id);

        Assert.Equal(1, transactionCount);
    }

    private static async Task<TestResult> CaptureResult(
        Task<TransactionResponseDto> task)
    {
        try
        {
            await task;

            return new TestResult
            {
                Success = true
            };
        }
        catch (Exception ex)
        {
            return new TestResult
            {
                Success = false,
                Exception = ex
            };
        }
    }

    private class TestResult
    {
        public bool Success { get; set; }

        public Exception? Exception { get; set; }
    }
}