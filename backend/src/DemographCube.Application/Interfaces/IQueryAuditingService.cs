namespace DemographCube.Application.Interfaces;

public interface IQueryAuditingService
{
    (bool success, string message) CheckTheQuery(string query);
}
