using DemographCube.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace DemographCube.Infrastructure.Persistence;

public sealed class DatabaseHealthChecker : IDatabaseHealthChecker
{
    private readonly TrCubeContext _context;
    private readonly ILogger<DatabaseHealthChecker> _logger;

    public DatabaseHealthChecker(TrCubeContext context, ILogger<DatabaseHealthChecker> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Veritabanı sağlık kontrolü başarısız oldu.");
            return false;
        }
    }
}
