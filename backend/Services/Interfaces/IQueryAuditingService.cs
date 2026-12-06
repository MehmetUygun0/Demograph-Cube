namespace DemographCube.Api.Services.Interfaces;

public interface IQueryAuditingService
{
    (bool success, string message) CheckTheQuery(string query);
}
