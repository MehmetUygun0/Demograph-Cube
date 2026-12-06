using System;
using System.Collections.Generic;

namespace DemographCube.Api.Models;

/// <summary>
/// Cinsiyete Göre Genel Ortalama Yaşam Süresi Özeti (View)
/// </summary>
public partial class VwLifeExpectancySummary
{
    public string Gender { get; set; } = null!;

    public long? TotalDeceased { get; set; }

    public decimal? AvgLifespanYears { get; set; }
}
