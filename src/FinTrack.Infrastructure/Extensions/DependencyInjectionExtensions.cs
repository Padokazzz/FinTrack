using FinTrack.Application.Interfaces.Repositories;
using FinTrack.Application.Interfaces.Security;
using FinTrack.Infrastructure.Authentication;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Messaging;
using FinTrack.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinTrack.Infrastructure.Extensions;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString) &&
            configuration["DATABASE_URL"] is { Length: > 0 } databaseUrl)
        {
            connectionString = PostgresConnection.FromUrl(databaseUrl);
        }

        services.AddSingleton<MessageIntegrity>();
        services.AddSingleton<SignOutboxMessages>();
        services.AddDbContext<FinTrackDbContext>((provider, options) =>
            options.UseNpgsql(connectionString).AddInterceptors(provider.GetRequiredService<SignOutboxMessages>()));

        services.AddScoped<FinTrack.Infrastructure.Reports.CsvReportService>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ITransactionRepository, TransactionRepository>();
        services.AddScoped<ITransferRepository, TransferRepository>();

        services.Configure<JwtSettings>(configuration.GetSection("Jwt"));

        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

        return services;
    }
}
