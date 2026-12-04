namespace SportsCenterManagement.Domain.Exceptions;

/// <summary>
/// Ngoại lệ biểu diễn lỗi vi phạm ràng buộc chống trùng lịch ở tầng CSDL
/// (PostgreSQL EXCLUDE USING gist — SqlState 23P01).
/// </summary>
public sealed class ScheduleConflictException(
    string? constraintName,
    string message,
    Exception? innerException = null) : Exception(message, innerException)
{
    public string SqlState => "23P01";
    public string? ConstraintName { get; } = constraintName;
}
