namespace DemographCube.Application.DTOs;

public sealed record PromptRequest
{
    public const int MinPromptLength = 5;
    public const int MaxPromptLength = 1000;
    public const int MinWordCount = 3;

    public string Prompt { get; init; } = string.Empty;
}
