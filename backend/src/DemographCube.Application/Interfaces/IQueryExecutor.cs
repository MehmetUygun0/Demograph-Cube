namespace DemographCube.Application.Interfaces;

public interface IQueryExecutor
{
    Task<List<T>> ExecuteAsync<T>(string query, CancellationToken cancellationToken = default);
}
