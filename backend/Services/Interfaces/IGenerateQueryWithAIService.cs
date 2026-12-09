using DemographCube.Api.DTOs;

namespace DemographCube.Api.Services.Interfaces;

public interface IGenerateQueryWithAIService
{
    Task<string> GenerateQueryDb(FindModelResponse findModelResponse, string promptOfUser, CancellationToken cancellationToken = default);
}
