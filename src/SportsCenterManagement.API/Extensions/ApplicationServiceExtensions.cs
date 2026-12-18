using SportsCenterManagement.API.BackgroundJobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Http;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Infrastructure.AI;

namespace SportsCenterManagement.API.Extensions;
public static class ApplicationServiceExtensions
{
    /// <summary>Đăng ký Application layer services (Business logic) vào DI container.</summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAuthService,       AuthService>();
        services.AddScoped<IUserService,       UserService>();
        services.AddScoped<IAdminUserService,  AdminUserService>();
        services.AddScoped<IMembershipService, MembershipService>();
        services.AddScoped<IAuditLogService,   AuditLogService>();

        // Flow 2 — Catalog & Schedule Management
        services.AddScoped<ISportService,      SportService>();
        services.AddScoped<IRoomService,       RoomService>();
        services.AddScoped<IClassService,      ClassService>();

        // Flow 3 — Payment, Invoice & Report
        services.AddScoped<IPaymentService,    PaymentService>();
        services.AddScoped<IReportService,     ReportService>();

        // Flow 2 — Booking & Attendance
        services.AddScoped<IBookingService,    BookingService>();

        // Coach năng lực: roster buổi học & hồ sơ mục tiêu học viên
        services.AddScoped<ICoachService, CoachService>();
        services.AddScoped<IWorkoutPlanService, WorkoutPlanService>();
        services.AddScoped<IWorkoutScheduleService, WorkoutScheduleService>();
        services.AddScoped<ISessionResultService, SessionResultService>();
        services.AddScoped<INotificationService, NotificationService>();

        // Receptionist Module — điểm danh & yêu cầu hỗ trợ
        services.AddScoped<ICheckinService,        CheckinService>();
        services.AddScoped<ISupportRequestService, SupportRequestService>();
        services.AddScoped<ICoachAttendanceService, CoachAttendanceService>();

        // Flow 5 & 6 — AI workout recommendation & AI assistant (optional)
        services.AddScoped<IAiWorkoutService,   AiWorkoutService>();
        services.AddScoped<IAiAssistantService, AiAssistantService>();

        // Cấu hình AI (Gemini) — đọc key từ appsettings / user-secrets, KHÔNG hardcode.
        var aiOptions = configuration.GetSection(AiOptions.SectionName).Get<AiOptions.Options>()
            ?? new AiOptions.Options();
        services.AddSingleton(aiOptions.Gemini);
        services.AddHttpClient<IGeminiAiClient, GeminiAiClient>();

        return services;
    }

    /// <summary>Job chạy nền: huỷ đơn online quá hạn + chuyển gói hết hạn sang EXPIRED.</summary>
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services)
    {
        services.AddHostedService<PaymentMaintenanceJob>();
        return services;
    }
}
