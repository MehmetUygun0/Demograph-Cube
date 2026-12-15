using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// İllere ve Cinsiyete Göre İkamet Edenlerin Yaş Ortalaması ve Yaş Piramidi (0-14, 15-24, 25-44, 45-64, 65+)
/// </summary>
public partial class CubeCityAgeSummary
{
    public string AddressCity { get; set; } = null!;

    public string Gender { get; set; } = null!;

    public long? AliveCount { get; set; }

    public decimal? SumAgeYears { get; set; }

    public decimal? AvgAgeYears { get; set; }

    public int? Age014 { get; set; }

    public int? Age1524 { get; set; }

    public int? Age2544 { get; set; }

    public int? Age4564 { get; set; }

    public int? Age65Plus { get; set; }
}
