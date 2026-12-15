using DemographCube.Infrastructure.Persistence;

namespace DemographCube.Api.Tests.Services;

public class QueryAuditingServiceTests
{
    private readonly QueryAuditingService _sut = new();

    [Theory]
    [InlineData("await _context.CubeCityAgeSummary.ToListAsync()")]
    [InlineData("await _context.CubeCityAgeSummary.ToListAsync();")]
    [InlineData("await _context.VwTopNamesByYear.Where(x => x.BirthYear == 2020 && x.RankByGender <= 10).ToListAsync()")]
    [InlineData("await _context.FactPopulation.Where(x => x.IsAlive).GroupBy(x => x.Gender).Select(g => new { Gender = g.Key, Count = g.Count() }).ToListAsync()")]
    [InlineData("await _context.DimCity.OrderBy(c => c.CityName).FirstOrDefaultAsync()")]
    [InlineData("await _context.CubeBirthDeathMonthly.SumAsync(x => x.BirthCount ?? 0)")]
    [InlineData("await _context.CubeCityAgeSummary.Where(x => new[] { \"ankara\", \"izmir\" }.Contains(x.AddressCity)).Select(x => new { x.AddressCity, Avg = Math.Round((double)x.AvgAgeYears, 2) }).Take(10).ToListAsync()")]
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
    // Reflection & type inspection bypasses
    [InlineData("await _context.DimCity.Where(x => \"\".GetType().Assembly != null).ToListAsync()")]
    [InlineData("await _context.DimCity.Select(x => typeof(string)).ToListAsync()")]
    [InlineData("await _context.DimCity.Select(x => (dynamic)x).ToListAsync()")]
    // Unicode escape & global:: alias bypasses
    [InlineData("await _context.DimCity.Select(x => new \\u0053ystem.Net.Http.HttpClient()).ToListAsync()")]
    [InlineData("await _context.DimCity.Select(x => global::System.DateTime.Now).ToListAsync()")]
    [InlineData("await _context.DimCity.\\u0045xecuteDeleteAsync()")]
    // Roslyn script directives (#r, #load, #pragma)
    [InlineData("#r \"System.Diagnostics.Process\"\nawait _context.DimCity.ToListAsync()")]
    [InlineData("#load \"evil.csx\"\nawait _context.DimCity.ToListAsync()")]
    [InlineData("#pragma warning disable\nawait _context.DimCity.ToListAsync()")]
    // Sibling lambda parameter shadowing attack (Environment in first lambda, leaked to second)
    [InlineData("await _context.DimCity.Where(Environment => true).Select(x => Environment.MachineName).ToListAsync()")]
    [InlineData("await _context.DimCity.Where(x => x.CityName == Environment.MachineName).ToListAsync()")]
    // Blocks, multi-statement, using, assignments, async/typed lambdas, object creation
    [InlineData("await _context.DimCity.Where(x => { return true; }).ToListAsync()")]
    [InlineData("await _context.DimCity.ToListAsync(); Environment.Exit(0);")]
    [InlineData("using System.Diagnostics; await _context.DimCity.ToListAsync()")]
    [InlineData("await _context.DimCity.Where(x => (x.CityName = \"hacked\") != null).ToListAsync()")]
    [InlineData("await _context.DimCity.Select(async x => x.CityName).ToListAsync()")]
    [InlineData("await _context.DimCity.Select((DimCity x) => x.CityName).ToListAsync()")]
    [InlineData("await _context.DimCity.Select(x => new object()).ToListAsync()")]
    [InlineData("await _context.DimCity.Select(x => $\"{x.CityName}\").ToListAsync()")]
    // Parenthesized context & unauthorized DbSet / global token access
    [InlineData("await (_context).Database.CanConnectAsync()")]
    [InlineData("await _context.NonExistentTable.ToListAsync()")]
    [InlineData("await _context.DimCity.Where(x => _ct.IsCancellationRequested).ToListAsync()")]
    [InlineData("await _context.DimCity.Select(x => x.CityName).ToListAsync().ContinueWith(t => t.Result)")]
    public void CheckTheQuery_RejectsAstBypassAndCodeInjectionAttempts(string query)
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
