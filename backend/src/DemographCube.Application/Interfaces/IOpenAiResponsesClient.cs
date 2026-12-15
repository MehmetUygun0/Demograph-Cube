using DemographCube.Application.DTOs;

namespace DemographCube.Application.Interfaces;

public interface IOpenAiResponsesClient
{
    Task<string> CreateStructuredOutputAsync(
        OpenAiResponsesRequest request,
        CancellationToken cancellationToken = default);
}
