using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// İllere ve Yıllara Göre İsim Trendleri (İl tipi, il adı, doğum yılı, ad ve cinsiyete göre kişi sayıları)
/// </summary>
public partial class CubeNameTrendsByYearCity
{
    public string CityType { get; set; } = null!;

    public string CityName { get; set; } = null!;

    public short BirthYear { get; set; }

    public string FirstName { get; set; } = null!;

    public string Gender { get; set; } = null!;

    public long PersonCount { get; set; }
}
