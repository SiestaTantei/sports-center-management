using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Ai;

namespace SportsCenterManagement.Application.Services.Interfaces;

/// <summary>Flow 6 — Trợ lý AI trả lời câu hỏi về lịch tập, bài tập, gói tập và dịch vụ của trung tâm.</summary>
public interface IAiAssistantService
{
    Task<ServiceResult<AiAssistantResponse>> AskAsync(
        long userId, string roleCode, AiAssistantRequest request, CancellationToken ct = default);
}
