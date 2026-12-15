using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Yıllara ve İllere Göre Ortalama Çocuk Sayısı Değişimi (Annenin doğum yılı ve ilk doğum yılı kohortlarına göre)
/// </summary>
public partial class CubeFertilityByYearCity
{
    public string YearType { get; set; } = null!;

    public short CohortYear { get; set; }

    public string CityName { get; set; } = null!;

    public long MotherCount { get; set; }

    public long TotalChildren { get; set; }

    public decimal AvgChildrenPerMother { get; set; }
}
