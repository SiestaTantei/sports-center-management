using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.Services.Interfaces;

namespace SportsCenterManagement.API.BackgroundJobs;

/// <summary>
/// Chạy định kỳ (mặc định 60 giây — Payment:MaintenanceIntervalSeconds):
///   1. Đơn online PENDING quá Payment:PendingTimeoutMinutes ⇒ FAILED + subscription CANCELLED.
///   2. Gói FROZEN tới ngày kết thúc bảo lưu ⇒ tự mở lại (cộng bù ngày).
///   3. Gói ACTIVE đã qua end_date ⇒ EXPIRED.
/// Mỗi vòng tạo scope DI mới (DbContext mới) vì BackgroundService là singleton.
/// </summary>
public sealed class PaymentMaintenanceJob(
    IServiceScopeFactory scopeFactory,
    PaymentOptions options,
    ILogger<PaymentMaintenanceJob> logger) : BackgroundService
{
    private DateOnly? lastReminderDate;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(10, options.MaintenanceIntervalSeconds));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var paymentService = scope.ServiceProvider.GetRequiredService<IPaymentService>();

                var expiredPayments = await paymentService.ExpireStalePendingPaymentsAsync(stoppingToken);
                var unfrozen        = await scope.ServiceProvider.GetRequiredService<IMembershipService>()
                    .UnfreezeDueAsync(stoppingToken);
                if (unfrozen > 0) logger.LogInformation("Đã tự mở lại {Count} gói hết thời gian bảo lưu.", unfrozen);
                var expiredSubs     = await paymentService.ExpireEndedSubscriptionsAsync(stoppingToken);
                var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(VietnamClock.Offset).DateTime);
                if (lastReminderDate != today)
                {
                    var reminders = await paymentService.SendMembershipExpiryRemindersAsync(stoppingToken);
                    lastReminderDate = today;
                    if (reminders > 0) logger.LogInformation("Đã tạo {Count} thông báo sắp hết hạn gói.", reminders);
                }

                if (expiredPayments > 0 || expiredSubs > 0)
                    logger.LogInformation(
                        "Payment maintenance: {Payments} đơn quá hạn đã huỷ, {Subs} gói chuyển EXPIRED.",
                        expiredPayments, expiredSubs);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Không để 1 lỗi (VD mất kết nối DB) làm chết job.
                logger.LogError(ex, "Payment maintenance job lỗi, sẽ thử lại ở vòng sau.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
