using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// İllere Göre Göç Özeti (En çok göç alan/veren iller ve ikamet edenlerin kendi kütüğü / başka il kütüğü sayıları ile yüzdeleri)
/// </summary>
public partial class CubeCityMigrationSummary
{
    public string? Scope { get; set; }

    public string? CityName { get; set; }

    public long TotalHomelandCount { get; set; }

    public long TotalResidentCount { get; set; }

    public long OwnHomelandCount { get; set; }

    public long InMigrationCount { get; set; }

    public long OutMigrationCount { get; set; }

    public long? NetMigration { get; set; }

    public decimal? OwnHomelandPct { get; set; }

    public decimal? OtherHomelandPct { get; set; }
}
