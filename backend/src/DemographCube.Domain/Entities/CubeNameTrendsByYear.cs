using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Yıl Bazlı İsim Trendleri (Doğum yılı, ad ve cinsiyete göre kişi sayıları)
/// </summary>
public partial class CubeNameTrendsByYear
{
    public short BirthYear { get; set; }

    public string FirstName { get; set; } = null!;

    public string Gender { get; set; } = null!;

    public long PersonCount { get; set; }
}
