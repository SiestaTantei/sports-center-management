using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Users.Requests;

/// <summary>
/// CENTER_MANAGER cập nhật hồ sơ chuyên môn của Huấn luyện viên.
/// Field nào null thì giữ nguyên.
/// </summary>
public sealed class UpdateCoachProfileRequest
{
    [MaxLength(2000)]
    public string? Bio { get; init; }

    /// <summary>Danh sách chuyên môn, VD ["Yoga", "Pilates"]. Lưu dạng JSON array.</summary>
    [MaxLength(20, ErrorMessage = "Tối đa 20 chuyên môn.")]
    public List<string>? Specialties { get; init; }

    [MaxLength(1000)]
    public string? Certifications { get; init; }

    [Range(0, 60, ErrorMessage = "Số năm kinh nghiệm phải từ 0 đến 60.")]
    public short? ExperienceYears { get; init; }
}
