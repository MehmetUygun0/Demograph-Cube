namespace DemographCube.Application.Options;

public sealed class AiOptions
{
    public const string SectionName = "AI";

    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/responses";
    public string Model { get; set; } = "gpt-5.4-nano";
    public string FindModel { get; set; } = "gpt-4.1-mini";
    public string ReasoningEffort { get; set; } = "medium";
    public string ServiceTier { get; set; } = "fast";
    public int MaxOutputTokens { get; set; } = 2500;
}
