using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Ortalama Yaşam Süresi (Vefat yılı, memleket ili ve cinsiyet kırılımında ortalama ömür)
/// </summary>
public partial class CubeLifeExpectancy
{
    public short? DeathYear { get; set; }

    public string HomelandCity { get; set; } = null!;

    public string Gender { get; set; } = null!;

    public long? DeceasedCount { get; set; }

    public long? SumLifespanDays { get; set; }

    public decimal? AvgLifespanYears { get; set; }
}
