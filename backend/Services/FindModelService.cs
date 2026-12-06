using DemographCube.Api.Services.Interfaces;

namespace DemographCube.Api.Services;

public class FindModelService : IFindModelService
{
    string tables = """
    CubeBirthDeathMonthly : Yıllara, Aylara ve Mevsimlere Göre Doğum/Vefat Sayıları (cinsiyet kırılımlı)
    VwPeakBirthDeathSeason : Doğum ve Vefatların Pik Yaptığı Aylar ve Mevsimler (tüm yıllar toplamı)
    CubeBirthdayDayOfYear : Yılın Her Günü İçin Doğum Günü Sayısı (doğan, hayatta olan ve vefat eden)
    CubeLifeExpectancy : Ortalama Yaşam Süresi (vefat yılı, memleket ili ve cinsiyet kırılımlı)
    VwLifeExpectancySummary : Cinsiyete Göre Genel Ortalama Yaşam Süresi Özeti
    CubeMigrationMatrix : İller Arası Göç Matrisi (kütük ilinden ikamet iline kişi ve hayatta olan sayıları)
    CubeCityMigrationSummary : En Çok Göç Alan/Veren İller ve İkamet Edenlerin Kendi Kütüğü / Başka İl Kütüğü Sayıları ile Yüzdeleri
    CubeParentAgeByYear : Yıl Bazlı Ortalama Anne ve Baba Olma Yaşı
    CubeNameTrendsByYear : Yıl Bazlı İsim Trendleri (doğum yılı, ad ve cinsiyete göre kişi sayıları)
    VwTopNamesByYear : Yıllara Göre En Çok Kullanılan İsimler ve Sıralamaları (genel ve cinsiyet bazlı rank)
    CubeCityAgeSummary : İllere ve Cinsiyete Göre İkamet Edenlerin Yaş Ortalaması ve Yaş Piramidi (0-14, 15-24, 25-44, 45-64, 65+)
    VwCityAgeOverall : İllere Göre Genel İkamet Yaş Ortalaması ve Yaş Piramidi (cinsiyet toplamlı)
    CubeFertilityByYearCity : Yıllara ve İllere Göre Ortalama Çocuk Sayısı Değişimi (anne doğum yılı ve ilk doğum yılı kohortları)
    FactPopulation : Ana Nüfus Fact Tablosu (108.35M temizlenmiş kayıt; ad-hoc yaş, göç, yaşam süresi ve demografi sorguları)
    DimDate : Tarih Boyut Tablosu (1880-2026 arası yıl, çeyrek, ay, mevsim ve on yıl bilgileri)
    DimCity : İl Boyut Tablosu (normalize edilmiş kütük ve ikamet il adları)
    """;
    //ALPEREN
    //yardımcı olur diye yukarıdakileri yazdım
    //burada yazacağın methodun dönüş tipi gibi bilgileri interface dosyasında tanımlandı
    /*
     * sana "Ankara'da ikamet edenlerin sayıca kaçı ve yüzde kaçı Ankara kütüğüne, kaçı ve yüzde kaçı diğer illerin kütüğüne kayıtlı?"
     * gibi bir prompt gelecek(string olarak gelecek), bu prompta uygun olan Entities'in tipini EntitiesTypyes enum'ından bulup FindModelResponse tipinde döndürmen gerekiyor.
     * 
     * Yani buradaki amacımız kullanıcnın yazdığı cümlenin hangi tabloyla veya tablolarla ilgili olduğunu bulmak ve onu döndürmek. Çünkü daha sonra bu tabloyu kullanarak sorgular yazacağız.
     * örnek olarak yukarıdaki prompta uygun olan tablo "CubeCityMigrationSummary" tablosudur. Bu yüzden FindModelResponse tipinde döndürmen gereken değer CityMigrationSummary'dır.
     */


}
