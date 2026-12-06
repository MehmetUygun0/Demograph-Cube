using DemographCube.Api.Services.Interfaces;

namespace DemographCube.Api.Services;

public class QueryAuditingService : IQueryAuditingService
{
    //FURKAN

    /*
     burada sana bir sorgu gelecek string türünde. Mesela _context.DimCities
    .Where(x => x.CityId == id) gibi bir sorgu gelecek. 
    Bu sorgunun güvenli olup olmadığını kontrol etmen gerekiyor. 
    Eğer güvenli ise (true, "Query is safe") döndürmen gerekiyor. 
    Eğer güvenli değilse (false, "Query is not safe") döndürmen 

    Mesela içinde update,delete,drop gibi ifadeler varsa güvenli değildir. Çünkü biz sadece veritabanında okuma yapacağız. 
    İstediğin gibi algoritma yaz naparsan yap bul. döndürmen gereken değer (bool success, string message) türünde olacak içerde nasıl kontrol edeceğini sana bırakıyorum. 
     
     */
}
