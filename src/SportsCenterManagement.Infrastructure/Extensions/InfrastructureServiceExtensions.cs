using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Payments;
using SportsCenterManagement.Infrastructure.Persistence;
using SportsCenterManagement.Infrastructure.Realtime;
using SportsCenterManagement.Infrastructure.Repositories;
using SportsCenterManagement.Infrastructure.Security;

namespace SportsCenterManagement.Infrastructure.Extensions;

public static class InfrastructureServiceExtensions
{
    /// <summary>Đăng ký EF Core, Unit of Work, Repositories, Security và Payment gateway vào DI container.</summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        // ── Database ──────────────────────────────────────────────────────────
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        // ── Realtime: bắt mọi thay đổi dữ liệu để đẩy SignalR (API thay NullRealtimePublisher bằng bản SignalR) ──
        services.TryAddSingleton<IRealtimePublisher, NullRealtimePublisher>();
        services.AddScoped<RealtimeChangeCollector>();
        services.AddScoped<RealtimeSaveChangesInterceptor>();
        services.AddScoped<RealtimeTransactionInterceptor>();

        services.AddDbContext<SportsCenterDbContext>((sp, options) =>
            options.UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations", "public"))
                .AddInterceptors(
                    sp.GetRequiredService<RealtimeSaveChangesInterceptor>(),
                    sp.GetRequiredService<RealtimeTransactionInterceptor>()));

        // ── Unit of Work — transaction dùng chung cho mọi repository trong 1 request ──
        services.AddScoped<IUnitOfWork, UnitOfWork>();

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

        // Flow 3 — Payment, Invoice & Report
        services.AddScoped<IPaymentRepository,         PaymentRepository>();
        services.AddScoped<IPaymentEventRepository,    PaymentEventRepository>();
        services.AddScoped<IInvoiceRepository,         InvoiceRepository>();
        services.AddScoped<IReportRepository,          ReportRepository>();

        // Coach features — kế hoạch tập luyện, kết quả buổi tập, thông báo
        services.AddScoped<IWorkoutPlanRepository,   WorkoutPlanRepository>();
        services.AddScoped<ISessionResultRepository, SessionResultRepository>();
        services.AddScoped<INotificationRepository,  NotificationRepository>();

        // Receptionist Module — điểm danh & yêu cầu hỗ trợ
        services.AddScoped<IMemberCheckinRepository,  MemberCheckinRepository>();
        services.AddScoped<ISupportRequestRepository, SupportRequestRepository>();
        services.AddScoped<ICoachAttendanceRepository, CoachAttendanceRepository>();

        // ── Security ──────────────────────────────────────────────────────────
        services.AddScoped<IJwtService,         JwtService>();
        services.AddScoped<IPasswordHasher,     BcryptPasswordHasher>();
        services.AddScoped<IGoogleAuthService,  GoogleAuthService>();

        // ── Payment gateway — chọn bằng Payment:Gateway ("Mock" | "VietQr" | "PayOS") ──
        var paymentOptions = configuration.GetSection(PaymentOptions.SectionName).Get<PaymentOptions>()
            ?? new PaymentOptions();
        services.AddSingleton(paymentOptions);

        if (paymentOptions.IsPayOs)
        {
            PayOsPaymentGateway.EnsureConfigured(paymentOptions.PayOs);     // thiếu khoá ⇒ dừng ngay khi khởi động
            // HttpClient sống cùng singleton (không tạo mới mỗi request ⇒ không cạn socket).
            services.AddSingleton<IPaymentGateway>(sp => new PayOsPaymentGateway(
                new HttpClient { Timeout = TimeSpan.FromSeconds(10) },
                paymentOptions,
                sp.GetRequiredService<ILogger<PayOsPaymentGateway>>()));
        }
        else if (paymentOptions.IsVietQr)
        {
            VietQrPaymentGateway.EnsureConfigured(paymentOptions.VietQr);   // sai cấu hình ⇒ dừng ngay khi khởi động
            services.AddSingleton<IPaymentGateway, VietQrPaymentGateway>();
        }
        else
            services.AddSingleton<IPaymentGateway, MockPaymentGateway>();

        return services;
    }
}
