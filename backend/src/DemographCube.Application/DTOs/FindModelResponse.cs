using DemographCube.Domain.Enums;

namespace DemographCube.Application.DTOs;

public sealed record FindModelResponse
{
    public EntityTypes EntityType { get; init; }
    public bool Success { get; init; }
}
