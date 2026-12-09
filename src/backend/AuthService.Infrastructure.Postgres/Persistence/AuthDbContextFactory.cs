using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AuthService.Infrastructure.Postgres.Persistence;

public sealed class AuthDbContextFactory : IDesignTimeDbContextFactory<AuthDbContext>
{
    public AuthDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AuthDbContext>();

        // Сборке migration bundle нужна модель и провайдер. Compose передаёт
        // реальную строку подключения при запуске bundle через --connection.
        options.UseNpgsql(
            Environment.GetEnvironmentVariable("ConnectionStrings__AuthDbConnection"),
            postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", "auth"));

        return new AuthDbContext(options.Options);
    }
}
