using SportsCenterManagement.Application.Common;

namespace SportsCenterManagement.API.Extensions;

public static class AuthorizationExtensions
{
    public static IServiceCollection AddRbacAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            // Policy đơn role — Quản lý trung tâm là vai trò cao nhất của hệ thống.
            options.AddPolicy("RequireCenterManager",
                p => p.RequireRole(RoleCodes.CenterManager));

            options.AddPolicy("RequireCoach",
                p => p.RequireRole(RoleCodes.Coach));

            options.AddPolicy("RequireMember",
                p => p.RequireRole(RoleCodes.Member));

            options.AddPolicy("RequireReceptionist",
                p => p.RequireRole(RoleCodes.Receptionist));

            // Policy multi-role (thường dùng)
            options.AddPolicy("RequireStaff",
                p => p.RequireRole(RoleCodes.CenterManager, RoleCodes.Receptionist));

            options.AddPolicy("RequireStaffOrCoach",
                p => p.RequireRole(RoleCodes.CenterManager, RoleCodes.Receptionist, RoleCodes.Coach));
        });

        return services;
    }
}
