using SportsCenterManagement.API.BackgroundJobs;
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

        // Flow 3 — Payment, Invoice & Report
        services.AddScoped<IPaymentService,    PaymentService>();
        services.AddScoped<IReportService,     ReportService>();

        // Flow 2 — uncomment khi implement:
        // services.AddScoped<IClassService,      ClassService>();
        // services.AddScoped<IBookingService,    BookingService>();

        return services;
    }

    /// <summary>Job chạy nền: huỷ đơn online quá hạn + chuyển gói hết hạn sang EXPIRED.</summary>
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services)
    {
        services.AddHostedService<PaymentMaintenanceJob>();
        return services;
    }
}
