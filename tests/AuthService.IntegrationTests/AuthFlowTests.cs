using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AuthService.Api.Auth;
using AuthService.Contracts;
using AuthService.Infrastructure.Postgres.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.IntegrationTests;

public sealed class AuthFlowTests
{
    private const string Password = "Integration-Test-Password1!";
    private const string TestKey = "integration-only-signing-key-not-for-production";
    private const string TokenAudience = "IntegrationTests";

    [Fact]
    public async Task JwtLoginReturnsClaimsAndGrantsAccessWithoutCookie()
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient(new() { HandleCookies = false });
        var (email, account) = await RegisterAsync(client);

        using var login = await client.PostAsJsonAsync(
            "/auth/login?useJwt=true", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.False(login.Headers.Contains("Set-Cookie"));

        var payload = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = new JsonWebToken(payload.GetProperty("accessToken").GetString()!);
        Assert.Equal(SecurityAlgorithms.HmacSha256, token.Alg);
        Assert.Equal(account.Id.ToString(), token.Subject);
        Assert.Equal(TokenAudience, token.Issuer);
        Assert.Contains(TokenAudience, token.Audiences);
        Assert.Equal(email, token.GetClaim("email").Value);
        Assert.Equal(email, token.GetClaim("name").Value);
        Assert.False(string.IsNullOrWhiteSpace(token.GetClaim("security_stamp").Value));
        Assert.Equal(TimeSpan.FromMinutes(20), token.ValidTo - token.IssuedAt);
        Assert.Equal(token.ValidTo, payload.GetProperty("expiresAt").GetDateTimeOffset().UtcDateTime);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.EncodedToken);
        Assert.Equal(account, await client.GetFromJsonAsync<CurrentUserResponse>("/auth/me"));
    }

    [Fact]
    public async Task CookieLoginStillGrantsAccess()
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var (email, account) = await RegisterAsync(client);

        using var login = await client.PostAsJsonAsync("/auth/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(login.Headers.Contains("Set-Cookie"));
        Assert.Equal(account, await client.GetFromJsonAsync<CurrentUserResponse>("/auth/me"));
    }

    [Fact]
    public async Task JwtLoginRejectsWrongPassword()
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient();
        var (email, _) = await RegisterAsync(client);

        using var login = await client.PostAsJsonAsync(
            "/auth/login?useJwt=true", new LoginRequest(email, "wrong-password"));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.False(login.Headers.Contains("Set-Cookie"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MeRejectsExpiredTokenOrTokenSignedWithAnotherKey(bool expired)
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient(new() { HandleCookies = false });
        var now = DateTime.UtcNow;
        var key = expired ? TestKey : "different-integration-test-key-not-for-production";
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = TokenAudience,
            Audience = TokenAudience,
            NotBefore = now.AddMinutes(-2),
            IssuedAt = now.AddMinutes(-2),
            Expires = expired ? now.AddMinutes(-1) : now.AddMinutes(1),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = Guid.NewGuid().ToString(),
                ["email"] = "test@example.com",
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256),
        });

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.GetAsync(new Uri("/auth/me", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("", "JWT signing key is not configured.")]
    [InlineData("short", "JWT signing key must be at least 32 bytes long for HS256.")]
    public async Task StartupRejectsInvalidSigningKey(string key, string expectedMessage)
    {
        await using var factory = new AuthFactory(key);
        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Equal(expectedMessage, exception.Message);
    }

    private static async Task<(string Email, CurrentUserResponse Account)> RegisterAsync(HttpClient client)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        using var response = await client.PostAsJsonAsync("/auth/register", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (email, new CurrentUserResponse(payload.GetProperty("userId").GetGuid(), email));
    }

    private sealed class AuthFactory(string signingKey) : WebApplicationFactory<AuthController>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:SigningKey"] = signingKey,
                    ["Jwt:Issuer"] = TokenAudience,
                    ["Jwt:Audience"] = TokenAudience,
                    ["Jwt:ExpireMinutes"] = "20",
                    ["ConnectionStrings:AuthDbConnection"] = "Host=unused;Database=unused",
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureTestServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.RemoveAll<IDbContextOptionsConfiguration<AuthDbContext>>();
                var databaseName = Guid.NewGuid().ToString();
                services.AddDbContext<AuthDbContext>(options => options.UseInMemoryDatabase(databaseName));
            });
        }
    }
}
