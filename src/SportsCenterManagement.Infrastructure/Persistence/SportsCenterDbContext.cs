using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence.EntityConfigurations;

namespace SportsCenterManagement.Infrastructure.Persistence;

public class SportsCenterDbContext(DbContextOptions<SportsCenterDbContext> options) : DbContext(options)
{
    public DbSet<Role>           Roles           => Set<Role>();
    public DbSet<User>           Users           => Set<User>();
    public DbSet<MemberProfile>  MemberProfiles  => Set<MemberProfile>();
    public DbSet<CoachProfile>   CoachProfiles   => Set<CoachProfile>();
    public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();
    public DbSet<Subscription>   Subscriptions   => Set<Subscription>();
    public DbSet<Sport>          Sports          => Set<Sport>();
    public DbSet<Room>           Rooms           => Set<Room>();
    public DbSet<Class>          Classes         => Set<Class>();
    public DbSet<ClassSession>   ClassSessions   => Set<ClassSession>();
    public DbSet<ClassBooking>   ClassBookings   => Set<ClassBooking>();
    public DbSet<Payment>        Payments        => Set<Payment>();
    public DbSet<PaymentEvent>   PaymentEvents   => Set<PaymentEvent>();
    public DbSet<Invoice>        Invoices        => Set<Invoice>();
    public DbSet<AuditLog>       AuditLogs       => Set<AuditLog>();
    public DbSet<WorkoutPlan>    WorkoutPlans    => Set<WorkoutPlan>();
    public DbSet<SessionResult>  SessionResults  => Set<SessionResult>();
    public DbSet<Notification>   Notifications   => Set<Notification>();
    public DbSet<MemberCheckin>  MemberCheckins  => Set<MemberCheckin>();
    public DbSet<SupportRequest> SupportRequests => Set<SupportRequest>();
    public DbSet<CoachAttendance> CoachAttendances => Set<CoachAttendance>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Áp dụng toàn bộ IEntityTypeConfiguration<T> trong assembly này
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SportsCenterDbContext).Assembly);
    }
}
