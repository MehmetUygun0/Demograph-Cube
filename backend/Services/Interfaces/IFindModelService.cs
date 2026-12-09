using DemographCube.Api.DTOs;

namespace DemographCube.Api.Services.Interfaces;

public interface IFindModelService
{
    public Task<FindModelResponse> FindModelAsync(string promptOfUser, CancellationToken cancellationToken = default);
}
