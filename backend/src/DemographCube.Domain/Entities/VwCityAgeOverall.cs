using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// İllere Göre Genel İkamet Yaş Ortalaması ve Yaş Piramidi Özeti (Cinsiyet toplamlı View)
/// </summary>
public partial class VwCityAgeOverall
{
    public string AddressCity { get; set; } = null!;

    public long? TotalAliveResidents { get; set; }

    public decimal? AvgAgeYears { get; set; }

    public int? Age014 { get; set; }

    public int? Age1524 { get; set; }

    public int? Age2544 { get; set; }

    public int? Age4564 { get; set; }

    public int? Age65Plus { get; set; }
}
