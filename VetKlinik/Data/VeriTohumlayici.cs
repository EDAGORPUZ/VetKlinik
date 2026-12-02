using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;

namespace VetKlinik.Data;

/// <summary>
/// Uygulama açılırken bekleyen migration'ları uygular, rolleri ve admin kullanıcısını oluşturur.
/// Zaten var olan kayıtlara dokunmaz; bu yüzden her açılışta güvenle çalıştırılabilir.
/// </summary>
public static class VeriTohumlayici
{
    public static async Task TohumlaAsync(IServiceProvider servisler)
    {
        using var scope = servisler.CreateScope();
        var sp = scope.ServiceProvider;

        var context = sp.GetRequiredService<ApplicationDbContext>();
        await context.Database.MigrateAsync();

        var rolYoneticisi = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var rol in Roller.Tumu)
        {
            if (!await rolYoneticisi.RoleExistsAsync(rol))
            {
                await rolYoneticisi.CreateAsync(new IdentityRole(rol));
            }
        }

        var ayarlar = sp.GetRequiredService<IConfiguration>().GetSection("Admin");
        var adminEposta = ayarlar["Eposta"];
        var adminSifre = ayarlar["Sifre"];
        if (string.IsNullOrWhiteSpace(adminEposta) || string.IsNullOrWhiteSpace(adminSifre))
        {
            return;
        }

        var kullaniciYoneticisi = sp.GetRequiredService<UserManager<IdentityUser>>();
        var admin = await kullaniciYoneticisi.FindByEmailAsync(adminEposta);
        if (admin is null)
        {
            admin = new IdentityUser
            {
                UserName = adminEposta,
                Email = adminEposta,
                EmailConfirmed = true
            };

            var sonuc = await kullaniciYoneticisi.CreateAsync(admin, adminSifre);
            if (!sonuc.Succeeded)
            {
                var hatalar = string.Join(", ", sonuc.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Admin kullanıcısı oluşturulamadı: {hatalar}");
            }
        }

        if (!await kullaniciYoneticisi.IsInRoleAsync(admin, Roller.Admin))
        {
            await kullaniciYoneticisi.AddToRoleAsync(admin, Roller.Admin);
        }
    }
}
