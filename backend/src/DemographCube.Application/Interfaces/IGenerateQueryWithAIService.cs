using DemographCube.Application.DTOs;

namespace DemographCube.Application.Interfaces;

public interface IGenerateQueryWithAIService
{
    Task<string> GenerateQueryDb(
        FindModelResponse findModelResponse,
        string promptOfUser,
        CancellationToken cancellationToken = default);
}
