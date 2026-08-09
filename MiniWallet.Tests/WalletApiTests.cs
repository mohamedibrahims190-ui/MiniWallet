using System.Net;
using System.Net.Http.Json;
using MiniWallet.DTOs;
using Xunit;

namespace MiniWallet.Tests;

public class WalletApiTests
    : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public WalletApiTests(
        CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateWallet_WithValidRequest_ShouldReturnSuccess()
    {
        var request = new CreateWalletRequest
        {
            Name = "Integration Test User",
            Email = $"test-{Guid.NewGuid()}@example.com",
            MobileNumber = $"9{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 500
        };

        var response = await _client.PostAsJsonAsync(
            "/api/wallets",
            request);

        Assert.True(
            response.StatusCode == HttpStatusCode.OK ||
            response.StatusCode == HttpStatusCode.Created);
    }

    [Fact]
    public async Task DebitWallet_WithInsufficientBalance_ShouldReturnBadRequest()
    {
        // Arrange
        var createRequest = new CreateWalletRequest
        {
            Name = "Debit Test User",
            Email = $"debit-{Guid.NewGuid()}@example.com",
            MobileNumber = $"8{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 100
        };

        var createResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            createRequest);

        var wallet = await createResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        // Act
        var debitRequest = new DebitWalletRequest
        {
            Amount = 200,
            ReferenceId = $"DEBIT-TEST-{Guid.NewGuid()}"
        };

        var response = await _client.PostAsJsonAsync(
            $"/api/wallets/{wallet!.Id}/debit",
            debitRequest);

        // Assert
        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task CreditWallet_WithDuplicateReferenceId_ShouldReturnSameTransaction()
    {
        // Arrange
        var createRequest = new CreateWalletRequest
        {
            Name = "Idempotency Test User",
            Email = $"idempotency-{Guid.NewGuid()}@example.com",
            MobileNumber = $"7{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 100
        };

        var createResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            createRequest);

        var wallet = await createResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        var referenceId = $"CREDIT-IDEMPOTENCY-{Guid.NewGuid()}";

        var creditRequest = new CreditWalletRequest
        {
            Amount = 50,
            ReferenceId = referenceId
        };

        // Act - first request
        var firstResponse = await _client.PostAsJsonAsync(
            $"/api/wallets/{wallet!.Id}/credit",
            creditRequest);

        var firstTransaction = await firstResponse.Content
            .ReadFromJsonAsync<TransactionResponseDto>();

        // Act - same request again
        var secondResponse = await _client.PostAsJsonAsync(
            $"/api/wallets/{wallet.Id}/credit",
            creditRequest);

        var secondTransaction = await secondResponse.Content
            .ReadFromJsonAsync<TransactionResponseDto>();

        // Assert
        Assert.Equal(
            HttpStatusCode.OK,
            firstResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            secondResponse.StatusCode);

        Assert.Equal(
            firstTransaction!.Id,
            secondTransaction!.Id);

        Assert.Equal(
            firstTransaction.ReferenceId,
            secondTransaction.ReferenceId);

        Assert.Equal(
            firstTransaction.BalanceAfter,
            secondTransaction.BalanceAfter);
    }

    [Fact]
    public async Task SameReferenceId_ForDifferentTransaction_ShouldReturnConflict()
    {
        // Arrange
        var createRequest = new CreateWalletRequest
        {
            Name = "Conflict Test User",
            Email = $"conflict-{Guid.NewGuid()}@example.com",
            MobileNumber = $"6{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 100
        };

        var createResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            createRequest);

        var wallet = await createResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        var referenceId = $"CONFLICT-{Guid.NewGuid()}";

        var creditRequest = new CreditWalletRequest
        {
            Amount = 50,
            ReferenceId = referenceId
        };

        var debitRequest = new DebitWalletRequest
        {
            Amount = 20,
            ReferenceId = referenceId
        };

        // First transaction
        var creditResponse = await _client.PostAsJsonAsync(
            $"/api/wallets/{wallet!.Id}/credit",
            creditRequest);

        // Second transaction using same reference
        var debitResponse = await _client.PostAsJsonAsync(
            $"/api/wallets/{wallet.Id}/debit",
            debitRequest);

        // Assert
        Assert.Equal(
            HttpStatusCode.OK,
            creditResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.Conflict,
            debitResponse.StatusCode);
    }

    [Fact]
    public async Task DebitWallet_WithNonExistingWallet_ShouldReturnNotFound()
    {
        // Arrange
        var walletId = 999999;

        var request = new DebitWalletRequest
        {
            Amount = 50,
            ReferenceId = $"NOTFOUND-{Guid.NewGuid()}"
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            $"/api/wallets/{walletId}/debit",
            request);

        // Assert
        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task Transfer_WithSameSenderAndReceiver_ShouldReturnBadRequest()
    {
        // Arrange
        var createRequest = new CreateWalletRequest
        {
            Name = "Transfer Validation Test",
            Email = $"transfer-{Guid.NewGuid()}@example.com",
            MobileNumber = $"5{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 500
        };

        var createResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            createRequest);

        var wallet = await createResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        var transferRequest = new TransferWalletRequest
        {
            FromWalletId = wallet!.Id,
            ToWalletId = wallet.Id,
            Amount = 100,
            ReferenceId = $"TRANSFER-SAME-{Guid.NewGuid()}"
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            "/api/wallets/transfer",
            transferRequest);

        // Assert
        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Transfer_WithValidRequest_ShouldUpdateBothWallets()
    {
        // Arrange - Create sender
        var senderRequest = new CreateWalletRequest
        {
            Name = "Transfer Sender",
            Email = $"sender-{Guid.NewGuid()}@example.com",
            MobileNumber = $"4{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 500
        };

        var senderResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            senderRequest);

        var sender = await senderResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        // Arrange - Create receiver
        var receiverRequest = new CreateWalletRequest
        {
            Name = "Transfer Receiver",
            Email = $"receiver-{Guid.NewGuid()}@example.com",
            MobileNumber = $"3{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 100
        };

        var receiverResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            receiverRequest);

        var receiver = await receiverResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        var transferRequest = new TransferWalletRequest
        {
            FromWalletId = sender!.Id,
            ToWalletId = receiver!.Id,
            Amount = 200,
            ReferenceId = $"TRANSFER-SUCCESS-{Guid.NewGuid()}"
        };

        //Act
        var response = await _client.PostAsJsonAsync(
        "/api/wallets/transfer",
        transferRequest);

        // Assert transfer succeeded
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        // Get sender transaction history
        var senderHistoryResponse = await _client.GetAsync(
            $"/api/wallets/{sender.Id}/transactions");

        Assert.Equal(
            HttpStatusCode.OK,
            senderHistoryResponse.StatusCode);

        // Get receiver transaction history
        var receiverHistoryResponse = await _client.GetAsync(
            $"/api/wallets/{receiver.Id}/transactions");

        Assert.Equal(
            HttpStatusCode.OK,
            receiverHistoryResponse.StatusCode);

        // Read transaction history
        var senderHistory = await senderHistoryResponse.Content
            .ReadFromJsonAsync<TransactionHistoryResponseDto>();

        var receiverHistory = await receiverHistoryResponse.Content
            .ReadFromJsonAsync<TransactionHistoryResponseDto>();

        Assert.NotNull(senderHistory);
        Assert.NotNull(receiverHistory);

        // Find sender's debit transaction
        var senderTransfer = senderHistory.Items
            .First(x =>
                x.ReferenceId == $"{transferRequest.ReferenceId}-DEBIT" &&
                x.Type == "Debit");

        // Find receiver's credit transaction
        var receiverTransfer = receiverHistory.Items
            .First(x =>
                x.ReferenceId == $"{transferRequest.ReferenceId}-CREDIT" &&
                x.Type == "Credit");

        // Verify sender
        Assert.Equal(200, senderTransfer.Amount);
        Assert.Equal(300, senderTransfer.BalanceAfter);

        // Verify receiver
        Assert.Equal(200, receiverTransfer.Amount);
        Assert.Equal(300, receiverTransfer.BalanceAfter);
    }

    [Fact]
    public async Task Transfer_WithInsufficientBalance_ShouldReturnBadRequest()
    {
        // Arrange - Create sender with 100
        var senderRequest = new CreateWalletRequest
        {
            Name = "Transfer Insufficient Sender",
            Email = $"transfer-insufficient-{Guid.NewGuid()}@example.com",
            MobileNumber = $"2{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 100
        };

        var senderResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            senderRequest);

        var sender = await senderResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        // Arrange - Create receiver
        var receiverRequest = new CreateWalletRequest
        {
            Name = "Transfer Insufficient Receiver",
            Email = $"transfer-receiver-{Guid.NewGuid()}@example.com",
            MobileNumber = $"1{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 100
        };

        var receiverResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            receiverRequest);

        var receiver = await receiverResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        var transferRequest = new TransferWalletRequest
        {
            FromWalletId = sender!.Id,
            ToWalletId = receiver!.Id,
            Amount = 200,
            ReferenceId = $"TRANSFER-INSUFFICIENT-{Guid.NewGuid()}"
        };

        // Act
        var response = await _client.PostAsJsonAsync(
            "/api/wallets/transfer",
            transferRequest);

        // Assert
        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Transfer_WithDuplicateReferenceId_ShouldReturnSameTransfer()
    {
        // Arrange - Sender
        var senderRequest = new CreateWalletRequest
        {
            Name = "Transfer Idempotency Sender",
            Email = $"transfer-idempotency-sender-{Guid.NewGuid()}@example.com",
            MobileNumber = $"2{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 500
        };

        var senderResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            senderRequest);

        var sender = await senderResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        // Arrange - Receiver
        var receiverRequest = new CreateWalletRequest
        {
            Name = "Transfer Idempotency Receiver",
            Email = $"transfer-idempotency-receiver-{Guid.NewGuid()}@example.com",
            MobileNumber = $"1{Random.Shared.Next(100000000, 999999999)}",
            InitialBalance = 100
        };

        var receiverResponse = await _client.PostAsJsonAsync(
            "/api/wallets",
            receiverRequest);

        var receiver = await receiverResponse.Content
            .ReadFromJsonAsync<WalletResponseDto>();

        var transferRequest = new TransferWalletRequest
        {
            FromWalletId = sender!.Id,
            ToWalletId = receiver!.Id,
            Amount = 200,
            ReferenceId = $"TRANSFER-IDEMPOTENCY-{Guid.NewGuid()}"
        };

        // Act - First transfer
        var firstResponse = await _client.PostAsJsonAsync(
            "/api/wallets/transfer",
            transferRequest);

        var firstTransfer = await firstResponse.Content
            .ReadFromJsonAsync<TransferResponseDto>();

        // Act - Same transfer again
        var secondResponse = await _client.PostAsJsonAsync(
            "/api/wallets/transfer",
            transferRequest);

        var secondTransfer = await secondResponse.Content
            .ReadFromJsonAsync<TransferResponseDto>();

        // Assert
        Assert.Equal(
            HttpStatusCode.OK,
            firstResponse.StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            secondResponse.StatusCode);

        Assert.Equal(
            firstTransfer!.DebitTransactionId,
            secondTransfer!.DebitTransactionId);

        Assert.Equal(
            firstTransfer.CreditTransactionId,
            secondTransfer.CreditTransactionId);

        Assert.Equal(
            firstTransfer.ReferenceId,
            secondTransfer.ReferenceId);
    }
}