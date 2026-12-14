using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Trakker.Api.Auth;
using Trakker.Api.Data;

namespace Trakker.Api.Tests;

public class FakeOAuthIdTokenValidator : IOAuthIdTokenValidator
{
    public Task<ValidatedExternalIdentity> ValidateAsync(
        string provider,
        string idToken,
        CancellationToken cancellationToken = default)
    {
        // Format in tests: "<providerUserId>|<email>|<displayName>"
        var parts = idToken.Split('|');
        var sub = parts.ElementAtOrDefault(0) ?? "sub-123";
        var email = parts.ElementAtOrDefault(1);
        var name = parts.ElementAtOrDefault(2);
        return Task.FromResult(new ValidatedExternalIdentity(provider.ToLowerInvariant(), sub, email, name));
    }
}

public class TrakkerApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"trakker-test-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "",
                ["Jwt:SigningKey"] = "test-only-signing-key-that-is-at-least-32-chars!",
                ["Auth:EnableDevLogin"] = "true"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<TrakkerDbContext>>();
            services.RemoveAll<TrakkerDbContext>();

            services.AddDbContext<TrakkerDbContext>(options =>
            {
                options.UseInMemoryDatabase(_dbName);
            });

            services.RemoveAll<IOAuthIdTokenValidator>();
            services.AddSingleton<IOAuthIdTokenValidator, FakeOAuthIdTokenValidator>();

            using var scope = services.BuildServiceProvider().CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrakkerDbContext>();
            db.Database.EnsureCreated();
        });
    }
}
