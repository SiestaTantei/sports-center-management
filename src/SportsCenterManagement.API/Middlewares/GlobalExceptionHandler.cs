using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Exceptions;

namespace SportsCenterManagement.API.Middlewares;

/// <summary>
/// Global exception handler — bắt mọi exception không được xử lý,
/// log lại và trả về ProblemDetails / ApiResponse thay vì stack trace thô.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is ScheduleConflictException conflictEx)
        {
            logger.LogWarning(conflictEx,
                "Schedule exclusion conflict ({Constraint}) on {Method} {Path}",
                conflictEx.ConstraintName, context.Request.Method, context.Request.Path);

            var errorCode = conflictEx.ConstraintName switch
            {
                "ex_room_schedule_overlap"  => ErrorCodes.RoomConflict,
                "ex_coach_schedule_overlap" => ErrorCodes.CoachConflict,
                _                           => ErrorCodes.ScheduleConflict,
            };

            context.Response.StatusCode  = StatusCodes.Status409Conflict;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(
                ApiResponse.Fail(errorCode, "Lịch buổi học bị trùng khung giờ phòng tập hoặc huấn luyện viên."), ct);
            return true;
        }

        logger.LogError(exception,
            "Unhandled exception on {Method} {Path}",
            context.Request.Method, context.Request.Path);

        var problem = new ProblemDetails
        {
            Status   = StatusCodes.Status500InternalServerError,
            Title    = "Đã xảy ra lỗi không xác định.",
            Detail   = "Vui lòng liên hệ quản trị viên nếu lỗi tiếp tục xảy ra.",
            Instance = context.Request.Path,
        };

        problem.Extensions["errorCode"]  = "INTERNAL_SERVER_ERROR";
        problem.Extensions["traceId"]    = context.TraceIdentifier;
        problem.Extensions["timestamp"]  = DateTimeOffset.UtcNow;

        context.Response.StatusCode  = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }
}
