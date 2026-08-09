using Microsoft.EntityFrameworkCore;
using MiniWallet.Data;

namespace MiniWallet.Tests;

public static class TestDatabaseFactory
{
    private const string ConnectionString =
        "Server=localhost;Database=MiniWallet_Test;User Id=sa;Password=Sql@12345;TrustServerCertificate=True;";

    public static WalletDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<WalletDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

        return new WalletDbContext(options);
    }
}