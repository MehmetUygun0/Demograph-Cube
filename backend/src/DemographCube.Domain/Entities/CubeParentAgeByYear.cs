using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Yıl Bazlı Ortalama Anne ve Baba Olma Yaşı
/// </summary>
public partial class CubeParentAgeByYear
{
    public int? BirthYear { get; set; }

    public long MotherSampleCount { get; set; }

    public long SumMotherAgeDays { get; set; }

    public decimal? AvgMotherAgeAtBirth { get; set; }

    public long FatherSampleCount { get; set; }

    public long SumFatherAgeDays { get; set; }

    public decimal? AvgFatherAgeAtBirth { get; set; }
}
