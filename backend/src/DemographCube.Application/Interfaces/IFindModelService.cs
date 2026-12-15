using DemographCube.Application.DTOs;

namespace DemographCube.Application.Interfaces;

public interface IFindModelService
{
    Task<FindModelResponse> FindModelAsync(string promptOfUser, CancellationToken cancellationToken = default);
}
