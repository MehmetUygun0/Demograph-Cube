using DemographCube.Api.Services;

namespace DemographCube.Api.Tests.Services;

public class QueryAuditingServiceTests
{
    private readonly QueryAuditingService _sut = new();

    [Theory]
    [InlineData("await _context.CubeCityAgeSummary.ToListAsync()")]
    [InlineData("await _context.VwTopNamesByYear.Where(x => x.BirthYear == 2020 && x.RankByGender <= 10).ToListAsync()")]
    [InlineData("await _context.FactPopulation.Where(x => x.IsAlive).GroupBy(x => x.Gender).Select(g => new { Gender = g.Key, Count = g.Count() }).ToListAsync()")]
    [InlineData("await _context.DimCity.OrderBy(c => c.CityName).FirstOrDefaultAsync()")]
    [InlineData("await _context.CubeBirthDeathMonthly.SumAsync(x => x.BirthCount ?? 0)")]
    public void CheckTheQuery_AllowsSafeReadOnlyLinqQueries(string query)
    {
        var (success, message) = _sut.CheckTheQuery(query);

        Assert.True(success);
        Assert.Equal("Query is safe", message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void CheckTheQuery_RejectsNullOrWhitespace(string? query)
    {
        var (success, message) = _sut.CheckTheQuery(query!);

        Assert.False(success);
        Assert.Equal("Query is not safe", message);
    }

    [Theory]
    [InlineData("await _context.SaveChangesAsync()")]
    [InlineData("_context.SaveChanges()")]
    [InlineData("_context.DimCity.Add(new DimCity())")]
    [InlineData("await _context.DimCity.AddAsync(new DimCity())")]
    [InlineData("_context.DimCity.AddRange(list)")]
    [InlineData("await _context.DimCity.AddRangeAsync(list)")]
    [InlineData("_context.DimCity.Update(item)")]
    [InlineData("_context.DimCity.UpdateRange(list)")]
    [InlineData("_context.DimCity.Remove(item)")]
    [InlineData("_context.DimCity.RemoveRange(list)")]
    [InlineData("await _context.DimCity.ExecuteDeleteAsync()")]
    [InlineData("await _context.DimCity.ExecuteUpdateAsync(s => s.SetProperty(c => c.CityName, \"x\"))")]
    [InlineData("await _context.DimCity.FromSqlRaw(\"SELECT * FROM DimCity\").ToListAsync()")]
    [InlineData("await _context.DimCity.FromSqlInterpolated($\"SELECT * FROM DimCity\").ToListAsync()")]
    [InlineData("await _context.Database.ExecuteSqlRawAsync(\"DELETE FROM DimCity\")")]
    [InlineData("_context.Database.EnsureDeleted()")]
    [InlineData("_context.ChangeTracker.Clear()")]
    [InlineData("DROP TABLE FactPopulation")]
    [InlineData("DELETE FROM DimCity")]
    [InlineData("INSERT INTO DimCity VALUES (1, 'a')")]
    [InlineData("TRUNCATE TABLE DimCity")]
    [InlineData("ALTER TABLE DimCity ADD Col int")]
    [InlineData("Process.Start(\"cmd.exe\")")]
    [InlineData("System.IO.File.ReadAllText(\"secret.txt\")")]
    [InlineData("File.Delete(\"x.txt\")")]
    [InlineData("Environment.GetEnvironmentVariable(\"AI__ApiKey\")")]
    [InlineData("Directory.GetFiles(\".\")")]
    [InlineData("Path.Combine(\"a\", \"b\")")]
    [InlineData("new HttpClient().GetStringAsync(\"https://example.com\")")]
    [InlineData("Assembly.Load(\"System.Runtime\")")]
    [InlineData("Activator.CreateInstance(typeof(string))")]
    [InlineData("await _context.savechangesasync()")]
    public void CheckTheQuery_RejectsMutatingOrDangerousQueries(string query)
    {
        var (success, message) = _sut.CheckTheQuery(query);

        Assert.False(success);
        Assert.Equal("Query is not safe", message);
    }

    [Theory]
    [InlineData("await _context.FactPopulation.Where(x => x.UpdatedAt != null && !x.DeletedFlag).ToListAsync()")]
    [InlineData("await _context.DimCity.Where(x => x.Address != null && x.ProcessedDate != null).ToListAsync()")]
    [InlineData("await _context.DimCity.Select(x => new { x.AdditionalInfo, x.Path, x.Directory }).ToListAsync()")]
    public void CheckTheQuery_AllowsSafePropertyNames_WithoutFalsePositives(string query)
    {
        var (success, message) = _sut.CheckTheQuery(query);

        Assert.True(success);
        Assert.Equal("Query is safe", message);
    }
}
