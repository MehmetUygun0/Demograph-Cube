using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Ana Nüfus Fact Tablosu ( Yaş, yaşam süresi ve göç sorguları için)
/// </summary>
public partial class FactPopulation
{
    public int BirthDateKey { get; set; }

    public int DeathDateKey { get; set; }

    public short BirthYear { get; set; }

    public byte BirthMonth { get; set; }

    public byte BirthDay { get; set; }

    public short? DeathYear { get; set; }

    public byte? DeathMonth { get; set; }

    public short HomelandCityKey { get; set; }

    public short AddressCityKey { get; set; }

    public string Gender { get; set; } = null!;

    public string MartialStatus { get; set; } = null!;

    public bool IsAlive { get; set; }

    public bool HasGsm { get; set; }

    public decimal? CurrentAgeYears { get; set; }

    public int? LifespanDays { get; set; }
}
