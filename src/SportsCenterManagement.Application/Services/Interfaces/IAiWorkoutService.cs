using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Ai;

namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>Flow 5 — Gợi ý kế hoạch tập luyện bằng AI dựa trên mục tiêu, trình độ và lịch sử tập.</summary>
public interface IAiWorkoutService
{
    /// <summary>Gợi ý cho một hội viên cụ thể (HLV dùng) — có kiểm tra quyền ở controller.</summary>
    Task<ServiceResult<AiWorkoutRecommendationResponse>> RecommendForMemberAsync(
        long memberId, AiWorkoutRecommendationRequest request, CancellationToken ct = default);

    /// <summary>Hội viên tự xin gợi ý cho chính mình.</summary>
    Task<ServiceResult<AiWorkoutRecommendationResponse>> RecommendForSelfAsync(
        long memberId, AiWorkoutRecommendationRequest request, CancellationToken ct = default);

    /// <summary>Gợi ý kế hoạch cho CẢ LỚP (HLV) — kèm thông tin từng học viên để cân nhắc.</summary>
    Task<ServiceResult<AiClassRecommendationResponse>> RecommendForClassAsync(
        long coachId, int classId, AiClassRecommendationRequest request, CancellationToken ct = default);
}
