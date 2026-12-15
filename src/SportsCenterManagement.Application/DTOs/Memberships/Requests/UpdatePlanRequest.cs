using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Memberships.Requests;

public sealed class UpdatePlanRequest
{
    [MinLength(2)]
    [MaxLength(120)]
    public string? Name { get; init; }

    [MaxLength(500)]
    public string? Description { get; init; }

    [Range(1, 3650)]
    public int? DurationDays { get; init; }

    /// <summary>0 = không giới hạn (set null), dương = giới hạn số buổi.</summary>
    [Range(0, 10000)]
    public int? MaxClasses { get; init; }

    [Range(0, 99999999)]
    public decimal? Price { get; init; }

    public bool? IsActive { get; init; }

    /// <summary>Null = giữ nguyên; mảng (kể cả rỗng) = thay toàn bộ quyền lợi.</summary>
    [MaxLength(PlanBenefits.MaxItems)]
    public List<string>? Benefits { get; init; }
}

/// <summary>Chuẩn hoá danh sách quyền lợi gói → chuỗi JSON lưu cột benefits (jsonb).</summary>
public static class PlanBenefits
{
    public const int MaxItems  = 6;
    public const int MaxLength = 100;

    /// <summary>Bỏ dòng trống / trùng, cắt khoảng trắng. Trả null + lỗi nếu có dòng quá dài.</summary>
    public static (string? Json, string? Error) Normalize(IEnumerable<string>? items)
    {
        var list = (items ?? [])
            .Select(s => (s ?? string.Empty).Trim())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (list.Count > MaxItems)
            return (null, $"Tối đa {MaxItems} quyền lợi.");
        if (list.FirstOrDefault(s => s.Length > MaxLength) is { } tooLong)
            return (null, $"Mỗi quyền lợi tối đa {MaxLength} ký tự (\"{tooLong[..30]}…\").");

        return (System.Text.Json.JsonSerializer.Serialize(list), null);
    }
}
