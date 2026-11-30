using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.Extensions;

public static class ApplicationServiceExtensions
{
    /// <summary>Đăng ký Application layer services (Business logic) vào DI container.</summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();

        // TODO: Tuần 2 — uncomment khi implement các service còn lại
        // services.AddScoped<IUserService,       UserService>();
        // services.AddScoped<IMembershipService, MembershipService>();
        // services.AddScoped<IClassService,      ClassService>();
        // services.AddScoped<IBookingService,    BookingService>();
        // services.AddScoped<IPaymentService,    PaymentService>();
        // services.AddScoped<IReportService,     ReportService>();

        return services;
    }
}
