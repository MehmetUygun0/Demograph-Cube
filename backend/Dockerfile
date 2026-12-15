FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/DemographCube.Domain/DemographCube.Domain.csproj src/DemographCube.Domain/
COPY src/DemographCube.Application/DemographCube.Application.csproj src/DemographCube.Application/
COPY src/DemographCube.Infrastructure/DemographCube.Infrastructure.csproj src/DemographCube.Infrastructure/
COPY src/DemographCube.Api/DemographCube.Api.csproj src/DemographCube.Api/
RUN dotnet restore src/DemographCube.Api/DemographCube.Api.csproj

COPY src/ src/
RUN dotnet publish src/DemographCube.Api/DemographCube.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "DemographCube.Api.dll"]
