# Mini Wallet Backend System

## Overview

## Overview

Mini Wallet is an ASP.NET Core Web API for managing digital wallets and wallet transactions.

The system supports wallet creation, credit, debit, wallet-to-wallet transfers, and transaction history.

The implementation focuses on the core requirements of the assignment, including:

* Duplicate transaction prevention using `ReferenceId`
* Concurrent debit and transfer handling
* Prevention of negative wallet balances
* Atomic wallet transfers
* Optimistic concurrency using `RowVersion`
* Transaction history with pagination and filtering
* Consistent exception handling using `ProblemDetails`
* Integration and concurrency testing

---

## Technology Stack

* **.NET 10**
* **ASP.NET Core Web API**
* **C#**
* **Entity Framework Core**
* **SQL Server**
* **EF Core Code First & Migrations**
* **Swagger / OpenAPI**
* **xUnit** for integration and concurrency testing

---

## How to Run Locally

### Prerequisites

* .NET 10 SDK
* SQL Server
* Visual Studio 2022 or another compatible IDE

### Steps

1. Clone the repository:

```bash
git clone <repository-url>
```

2. Open the project in Visual Studio.

3. Update the SQL Server connection string in `appsettings.json` if required.

4. Restore the project dependencies:

```bash
dotnet restore
```

5. Apply the existing EF Core migrations:

```bash
dotnet ef database update
```

6. Run the application:

```bash
dotnet run
```

7. Open the Swagger URL displayed by the application to test the APIs.

### Run Tests

To run the automated tests:

```bash
dotnet test
```

The current test suite contains *10 tests, all passing**.

---

## Database Setup

The application uses **SQL Server** with **Entity Framework Core Code First**.

### Database

The application database is created and updated using EF Core migrations.

After configuring the SQL Server connection string, run:

```bash
dotnet ef database update
```

This creates the required database and tables from the existing migrations.

### Main Tables

#### Wallet

Stores wallet information and the current balance.

Key fields:

* `Id`
* `Name`
* `Email`
* `MobileNumber`
* `Balance`
* `CreatedAt`
* `UpdatedAt`
* `RowVersion`

#### WalletTransaction

Stores the transaction history for each wallet.

Key fields:

* `Id`
* `WalletId`
* `Type`
* `Amount`
* `BalanceBefore`
* `BalanceAfter`
* `ReferenceId`
* `Status`
* `CreatedAt`

### Database Constraints

The following database configurations are applied:

* Unique `Email`
* Unique `MobileNumber`
* Unique `ReferenceId`
* Decimal precision of `18,2` for monetary values
* `RowVersion` for optimistic concurrency
* Wallet-to-transaction relationship
* Index for transaction-history queries

---

## API List

| Method | Endpoint                               | Description                        |
| ------ | -------------------------------------- | ---------------------------------- |
| `POST` | `/api/wallets`                         | Create a new wallet                |
| `GET`  | `/api/wallets/{id}/balance`            | Get the current wallet balance     |
| `POST` | `/api/wallets/{id}/credit`             | Credit money to a wallet           |
| `POST` | `/api/wallets/{id}/debit`              | Debit money from a wallet          |
| `POST` | `/api/wallets/transfer`                | Transfer money between two wallets |
| `GET`  | `/api/wallets/{walletId}/transactions` | Get wallet transaction history     |

### Transaction History

The transaction-history API supports:

* Pagination
* Transaction filtering
* Date-range filtering

All APIs can also be explored and tested through **Swagger / OpenAPI**.

---

## Duplicate Transactions / Idempotency

Credit and debit requests use a client-provided `ReferenceId` to prevent duplicate transactions.

* If the same `ReferenceId` is submitted again with the **same transaction details**, the existing transaction is returned and a new transaction is not created.
* If the same `ReferenceId` is used with **different transaction details**, the request is rejected with `409 Conflict`.
* The database also enforces a unique constraint on `ReferenceId`.

For transfers, the supplied reference is used to create the related transaction references:

```text
{ReferenceId}-DEBIT
{ReferenceId}-CREDIT
```

The original `ReferenceId` is retained in the transfer response.

---

## Negative Balance Prevention

Before processing a debit, the application checks whether the wallet has sufficient balance.

If the requested amount is greater than the available balance, the debit is rejected with an `InsufficientBalanceException`.

The balance update is also protected by the database concurrency mechanism using `RowVersion`. This is important when multiple requests attempt to debit or update the same wallet at the same time.

Therefore, negative-balance prevention is not based only on the initial balance check; the balance validation works together with the database update and optimistic concurrency handling.

---

## Concurrent Debit Handling

Multiple debit requests can target the same wallet at the same time.

The `Wallet` entity uses a `RowVersion` concurrency token for optimistic concurrency control.

When two requests attempt to update the same wallet concurrently:

1. Each request reads the current wallet state.
2. The debit validates the available balance.
3. The wallet update includes the expected `RowVersion`.
4. If another request has already updated the wallet, the subsequent update detects a concurrency conflict.
5. The conflict is handled and returned as `409 Conflict`.

This prevents a stale wallet state from silently overwriting a newer update.

The approach keeps the implementation simple while providing protection against concurrent wallet updates.

---
## Concurrent Transfer Handling

A transfer updates two wallets: the source wallet and the destination wallet.

The transfer operation uses a database transaction to keep these updates consistent.

For concurrent transfers:

* Wallet updates are protected using `RowVersion` optimistic concurrency.
* If a wallet was changed by another request before the current update is saved, EF Core detects the concurrency conflict.
* The conflict is handled and returned as `409 Conflict`.
* The database transaction is rolled back if the transfer cannot be completed successfully.

This prevents a failed or conflicting transfer from leaving only part of the operation applied.

---
## Atomic Transfers

A transfer consists of:

1. Debiting the source wallet.
2. Crediting the destination wallet.
3. Recording the corresponding transactions.

These operations are executed within a database transaction.

If any part of the transfer fails, the transaction is rolled back. This ensures that the source wallet is not debited without the destination wallet being credited.

For each successful transfer, two transaction records are created:

```text
{ReferenceId}-DEBIT
{ReferenceId}-CREDIT
```

The transfer response continues to use the original `ReferenceId`.

---
## Exception Handling

The application uses ASP.NET Core's `IExceptionHandler` with `ProblemDetails` for centralized exception handling.

Custom exceptions are used for common business and concurrency scenarios:

* `WalletNotFoundException`
* `InsufficientBalanceException`
* `DuplicateReferenceException`
* `ConcurrencyConflictException`

These exceptions are converted into appropriate HTTP responses, such as:

* `404 Not Found` — Wallet does not exist
* `400 Bad Request` — Insufficient balance or invalid business request
* `409 Conflict` — Duplicate reference or concurrency conflict

This keeps error handling consistent across the APIs and avoids exposing internal exception details.

---
## Performance Optimizations

The following basic optimizations were applied:

* **Asynchronous EF Core operations** are used for database access.
* **`CancellationToken`** is supported for asynchronous API operations.
* **`AsNoTracking()`** is used for read-only transaction-history queries to avoid unnecessary change tracking.
* **Database indexes** are configured for frequently queried fields and transaction-history queries.
* **Pagination** is used for transaction history to avoid loading large numbers of records at once.
* Queries retrieve only the data required by the API instead of unnecessarily loading related data.

---
## Testing

The project includes integration and concurrency tests using **xUnit**.

Test classes:

* `WalletApiTests`
* `WalletConcurrencyTests`

The tests use a dedicated SQL Server test database:

```text
MiniWallet_Test
```

Test parallelization is disabled because the integration tests share and reset the same test database:

```csharp
[assembly: CollectionBehavior(DisableTestParallelization = true)]
```

The test suite covers important scenarios such as:

* Wallet creation
* Credit
* Debit
* Transfers
* Duplicate transaction handling
* Insufficient balance
* Concurrent operations
* API responses

### Test Result

**10/10 tests passed successfully.**

---
## Future Improvements

With more time, the following improvements could be considered:

* Add more edge-case and failure-scenario tests.
* Add load testing for concurrent wallet operations.
* Improve test isolation so tests can run independently and in parallel.
* Add structured application logging for easier troubleshooting.
* Add additional API documentation and validation where required.

---

## Project Structure

A simplified project structure:

```text
MiniWallet
│
├── Controllers
│   └── WalletController.cs
│
├── Data
│   └── ApplicationDbContext.cs
│
├── Models
│   ├── Wallet.cs
│   └── WalletTransaction.cs
│
├── DTOs
│
├── Services
│
├── Exceptions
│   ├── WalletNotFoundException.cs
│   ├── InsufficientBalanceException.cs
│   ├── DuplicateReferenceException.cs
│   └── ConcurrencyConflictException.cs
│
├── Migrations
│
├── Tests
│   ├── WalletApiTests.cs
│   └── WalletConcurrencyTests.cs
│
├── Program.cs
├── appsettings.json
└── README.md
│
├──MiniWallet.Tests        ← Separate xUnit test project
    ├── CustomWebApplicationFactory.cs
    ├── TestDatabaseFactory.cs
    ├── TestLogger.cs
    ├── WalletApiTests.cs
    ├── WalletConcurrencyTests.cs
    └── AssemblyInfo.cs
```

---

## Summary

Mini Wallet demonstrates a backend implementation focused on correctness, consistency, and reliability for wallet-based financial operations.

The key design considerations are:

* **Idempotency** to prevent duplicate transactions
* **Optimistic concurrency** to handle competing updates
* **Database transactions** to maintain atomic transfers
* **Balance validation** to prevent insufficient-fund debits
* **Database constraints and indexes** for data integrity and performance
* **Pagination and `AsNoTracking()`** for efficient read operations
* **Global exception handling** for consistent API error responses
* **Automated integration and concurrency tests** to validate critical behavior

The current implementation has *10/10 tests passing** and satisfies the core functional and reliability requirements of the Mini Wallet backend assignment.
