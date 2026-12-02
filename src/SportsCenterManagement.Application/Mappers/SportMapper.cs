using SportsCenterManagement.Application.DTOs.Sports.Responses;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Mappers;

public static class SportMapper
{
    public static SportResponse ToResponse(Sport sport) => new()
    {
        SportId     = sport.Id,
        Code        = sport.Code,
        Name        = sport.Name,
        Description = sport.Description,
        IsActive    = sport.IsActive,
        CreatedAt   = sport.CreatedAt,
    };
}
