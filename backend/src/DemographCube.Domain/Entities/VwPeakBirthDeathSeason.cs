using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Pik Yapan Aylar ve Mevsimler (Tüm yıllar toplamında doğum ve vefat sayıları - View)
/// </summary>
public partial class VwPeakBirthDeathSeason
{
    public string Season { get; set; } = null!;

    public string? MonthName { get; set; }

    public byte? EventMonth { get; set; }

    public long? TotalBirths { get; set; }

    public long? TotalDeaths { get; set; }
}
