using DemographCube.Api.DTOs;

namespace DemographCube.Api.Services.Interfaces;

public interface IGenerateQueryWithAIService
{
    string BuildEntityColumnsText(FindModelResponse findModelResponse);
    Task<string> SendToModelAsync(string input);
}
