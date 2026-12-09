namespace DemographCube.Api.Services.Interfaces;

public sealed record OpenAiResponsesRequest
{
    public required string Model { get; init; }
    public required string Instructions { get; init; }
    public required string Input { get; init; }
    public required string SchemaName { get; init; }
    public required object Schema { get; init; }
    public int MaxOutputTokens { get; init; } = 2500;
    public string? ReasoningEffort { get; init; }
    public string? ServiceTier { get; init; }
}

public interface IOpenAiResponsesClient
{
    Task<string> CreateStructuredOutputAsync(OpenAiResponsesRequest request, CancellationToken cancellationToken = default);
}
