using SportsCenterManagement.Application.Common;

namespace SportsCenterManagement.API.Extensions;

public static class AuthorizationExtensions
{
    public static IServiceCollection AddRbacAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            // Policy đơn role
            options.AddPolicy("RequireAdmin",
                p => p.RequireRole(RoleCodes.Admin));

            options.AddPolicy("RequireCenterManager",
                p => p.RequireRole(RoleCodes.CenterManager, RoleCodes.Admin));

            options.AddPolicy("RequireCoach",
                p => p.RequireRole(RoleCodes.Coach));

            options.AddPolicy("RequireMember",
                p => p.RequireRole(RoleCodes.Member));

            options.AddPolicy("RequireReceptionist",
                p => p.RequireRole(RoleCodes.Receptionist));

            // Policy multi-role (thường dùng)
            options.AddPolicy("RequireStaff",
                p => p.RequireRole(RoleCodes.Admin, RoleCodes.CenterManager, RoleCodes.Receptionist));

            options.AddPolicy("RequireStaffOrCoach",
                p => p.RequireRole(RoleCodes.Admin, RoleCodes.CenterManager, RoleCodes.Receptionist, RoleCodes.Coach));
        });

        return services;
    }
}
