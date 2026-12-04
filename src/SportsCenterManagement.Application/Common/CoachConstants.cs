namespace SportsCenterManagement.Application.Common;

public static class WorkoutPlanStatus
{
    public const string Draft     = "DRAFT";
    public const string Active    = "ACTIVE";
    public const string Completed = "COMPLETED";
    public const string Archived  = "ARCHIVED";
}

public static class NotificationType
{
    public const string General        = "GENERAL";
    public const string Reminder       = "REMINDER";
    public const string ScheduleChange = "SCHEDULE_CHANGE";
}
