using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Tarih Boyut Tablosu (1880-2026 arası yıl, çeyrek, ay, mevsim ve on yıl bilgileri)
/// </summary>
public partial class DimDate
{
    public int DateKey { get; set; }

    public DateOnly? FullDate { get; set; }

    public short? Year { get; set; }

    public byte? Quarter { get; set; }

    public byte? Month { get; set; }

    public string MonthName { get; set; } = null!;

    public byte? DayOfMonth { get; set; }

    public string Season { get; set; } = null!;

    public short? Decade { get; set; }
}
