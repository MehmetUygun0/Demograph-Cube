using System.Text.RegularExpressions;
using DemographCube.Api.Services.Interfaces;

namespace DemographCube.Api.Services;

public class QueryAuditingService : IQueryAuditingService
{
    private static readonly Regex ForbiddenPattern = new(
        @"\b(SaveChanges(Async)?|Add(Async|Range|RangeAsync)?|Update(Range)?|Remove(Range)?|ExecuteDelete(Async)?|ExecuteUpdate(Async)?|FromSql(Raw|Interpolated)?|ExecuteSql(Raw|Interpolated)?|Database|ChangeTracker|Drop|Delete|Insert|Truncate|Alter|Process)\b|\b(System|File|Environment)\.",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(200));

    public (bool success, string message) CheckTheQuery(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return (false, "Query is not safe");
        }

        if (ForbiddenPattern.IsMatch(query))
        {
            return (false, "Query is not safe");
        }

        return (true, "Query is safe");
    }
}
