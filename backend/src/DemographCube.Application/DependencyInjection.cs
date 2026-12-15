using DemographCube.Application.Interfaces;
using DemographCube.Application.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace DemographCube.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<IFindModelService, FindModelService>();
        services.AddScoped<IGenerateQueryWithAIService, GenerateQueryWithAIService>();
        services.AddScoped<IMainService, MainService>();

        return services;
    }
}
