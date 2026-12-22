using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AuthService.Api.Auth;
using AuthService.Application.Features.Auth;
using AuthService.Contracts;
using AuthService.Domain;
using AuthService.Infrastructure.Postgres.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;
using Npgsql;

namespace AuthService.IntegrationTests;

public sealed class AuthFlowTests
{
    [Fact]
    public async Task PermissionPolicyUsesBearerRolesWhenAdminCookieIsAlsoPresent()
    {
        await using var factory = new AuthFactory(TestKey);
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IAdminUserRepository>(new AdminUserRepositoryStub())));
        using var client = host.CreateClient(new() { HandleCookies = false });
        var (email, registered) = await RegisterAsync(client);
        var (_, target) = await RegisterAsync(client);
        var assignmentUri = new Uri($"/auth/admin/users/{target.Id}/roles/Moderator", UriKind.Relative);
        var login = new LoginRequest(email, Password);
        var userToken = await LoginWithBearerAsync();

        using (var scope = host.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
            var account = await manager.FindByIdAsync(registered.Id.ToString());
            Assert.NotNull(account);
            Assert.True((await manager.AddToRoleAsync(account, SystemRoles.Admin)).Succeeded);
        }

        using var cookieLogin = await client.PostAsJsonAsync("/auth/login", login);
        cookieLogin.EnsureSuccessStatusCode();
        var cookie = SetCookieHeaderValue.Parse(Assert.Single(cookieLogin.Headers.GetValues("Set-Cookie")));
        client.DefaultRequestHeaders.Add("Cookie", $"{cookie.Name}={cookie.Value}");
        var usersUri = new Uri("/auth/admin/users", UriKind.Relative);
        using var cookieOnly = await client.GetAsync(usersUri);
        Assert.Equal(HttpStatusCode.Unauthorized, cookieOnly.StatusCode);
        using var cookieOnlyAssignment = await client.PostAsync(assignmentUri, content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, cookieOnlyAssignment.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userToken);
        using var oldBearer = await client.GetAsync(usersUri);
        Assert.Equal(HttpStatusCode.Forbidden, oldBearer.StatusCode);
        using var forbiddenAssignment = await client.PostAsync(assignmentUri, content: null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAssignment.StatusCode);

        var adminToken = await LoginWithBearerAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        using var newBearer = await client.GetAsync(usersUri);
        Assert.Equal(HttpStatusCode.OK, newBearer.StatusCode);
        var users = await newBearer.Content.ReadFromJsonAsync<AdminUserResponse[]>();
        Assert.NotNull(users);
        Assert.Empty(Assert.Single(users).Roles);

        using var invalidRole = await client.PostAsync(
            new Uri($"/auth/admin/users/{target.Id}/roles/User", UriKind.Relative), content: null);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRole.StatusCode);

        using var missingAccount = await client.PostAsync(
            new Uri($"/auth/admin/users/{Guid.Empty}/roles/Moderator", UriKind.Relative), content: null);
        Assert.Equal(HttpStatusCode.NotFound, missingAccount.StatusCode);

        using var assignment = await client.PostAsync(assignmentUri, content: null);
        using var repeatedAssignment = await client.PostAsync(assignmentUri, content: null);
        Assert.Equal(HttpStatusCode.OK, assignment.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repeatedAssignment.StatusCode);

        using var verificationScope = host.Services.CreateScope();
        var userManager = verificationScope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var updatedAccount = await userManager.FindByIdAsync(target.Id.ToString());
        Assert.NotNull(updatedAccount);
        Assert.Equal(1, (await userManager.GetRolesAsync(updatedAccount)).Count(role => role == SystemRoles.Moderator));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userToken);
        using var forbiddenRemoval = await client.DeleteAsync(assignmentUri);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRemoval.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        using var lastAdminRemoval = await client.DeleteAsync(
            new Uri($"/auth/admin/users/{registered.Id}/roles/Admin", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Conflict, lastAdminRemoval.StatusCode);

        using var removal = await client.DeleteAsync(assignmentUri);
        using var repeatedRemoval = await client.DeleteAsync(assignmentUri);
        Assert.Equal(HttpStatusCode.OK, removal.StatusCode);
        Assert.Equal(HttpStatusCode.OK, repeatedRemoval.StatusCode);
        Assert.False(await userManager.IsInRoleAsync(updatedAccount, SystemRoles.Moderator));
        Assert.Equal(registered.Id, Assert.Single(await userManager.GetUsersInRoleAsync(SystemRoles.Admin)).Id);

        async Task<string> LoginWithBearerAsync()
        {
            using var response = await client.PostAsJsonAsync("/auth/login?useJwt=true", login);
            response.EnsureSuccessStatusCode();
            var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
            return payload.GetProperty("accessToken").GetString()!;
        }
    }

    [PostgresFact]
    public async Task ConcurrentRemovalsPreserveOneOfTheLastTwoAdministrators()
    {
        var connection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable(PostgresFactAttribute.ConnectionVariable))
        {
            Database = $"auth_role_test_{Guid.NewGuid():N}",
        };
        var barrier = new ConcurrentRoleDeletionBarrier();
        await using var factory = new AuthFactory(TestKey, postgresConnection: connection.ConnectionString);
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<AuthDbContext>(options => options.AddInterceptors(barrier))));

        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseNpgsql(connection.ConnectionString).Options;
        await using var database = new AuthDbContext(options);
        await database.Database.EnsureCreatedAsync();
        try
        {
            using var client = host.CreateClient();
            var (email, first) = await RegisterAsync(client);
            var (_, second) = await RegisterAsync(client);
            using (var seed = host.Services.CreateScope())
            {
                var manager = seed.ServiceProvider.GetRequiredService<UserManager<Account>>();
                foreach (var id in new[] { first.Id, second.Id })
                {
                    var account = await manager.FindByIdAsync(id.ToString());
                    Assert.NotNull(account);
                    Assert.True((await manager.AddToRoleAsync(account, SystemRoles.Admin)).Succeeded);
                }
            }

            using var login = await client.PostAsJsonAsync("/auth/login?useJwt=true", new LoginRequest(email, Password));
            login.EnsureSuccessStatusCode();
            var payload = await login.Content.ReadFromJsonAsync<JsonElement>();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", payload.GetProperty("accessToken").GetString());

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var firstRemoval = client.DeleteAsync(new Uri($"/auth/admin/users/{first.Id}/roles/Admin", UriKind.Relative), timeout.Token);
            var secondRemoval = client.DeleteAsync(new Uri($"/auth/admin/users/{second.Id}/roles/Admin", UriKind.Relative), timeout.Token);
            await Task.WhenAll(firstRemoval, secondRemoval);
            using var firstResponse = await firstRemoval;
            using var secondResponse = await secondRemoval;
            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict],
                new[] { firstResponse.StatusCode, secondResponse.StatusCode }.Order());

            var survivingId = firstResponse.StatusCode == HttpStatusCode.Conflict ? first.Id : second.Id;
            var users = await client.GetFromJsonAsync<AdminUserResponse[]>("/auth/admin/users");
            Assert.NotNull(users);
            Assert.Equal(survivingId, Assert.Single(users, user => user.Roles.Contains(SystemRoles.Admin)).Id);
        }
        finally
        {
            await database.Database.EnsureDeletedAsync();
        }
    }

    private sealed class ConcurrentRoleDeletionBarrier : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _bothDeleting = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _deletions;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            // Hold the first DELETE until both requests have checked the administrator count.
            if (command.CommandText.Contains("DELETE FROM auth.account_roles", StringComparison.Ordinal))
            {
                if (Interlocked.Increment(ref _deletions) == 2)
                {
                    _bothDeleting.TrySetResult();
                }

                await _bothDeleting.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            }

            return result;
        }
    }

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public const string ConnectionVariable = "AUTHSERVICE_TEST_POSTGRES";

        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            {
                Skip = $"Set {ConnectionVariable} to run against PostgreSQL with permission to create a test database.";
            }
        }
    }

    [Fact]
    public async Task AdminBootstrapWaitsForConfirmedAccountAndIsIdempotent()
    {
        const string email = "bootstrap@example.com";
        var root = new InMemoryDatabaseRoot();
        await using (var firstStart = new AuthFactory(TestKey, root, email))
        {
            using var scope = firstStart.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
            Assert.Empty(await manager.GetUsersInRoleAsync(SystemRoles.Admin));
            Assert.True((await manager.CreateAsync(new Account { UserName = email, Email = email }, Password)).Succeeded);
        }

        await using (var secondStart = new AuthFactory(TestKey, root, email))
        {
            using var scope = secondStart.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
            Assert.Empty(await manager.GetUsersInRoleAsync(SystemRoles.Admin));
            var account = await manager.FindByEmailAsync(email);
            Assert.NotNull(account);
            account.EmailConfirmed = true;
            Assert.True((await manager.UpdateAsync(account)).Succeeded);
        }

        for (var start = 0; start < 2; start++)
        {
            await using var factory = new AuthFactory(TestKey, root, email);
            using var scope = factory.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
            Assert.Equal(email, Assert.Single(await manager.GetUsersInRoleAsync(SystemRoles.Admin)).Email);
        }
    }

    [Fact]
    public async Task RegistrationAssignsUserRole()
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient();
        var (email, _) = await RegisterAsync(client);

        using var scope = factory.Services.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
        var account = await manager.FindByEmailAsync(email);

        Assert.NotNull(account);
        Assert.Equal([SystemRoles.User], await manager.GetRolesAsync(account));
    }

    [Fact]
    public async Task StartupSeedsSystemRolesAndPreservesTheirIdsOnRestart()
    {
        var databaseRoot = new InMemoryDatabaseRoot();
        var firstStart = await ReadRolesAsync(databaseRoot);
        var secondStart = await ReadRolesAsync(databaseRoot);

        Assert.Equal([SystemRoles.Admin, SystemRoles.Employee, SystemRoles.Moderator, SystemRoles.User],
            firstStart.Select(role => role.Name));
        Assert.Equal(firstStart, secondStart);

        static async Task<(string? Name, Guid Id)[]> ReadRolesAsync(InMemoryDatabaseRoot databaseRoot)
        {
            await using var factory = new AuthFactory(TestKey, databaseRoot);
            using var scope = factory.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<RoleManager<Role>>();
            var roles = await manager.Roles.OrderBy(role => role.Name).ToListAsync();
            return roles.Select(role => (role.Name, role.Id)).ToArray();
        }
    }

    [Fact]
    public async Task IdentityCreateAsyncObservesRequestCancellation()
    {
        await using var factory = new AuthFactory(TestKey);
        using var scope = factory.Services.CreateScope();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext { RequestAborted = cancellation.Token };

        try
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
            var account = new Account { Email = "cancelled@example.com", UserName = "cancelled@example.com" };
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.CreateAsync(account, Password));
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    private const string Password = "Integration-Test-Password1!";
    private const string TestKey = "integration-only-signing-key-not-for-production";
    private const string TokenAudience = "IntegrationTests";

    [Fact]
    public async Task RoleAssignmentAppearsInNewLoginAndRefreshedTokens()
    {
        await using var factory = new AuthFactory(TestKey);
        await using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<IRefreshSessionRepository>(provider =>
                new RoleSnapshotRefreshRepository(provider.GetRequiredService<AuthDbContext>()))));
        using var client = host.CreateClient(new() { HandleCookies = false });
        var (email, registered) = await RegisterAsync(client);

        using var originalLogin = await client.PostAsJsonAsync("/auth/login?useJwt=true", new LoginRequest(email, Password));
        var originalToken = await ReadAccessTokenAsync(originalLogin);
        Assert.Equal([SystemRoles.User], ReadRoles(originalToken));
        var refreshCookie = SetCookieHeaderValue.Parse(Assert.Single(originalLogin.Headers.GetValues("Set-Cookie")));

        using (var scope = host.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<Account>>();
            var account = await manager.FindByIdAsync(registered.Id.ToString());
            Assert.NotNull(account);
            Assert.True((await manager.AddToRoleAsync(account, SystemRoles.Admin)).Succeeded);
        }

        using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, "/auth/jwt/refresh");
        refreshRequest.Headers.Add("Cookie", $"refresh_token={refreshCookie.Value}");
        using var refreshed = await client.SendAsync(refreshRequest);
        Assert.Equal([SystemRoles.Admin, SystemRoles.User], ReadRoles(await ReadAccessTokenAsync(refreshed)));

        using var newLogin = await client.PostAsJsonAsync("/auth/login?useJwt=true", new LoginRequest(email, Password));
        Assert.Equal([SystemRoles.Admin, SystemRoles.User], ReadRoles(await ReadAccessTokenAsync(newLogin)));
        Assert.Equal([SystemRoles.User], ReadRoles(originalToken));

        static async Task<string> ReadAccessTokenAsync(HttpResponseMessage response)
        {
            response.EnsureSuccessStatusCode();
            var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
            return payload.GetProperty("accessToken").GetString()!;
        }

        static string[] ReadRoles(string encodedToken) => new JsonWebToken(encodedToken).Claims
            .Where(claim => claim.Type == "role")
            .Select(claim => claim.Value)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    [Theory]
    [InlineData("/auth/login?useJwt=true", "/auth/jwt/refresh")]
    [InlineData("/api/auth/login?useJwt=true", "/api/auth/jwt/refresh")]
    public async Task JwtLoginIssuesBearerAndStoresOnlyRefreshHash(string loginPath, string refreshPath)
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient(new() { HandleCookies = false });
        var (email, account) = await RegisterAsync(client);

        using var login = await client.PostAsJsonAsync(
            loginPath, new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(login.Headers.CacheControl?.NoStore);

        var refresh = SetCookieHeaderValue.Parse(Assert.Single(login.Headers.GetValues("Set-Cookie")));
        Assert.Equal("refresh_token", refresh.Name.Value);
        Assert.True(refresh.HttpOnly);
        Assert.True(refresh.Secure);
        Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Lax, refresh.SameSite);
        Assert.Equal(refreshPath, refresh.Path.Value);
        var rawRefresh = refresh.Value.ToString();
        Assert.Equal(32, Convert.FromHexString(rawRefresh).Length);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var session = Assert.Single(await dbContext.RefreshSessions.ToListAsync());
        Assert.Equal(account.Id, session.UserId);
        Assert.Equal(session.Id, session.FamilyId);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawRefresh))), session.TokenHash);
        Assert.NotEqual(rawRefresh, session.TokenHash);
        Assert.Equal(TimeSpan.FromDays(7), session.ExpiresAt - session.CreatedAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(session.ExpiresAt.ToUnixTimeSeconds()), refresh.Expires);
        Assert.Null(session.RevokedAt);
        Assert.Null(session.ReplacedById);

        var payload = await login.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, payload.EnumerateObject().Count());
        var token = new JsonWebToken(payload.GetProperty("accessToken").GetString()!);
        Assert.Equal(SecurityAlgorithms.HmacSha256, token.Alg);
        Assert.Equal(account.Id.ToString(), token.Subject);
        Assert.Equal(session.FamilyId.ToString(), token.GetClaim("sid").Value);
        Assert.Equal(TokenAudience, token.Issuer);
        Assert.Contains(TokenAudience, token.Audiences);
        Assert.Equal(email, token.GetClaim("email").Value);
        Assert.Equal(email, token.GetClaim("name").Value);
        Assert.Equal(SystemRoles.User, token.GetClaim("role").Value);
        Assert.False(string.IsNullOrWhiteSpace(token.GetClaim("security_stamp").Value));
        Assert.Equal(TimeSpan.FromMinutes(10), token.ValidTo - token.IssuedAt);
        Assert.Equal(token.ValidTo, payload.GetProperty("expiresAt").GetDateTimeOffset().UtcDateTime);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.EncodedToken);
        await AssertCurrentUserAsync(client, account);
    }

    [Fact]
    public async Task CookieLoginGrantsAccessAndLogoutClearsIt()
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var (email, account) = await RegisterAsync(client);

        using var login = await client.PostAsJsonAsync("/auth/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(login.Headers.Contains("Set-Cookie"));
        await AssertCurrentUserAsync(client, account);

        using var logout = await client.PostAsync(new Uri("/auth/logout", UriKind.Relative), content: null);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        using var afterLogout = await client.GetAsync(new Uri("/auth/me", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogout.StatusCode);
    }

    [Fact]
    public async Task JwtLogoutRequiresBearerAuthentication()
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var (email, _) = await RegisterAsync(client);
        using var login = await client.PostAsJsonAsync("/auth/login", new LoginRequest(email, Password));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var response = await client.PostAsync(new Uri("/auth/jwt/logout", UriKind.Relative), content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task RefreshRequiresCookie()
    {
        await using var factory = new AuthFactory(TestKey);
        using var client = factory.CreateClient();
        using var response = await client.PostAsync(new Uri("/auth/jwt/refresh", UriKind.Relative), content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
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

    private static async Task AssertCurrentUserAsync(HttpClient client, CurrentUserResponse expected)
    {
        var currentUser = await client.GetFromJsonAsync<CurrentUserResponse>("/auth/me");
        Assert.NotNull(currentUser);
        Assert.Equal(expected.Id, currentUser.Id);
        Assert.Equal(expected.Email, currentUser.Email);
        Assert.Equal(expected.Roles, currentUser.Roles);
    }

    private static async Task<(string Email, CurrentUserResponse Account)> RegisterAsync(HttpClient client)
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        using var response = await client.PostAsJsonAsync("/auth/register", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (email, new CurrentUserResponse(payload.GetProperty("userId").GetGuid(), email, [SystemRoles.User]));
    }

    // Подменяем ротацию с PostgreSQL-блокировкой, чтобы проверить выпуск JWT в тесте с InMemory.
    private sealed class RoleSnapshotRefreshRepository(AuthDbContext dbContext) : IRefreshSessionRepository
    {
        private readonly RefreshSessionRepository _repository = new(dbContext);

        public Task AddAsync(RefreshSession session, CancellationToken cancellationToken) =>
            _repository.AddAsync(session, cancellationToken);

        public async Task<(Account Account, Guid FamilyId, DateTimeOffset ExpiresAt)?> RotateAsync(
            string presentedHash, string replacementHash, CancellationToken cancellationToken)
        {
            var session = await dbContext.RefreshSessions.SingleAsync(
                session => session.TokenHash == presentedHash, cancellationToken);
            var account = await dbContext.Accounts.SingleAsync(
                account => account.Id == session.UserId, cancellationToken);
            return (account, session.FamilyId, session.ExpiresAt);
        }

        public Task RevokeAsync(Guid userId, Guid familyId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class AuthFactory(string signingKey, InMemoryDatabaseRoot? databaseRoot = null,
        string? bootstrapEmail = null, string? postgresConnection = null)
        : WebApplicationFactory<AuthController>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Jwt:SigningKey"] = signingKey,
                    ["BootstrapAdmin:Email"] = bootstrapEmail,
                    ["Jwt:Issuer"] = TokenAudience,
                    ["Jwt:Audience"] = TokenAudience,
                    ["ConnectionStrings:AuthDbConnection"] = postgresConnection ?? "Host=unused;Database=unused",
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureTestServices(services =>
            {
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                if (postgresConnection is not null)
                {
                    return;
                }

                services.RemoveAll<IDbContextOptionsConfiguration<AuthDbContext>>();
                var root = databaseRoot ?? new InMemoryDatabaseRoot();
                services.AddDbContext<AuthDbContext>(options => options
                    .UseInMemoryDatabase("AuthFlowTests", root)
                    .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
            });
        }
    }
}

internal sealed class AdminUserRepositoryStub : IAdminUserRepository
{
    public Task<IReadOnlyList<AdminUserResponse>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AdminUserResponse>>([new(Guid.Empty, "legacy@example.com", [])]);
}
