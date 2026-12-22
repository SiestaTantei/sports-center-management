using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Quản lý trung tâm là vai trò cao nhất. Để các Quản lý không khoá lẫn nhau tuỳ ý: chỉ người đã tạo
/// tài khoản Quản lý đó (created_by) mới được khoá / vô hiệu hoá nó. Dùng chung cho trang Người dùng và Tài khoản nội bộ.
/// </summary>
public static class ManagerAccountGuard
{
    public static string? CheckStatusChange(User target, long actorId) =>
        target.Role?.Code == RoleCodes.CenterManager && target.CreatedBy != actorId
            ? $"Không thể khoá / vô hiệu hoá Quản lý \"{target.FullName}\": chỉ người đã tạo tài khoản này mới có quyền."
            : null;
}
