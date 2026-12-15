using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// İller Arası Göç Matrisi (Hangi ilin kütüğüne kayıtlı kişilerin hangi şehirde ikamet ettiği)
/// </summary>
public partial class CubeMigrationMatrix
{
    public string HomelandCity { get; set; } = null!;

    public string AddressCity { get; set; } = null!;

    public bool? IsSameCity { get; set; }

    public long? TotalCount { get; set; }

    public int? AliveCount { get; set; }
}
