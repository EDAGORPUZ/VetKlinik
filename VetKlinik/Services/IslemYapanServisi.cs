using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

/// <summary>
/// Oturum açmış kullanıcıdan servislerin beklediği <see cref="IslemYapan"/> bilgisini üretir.
/// MVC sayfaları, REST API ve MCP aynı şekilde kullanır.
/// </summary>
public class IslemYapanServisi(ApplicationDbContext context, UserManager<IdentityUser> kullaniciYoneticisi)
{
    public async Task<IslemYapan> OlusturAsync(ClaimsPrincipal kullanici)
    {
        var kullaniciId = kullaniciYoneticisi.GetUserId(kullanici)
                          ?? throw new InvalidOperationException("Oturum açmış kullanıcı bulunamadı.");

        // Hekim hesabıysa bağlı olduğu hekim kaydı da bulunur (onay/ret yetkisi buna göre verilir).
        int? veterinerId = null;
        if (kullanici.IsInRole(Roller.Veteriner))
        {
            veterinerId = await context.Veterinerler
                .Where(v => v.KullaniciId == kullaniciId)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();
        }

        return new IslemYapan(kullaniciId, kullanici.IsInRole(Roller.Admin), veterinerId, kullanici.IsInRole(Roller.Veteriner));
    }
}
