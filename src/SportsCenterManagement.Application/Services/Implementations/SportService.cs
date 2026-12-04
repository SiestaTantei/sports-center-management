using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Sports.Queries;
using SportsCenterManagement.Application.DTOs.Sports.Requests;
using SportsCenterManagement.Application.DTOs.Sports.Responses;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

public sealed class SportService(
    ISportRepository    sportRepo,
    IAuditLogRepository auditLogRepo) : ISportService
{
    public async Task<ServiceResult<IReadOnlyList<SportResponse>>> GetAllAsync(
        SportFilterQuery query, CancellationToken ct = default)
    {
        var sports = await sportRepo.GetAllAsync(query.IsActive, query.Keyword, ct);
        var result = sports.Select(SportMapper.ToResponse).ToList();
        return ServiceResult<IReadOnlyList<SportResponse>>.Success(result);
    }

    public async Task<ServiceResult<SportResponse>> GetByIdAsync(int sportId, CancellationToken ct = default)
    {
        var sport = await sportRepo.GetByIdAsync(sportId, ct);
        return sport is null
            ? ServiceResult<SportResponse>.Failure(ErrorCodes.SportNotFound, "Không tìm thấy bộ môn.")
            : ServiceResult<SportResponse>.Success(SportMapper.ToResponse(sport));
    }

    public async Task<ServiceResult<SportResponse>> CreateAsync(
        CreateSportRequest request, long actorId, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await sportRepo.GetByCodeAsync(code, ct) is not null)
            return ServiceResult<SportResponse>.Failure(
                ErrorCodes.Conflict, $"Mã bộ môn '{code}' đã tồn tại.");

        var sport = new Sport
        {
            Code        = code,
            Name        = request.Name.Trim(),
            Description = request.Description?.Trim(),
            IsActive    = true,
            CreatedAt   = DateTimeOffset.UtcNow,
        };

        await sportRepo.AddAsync(sport, ct);
        await sportRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "CREATE_SPORT",
            entityType: "Sport",
            entityId:   sport.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new { sport.Code, sport.Name, sport.IsActive }),
            ct:         ct);

        return ServiceResult<SportResponse>.Success(SportMapper.ToResponse(sport));
    }

    public async Task<ServiceResult<SportResponse>> UpdateAsync(
        int sportId, UpdateSportRequest request, long actorId, CancellationToken ct = default)
    {
        var sport = await sportRepo.GetByIdAsync(sportId, ct);
        if (sport is null)
            return ServiceResult<SportResponse>.Failure(ErrorCodes.SportNotFound, "Không tìm thấy bộ môn.");

        if (!string.IsNullOrWhiteSpace(request.Code))
        {
            var newCode = request.Code.Trim().ToUpperInvariant();
            if (!string.Equals(sport.Code, newCode, StringComparison.OrdinalIgnoreCase))
            {
                var existing = await sportRepo.GetByCodeAsync(newCode, ct);
                if (existing is not null && existing.Id != sport.Id)
                    return ServiceResult<SportResponse>.Failure(
                        ErrorCodes.Conflict, $"Mã bộ môn '{newCode}' đã tồn tại.");

                sport.Code = newCode;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
            sport.Name = request.Name.Trim();

        if (request.Description is not null)
            sport.Description = request.Description.Trim();

        if (request.IsActive.HasValue)
            sport.IsActive = request.IsActive.Value;

        sportRepo.Update(sport);
        await sportRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "UPDATE_SPORT",
            entityType: "Sport",
            entityId:   sport.Id.ToString(),
            newValues:  JsonSerializer.Serialize(new { sport.Code, sport.Name, sport.IsActive }),
            ct:         ct);

        return ServiceResult<SportResponse>.Success(SportMapper.ToResponse(sport));
    }

    public async Task<ServiceResult> DeactivateAsync(int sportId, long actorId, CancellationToken ct = default)
    {
        var sport = await sportRepo.GetByIdAsync(sportId, ct);
        if (sport is null)
            return ServiceResult.Failure(ErrorCodes.SportNotFound, "Không tìm thấy bộ môn.");

        if (!sport.IsActive)
            return ServiceResult.Success();

        sport.IsActive = false;
        sportRepo.Update(sport);
        await sportRepo.SaveChangesAsync(ct);

        await auditLogRepo.LogAsync(
            actorId:    actorId,
            action:     "DEACTIVATE_SPORT",
            entityType: "Sport",
            entityId:   sport.Id.ToString(),
            oldValues:  JsonSerializer.Serialize(new { IsActive = true }),
            newValues:  JsonSerializer.Serialize(new { IsActive = false }),
            ct:         ct);

        return ServiceResult.Success();
    }
}
