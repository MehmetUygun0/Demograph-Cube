using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Yılın Her Günü İçin Doğum Günü Sayısı (1 Ocak - 31 Aralık arası doğan, hayatta olan ve vefat eden kişi sayıları)
/// </summary>
public partial class CubeBirthdayDayOfYear
{
    public byte BirthMonth { get; set; }

    public string? MonthName { get; set; }

    public byte BirthDay { get; set; }

    public long? TotalBornCount { get; set; }

    public int? AliveCount { get; set; }

    public int? DeceasedCount { get; set; }
}
