using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Yıllara, Aylara ve Mevsimlere Göre Doğum/Vefat Sayıları (cinsiyet kırılımlı)
/// </summary>
public partial class CubeBirthDeathMonthly
{
    public short? EventYear { get; set; }

    public byte? EventMonth { get; set; }

    public string? MonthName { get; set; }

    public string Season { get; set; } = null!;

    public string Gender { get; set; } = null!;

    public long? BirthCount { get; set; }

    public long? DeathCount { get; set; }
}
