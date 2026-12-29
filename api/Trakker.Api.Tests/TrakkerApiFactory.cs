using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Trakker.Api.Auth;
using Trakker.Api.Coach;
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

public class FakeGeminiClient : IGeminiClient
{
    private readonly Queue<Func<IReadOnlyList<GeminiContent>, GeminiContent>> _responses = new();
    public int CallCount { get; private set; }

    public void EnqueueResponse(Func<IReadOnlyList<GeminiContent>, GeminiContent> handler) =>
        _responses.Enqueue(handler);

    public void Reset()
    {
        _responses.Clear();
        CallCount = 0;
    }

    public Task<GeminiContent> GenerateContentAsync(
        string systemInstruction,
        IReadOnlyList<GeminiContent> contents,
        IReadOnlyList<GeminiToolDeclaration> tools,
        CancellationToken cancellationToken = default)
    {
        CallCount++;
        if (_responses.Count == 0)
        {
            return Task.FromResult(new GeminiContent("model", [new GeminiPart { Text = "Default fake coach reply." }]));
        }

        var handler = _responses.Dequeue();
        return Task.FromResult(handler(contents));
    }
}

public class TrakkerApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"trakker-test-{Guid.NewGuid()}";
    public FakeGeminiClient FakeGemini { get; } = new();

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

            services.RemoveAll<IGeminiClient>();
            services.AddSingleton<IGeminiClient>(FakeGemini);

            using var scope = services.BuildServiceProvider().CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TrakkerDbContext>();
            db.Database.EnsureCreated();
        });
    }
}
