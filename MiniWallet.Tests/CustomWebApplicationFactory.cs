using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniWallet.Data;

namespace MiniWallet.Tests;

public class CustomWebApplicationFactory
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            var descriptor = services
                .SingleOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<WalletDbContext>));

            if (descriptor is not null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<WalletDbContext>(options =>
            {
                options.UseSqlServer(
                    "Server=localhost;Database=MiniWallet_Test;User Id=sa;Password=Sql@12345;TrustServerCertificate=True;");
            });
        });
    }
}