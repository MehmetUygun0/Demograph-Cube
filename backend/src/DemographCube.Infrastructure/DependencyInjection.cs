using DemographCube.Application.Interfaces;
using DemographCube.Application.Options;
using DemographCube.Infrastructure.AI;
using DemographCube.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DemographCube.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
        }

        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));

        services.AddDbContextPool<TrCubeContext>(
            options => options
                .UseSqlServer(connectionString, sql => sql.CommandTimeout(30))
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking),
            poolSize: 128);

        services.AddHttpClient<IOpenAiResponsesClient, OpenAiResponsesClient>();
        services.AddScoped<IQueryAuditingService, QueryAuditingService>();
        services.AddScoped<IQueryExecutor, RoslynQueryExecutor>();
        services.AddScoped<IDatabaseHealthChecker, DatabaseHealthChecker>();

        return services;
    }
}
