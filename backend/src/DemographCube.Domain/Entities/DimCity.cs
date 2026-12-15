using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// İl Boyut Tablosu (Normalize edilmiş kütük ve ikamet il adları)
/// </summary>
public partial class DimCity
{
    public short CityKey { get; set; }

    public string CityName { get; set; } = null!;
}
