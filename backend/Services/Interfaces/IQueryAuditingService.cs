namespace DemographCube.Api.Services.Interfaces;

public interface IQueryAuditingService
{
    public (bool success, string message) CheckTheQuery(string query);
}
