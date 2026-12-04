using System.ComponentModel.DataAnnotations;

namespace SportsCenterManagement.Application.DTOs.Sports.Requests;

public sealed class CreateSportRequest
{
    [Required(ErrorMessage = "Mã bộ môn không được để trống.")]
    [MaxLength(30, ErrorMessage = "Mã bộ môn tối đa 30 ký tự.")]
    [RegularExpression(@"^[A-Za-z0-9_-]+$", ErrorMessage = "Mã bộ môn chỉ gồm chữ, số, dấu gạch ngang hoặc gạch dưới.")]
    public string Code { get; init; } = default!;

    [Required(ErrorMessage = "Tên bộ môn không được để trống.")]
    [MaxLength(100, ErrorMessage = "Tên bộ môn tối đa 100 ký tự.")]
    public string Name { get; init; } = default!;

    [MaxLength(500)]
    public string? Description { get; init; }
}
