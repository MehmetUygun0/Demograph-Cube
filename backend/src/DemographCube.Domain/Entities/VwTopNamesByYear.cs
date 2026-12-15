using System;
using System.Collections.Generic;

namespace DemographCube.Domain.Entities;

/// <summary>
/// Yıllara Göre En Çok Kullanılan İsimler ve Sıralamaları (Genel ve cinsiyet bazlı Rank - View)
/// </summary>
public partial class VwTopNamesByYear
{
    public short BirthYear { get; set; }

    public string FirstName { get; set; } = null!;

    public string Gender { get; set; } = null!;

    public long PersonCount { get; set; }

    public long? RankOverall { get; set; }

    public long? RankByGender { get; set; }
}
