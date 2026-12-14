using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Areas.Identity.Pages.Account.Manage;

/// <summary>Hesap özeti: e-posta, rol ve kullanıcıya ait kayıt sayıları.</summary>
[Authorize]
public class IndexModel(UserManager<IdentityUser> kullaniciYoneticisi, ApplicationDbContext context) : PageModel
{
    public string Eposta { get; private set; } = string.Empty;
    public string RolAdi { get; private set; } = string.Empty;
    public string? HekimAdi { get; private set; }
    public int HayvanSayisi { get; private set; }
    public int YaklasanRandevuSayisi { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var kullanici = await kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici is null) return NotFound();

        Eposta = kullanici.Email ?? kullanici.UserName ?? "";
        RolAdi = User.IsInRole(Roller.Admin) ? "Admin" : User.IsInRole(Roller.Veteriner) ? "Veteriner" : "Üye";
        HekimAdi = await context.Veterinerler
            .Where(v => v.KullaniciId == kullanici.Id)
            .Select(v => v.Ad + " " + v.Soyad)
            .FirstOrDefaultAsync();
        HayvanSayisi = await context.EvcilHayvanlar.CountAsync(e => e.SahipId == kullanici.Id);
        YaklasanRandevuSayisi = await context.Randevular.CountAsync(r =>
            r.EvcilHayvan!.SahipId == kullanici.Id && r.BaslangicZamani >= DateTime.Now &&
            (r.Durum == Models.Entities.RandevuDurumu.Bekliyor || r.Durum == Models.Entities.RandevuDurumu.Onaylandi));
        return Page();
    }
}
