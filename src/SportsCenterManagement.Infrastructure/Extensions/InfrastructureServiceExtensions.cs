using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Repositories;
using SportsCenterManagement.Infrastructure.Security;

namespace SportsCenterManagement.Infrastructure.Extensions;

public static class InfrastructureServiceExtensions
{
    /// <summary>Đăng ký EF Core, Repositories và Security services vào DI container.</summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        // ── Database ──────────────────────────────────────────────────────────
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddDbContext<SportsCenterDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations", "public")));

        // ── Repositories ──────────────────────────────────────────────────────
        services.AddScoped<IUserRepository,            UserRepository>();
        services.AddScoped<IMembershipPlanRepository,  MembershipPlanRepository>();
        services.AddScoped<ISubscriptionRepository,    SubscriptionRepository>();
        services.AddScoped<IAuditLogRepository,        AuditLogRepository>();
        services.AddScoped<IClassBookingRepository,    ClassBookingRepository>();

        // Flow 2 — Catalog & Schedule Management
        services.AddScoped<ISportRepository,           SportRepository>();
        services.AddScoped<IRoomRepository,            RoomRepository>();
        services.AddScoped<IClassRepository,           ClassRepository>();
        services.AddScoped<IClassSessionRepository,    ClassSessionRepository>();

        // ── Security ──────────────────────────────────────────────────────────
        services.AddScoped<IJwtService,         JwtService>();
        services.AddScoped<IPasswordHasher,     BcryptPasswordHasher>();
        services.AddScoped<IGoogleAuthService,  GoogleAuthService>();

        return services;
    }
}
