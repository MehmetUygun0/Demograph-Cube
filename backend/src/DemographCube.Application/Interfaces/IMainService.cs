using DemographCube.Application.DTOs;

namespace DemographCube.Application.Interfaces;

public interface IMainService
{
    Task<PromptResponse> ProcessPromptAsync(
        string prompt,
        CancellationToken cancellationToken = default,
        Func<string, string, Task>? onStatus = null);

    Task<List<T>> RunTheQueryAsync<T>(string query, CancellationToken cancellationToken = default);
}
