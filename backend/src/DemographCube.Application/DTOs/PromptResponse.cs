using DemographCube.Domain.Enums;

namespace DemographCube.Application.DTOs;

public sealed record PromptResponse
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public EntityTypes? EntityType { get; init; }
    public string? GeneratedQuery { get; init; }
    public List<object>? Data { get; init; }
}
