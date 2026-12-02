using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Extensions;

public static class ApplicationServiceExtensions
{
    /// <summary>Đăng ký Application layer services (Business logic) vào DI container.</summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IAuthService,       AuthService>();
        services.AddScoped<IUserService,       UserService>();
        services.AddScoped<IMembershipService, MembershipService>();
        services.AddScoped<IAuditLogService,   AuditLogService>();

        // Flow 2 & 3 — uncomment khi implement:
        // services.AddScoped<IClassService,      ClassService>();
        // services.AddScoped<IBookingService,    BookingService>();
        // services.AddScoped<IPaymentService,    PaymentService>();
        // services.AddScoped<IReportService,     ReportService>();

        return services;
    }
}
