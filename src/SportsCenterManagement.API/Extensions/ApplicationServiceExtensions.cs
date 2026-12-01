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

        // Flow 2 — Catalog & Schedule Management (Người 1)
        services.AddScoped<ISportService,      SportService>();
        services.AddScoped<IRoomService,       RoomService>();
        services.AddScoped<IClassService,      ClassService>();

        // Flow 2 (Người 2) & Flow 3 — uncomment khi implement:
        // services.AddScoped<IBookingService,    BookingService>();
        // services.AddScoped<IPaymentService,    PaymentService>();
        // services.AddScoped<IReportService,     ReportService>();

        return services;
    }
}
