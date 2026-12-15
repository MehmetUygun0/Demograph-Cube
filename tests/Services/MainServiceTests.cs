using DemographCube.Application.DTOs;
using DemographCube.Application.Interfaces;
using DemographCube.Application.Services;
using DemographCube.Domain.Entities;
using DemographCube.Domain.Enums;
using DemographCube.Infrastructure.Persistence;
using Microsoft.CodeAnalysis.Scripting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace DemographCube.Api.Tests.Services;

public class MainServiceTests
{
    private readonly Mock<IFindModelService> _findModelMock = new();
    private readonly Mock<IGenerateQueryWithAIService> _generateQueryMock = new();
    private readonly Mock<IQueryAuditingService> _auditingMock = new();

    private static TrCubeContext CreateInMemoryContext()
    {
        var dbName = Guid.NewGuid().ToString();

        var seedOptions = new DbContextOptionsBuilder<SeedDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        using (var seedContext = new SeedDbContext(seedOptions))
        {
            seedContext.DimCity.AddRange(
                new DimCity { CityKey = 6, CityName = "ankara" },
                new DimCity { CityKey = 34, CityName = "istanbul" },
                new DimCity { CityKey = 35, CityName = "izmir" });
            seedContext.SaveChanges();
        }

        var options = new DbContextOptionsBuilder<TrCubeContext>()
            .UseInMemoryDatabase(dbName)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            .Options;

        return new TrCubeContext(options);
    }

    private sealed class SeedDbContext(DbContextOptions<SeedDbContext> options) : DbContext(options)
    {
        public DbSet<DimCity> DimCity => Set<DimCity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<DimCity>().HasKey(e => e.CityKey);
        }
    }

    private MainService CreateSut(TrCubeContext context)
    {
        var executor = new RoslynQueryExecutor(
            context,
            NullLogger<RoslynQueryExecutor>.Instance);

        return new MainService(
            _findModelMock.Object,
            _generateQueryMock.Object,
            _auditingMock.Object,
            executor,
            NullLogger<MainService>.Instance);
    }

    [Fact]
    public async Task ProcessPromptAsync_ReturnsFailure_WhenFindModelFails()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);

        _findModelMock
            .Setup(x => x.FindModelAsync("ilgisiz soru", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FindModelResponse { Success = false });

        var result = await sut.ProcessPromptAsync("ilgisiz soru");

        Assert.False(result.Success);
        Assert.Null(result.EntityType);
        Assert.Null(result.GeneratedQuery);
        _generateQueryMock.Verify(
            x => x.GenerateQueryDb(It.IsAny<FindModelResponse>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _auditingMock.Verify(x => x.CheckTheQuery(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ProcessPromptAsync_ReturnsFailure_WhenGeneratedQueryIsEmpty()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);

        _findModelMock
            .Setup(x => x.FindModelAsync("test", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FindModelResponse { Success = true, EntityType = EntityTypes.DimCity });
        _generateQueryMock
            .Setup(x => x.GenerateQueryDb(It.IsAny<FindModelResponse>(), "test", It.IsAny<CancellationToken>()))
            .ReturnsAsync(string.Empty);

        var result = await sut.ProcessPromptAsync("test");

        Assert.False(result.Success);
        Assert.Equal(EntityTypes.DimCity, result.EntityType);
        Assert.Null(result.GeneratedQuery);
        _auditingMock.Verify(x => x.CheckTheQuery(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ProcessPromptAsync_ReturnsFailure_WhenQueryAuditingRejectsQuery()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);
        const string unsafeQuery = "await _context.SaveChangesAsync()";

        _findModelMock
            .Setup(x => x.FindModelAsync("sil", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FindModelResponse { Success = true, EntityType = EntityTypes.DimCity });
        _generateQueryMock
            .Setup(x => x.GenerateQueryDb(It.IsAny<FindModelResponse>(), "sil", It.IsAny<CancellationToken>()))
            .ReturnsAsync(unsafeQuery);
        _auditingMock
            .Setup(x => x.CheckTheQuery(unsafeQuery))
            .Returns((false, "Query is not safe"));

        var result = await sut.ProcessPromptAsync("sil");

        Assert.False(result.Success);
        Assert.Equal("Query is not safe", result.Message);
        Assert.Equal(EntityTypes.DimCity, result.EntityType);
        Assert.Null(result.GeneratedQuery);
    }

    [Fact]
    public async Task ProcessPromptAsync_ReturnsSuccessAndEmitsStatusStepsInOrder_WhenPipelineSucceeds()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);
        const string safeQuery = "await _context.DimCity.ToListAsync()";
        var steps = new List<string>();

        _findModelMock
            .Setup(x => x.FindModelAsync("iller", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FindModelResponse { Success = true, EntityType = EntityTypes.DimCity });
        _generateQueryMock
            .Setup(x => x.GenerateQueryDb(It.IsAny<FindModelResponse>(), "iller", It.IsAny<CancellationToken>()))
            .ReturnsAsync(safeQuery);
        _auditingMock
            .Setup(x => x.CheckTheQuery(safeQuery))
            .Returns((true, "Query is safe"));

        var result = await sut.ProcessPromptAsync(
            "iller",
            onStatus: (step, _) =>
            {
                steps.Add(step);
                return Task.CompletedTask;
            });

        Assert.True(result.Success);
        Assert.Equal(EntityTypes.DimCity, result.EntityType);
        Assert.Equal(safeQuery, result.GeneratedQuery);
        Assert.Equal(["finding_model", "model_found", "generating_query"], steps);
    }

    [Fact]
    public async Task RunTheQueryAsync_ReturnsEmptyList_WhenQueryIsWhitespace()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);

        var result = await sut.RunTheQueryAsync<object>("   ");

        Assert.Empty(result);
    }

    [Fact]
    public async Task RunTheQueryAsync_ExecutesListQueryWithoutTrackingEntities()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);

        var result = await sut.RunTheQueryAsync<DimCity>(
            "await _context.DimCity.OrderBy(c => c.CityKey).ToListAsync();");

        Assert.Equal(3, result.Count);
        Assert.Equal("ankara", result[0].CityName);
        Assert.Equal("izmir", result[2].CityName);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task RunTheQueryAsync_WrapsSingleScalarResultInList()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);

        var result = await sut.RunTheQueryAsync<int>(
            "await _context.DimCity.CountAsync()");

        Assert.Single(result);
        Assert.Equal(3, result[0]);
    }

    [Fact]
    public async Task RunTheQueryAsync_ReturnsEmptyList_WhenFirstOrDefaultReturnsNull()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);

        var result = await sut.RunTheQueryAsync<DimCity>(
            "await _context.DimCity.FirstOrDefaultAsync(c => c.CityKey == 999)");

        Assert.Empty(result);
    }

    [Fact]
    public async Task RunTheQueryAsync_ConvertsArrayEnumerableToListOfObject()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);

        var result = await sut.RunTheQueryAsync<object>(
            "await _context.DimCity.Select(c => c.CityName).ToArrayAsync()");

        Assert.Equal(3, result.Count);
        Assert.Contains("ankara", result);
    }

    [Fact]
    public async Task RunTheQueryAsync_ThrowsCompilationErrorException_WhenQueryHasInvalidSyntax()
    {
        await using var context = CreateInMemoryContext();
        var sut = CreateSut(context);

        const string invalidQuery = "await _context.DimCity.Where(x =>";

        await Assert.ThrowsAsync<CompilationErrorException>(
            () => sut.RunTheQueryAsync<DimCity>(invalidQuery));
    }

    [Fact]
    public async Task TrCubeContext_ThrowsNotSupportedException_OnSaveChangesCalls()
    {
        await using var context = CreateInMemoryContext();

        Assert.Throws<NotSupportedException>(() => context.SaveChanges());
        Assert.Throws<NotSupportedException>(() => context.SaveChanges(true));
        await Assert.ThrowsAsync<NotSupportedException>(() => context.SaveChangesAsync());
        await Assert.ThrowsAsync<NotSupportedException>(() => context.SaveChangesAsync(true));
    }
}
