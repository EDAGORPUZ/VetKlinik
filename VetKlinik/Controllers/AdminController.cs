using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Admin paneli: kliniğin özet sayıları, hizmet bazında randevu/ciro raporu, günün randevuları
/// ve kullanıcı yönetimi. Hizmet, hekim, çalışma saati ve randevu yönetimi kendi sayfalarındadır;
/// panel bunlara bağlantı verir.
/// </summary>
[Authorize(Roles = Roller.Admin)]
public class AdminController(
    ApplicationDbContext context,
    UserManager<IdentityUser> kullaniciYoneticisi,
    IWebHostEnvironment ortam) : Controller
{
    private static readonly RandevuDurumu[] GecerliDurumlar =
        [RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi];

    // GET: Admin?baslangic=2026-12-01&bitis=2026-12-31
    public async Task<IActionResult> Index(DateOnly? baslangic, DateOnly? bitis)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var ilk = baslangic ?? new DateOnly(bugun.Year, bugun.Month, 1);
        var son = bitis ?? ilk.AddMonths(1).AddDays(-1);
        if (son < ilk)
        {
            TempData["Hata"] = "Bitiş tarihi başlangıç tarihinden önce olamaz; tarihler yer değiştirildi.";
            (ilk, son) = (son, ilk);
        }

        var aralikBas = ilk.ToDateTime(TimeOnly.MinValue);
        var aralikSon = son.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var bugunBas = DateTime.Today;
        var yarinBas = bugunBas.AddDays(1);

        var uyeler = await kullaniciYoneticisi.GetUsersInRoleAsync(Roller.Uye);

        var model = new AdminPaneliModel
        {
            UyeSayisi = uyeler.Count,
            VeterinerSayisi = await context.Veterinerler.CountAsync(),
            HayvanSayisi = await context.EvcilHayvanlar.CountAsync(),
            BugunkuRandevuSayisi = await context.Randevular.CountAsync(r =>
                r.BaslangicZamani >= bugunBas && r.BaslangicZamani < yarinBas && GecerliDurumlar.Contains(r.Durum)),
            OnayBekleyenSayisi = await context.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor),
            GecikmisAsiSayisi = await GecikmisAsiSayisi(bugun),
            RaporBaslangic = ilk,
            RaporBitis = son
        };

        // Hizmet bazında randevu sayısı ve ciro (LINQ ile gruplama). Ciroya yalnızca tamamlanan randevular girer;
        // ücret randevu anında kopyalandığı için hizmetin fiyatı sonradan değişse de rapor doğru kalır.
        var aralik = context.Randevular
            .Where(r => r.BaslangicZamani >= aralikBas && r.BaslangicZamani < aralikSon && GecerliDurumlar.Contains(r.Durum));

        var gruplar = await aralik
            .GroupBy(r => r.HizmetId)
            .Select(g => new
            {
                HizmetId = g.Key,
                Randevu = g.Count(),
                Tamamlanan = g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                Ciro = g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => (double)r.Ucret)
            })
            .ToListAsync();

        var hizmetAdlari = await context.Hizmetler.ToDictionaryAsync(h => h.Id, h => h.Ad);
        model.HizmetRaporu = hizmetAdlari
            .Select(h =>
            {
                var g = gruplar.FirstOrDefault(x => x.HizmetId == h.Key);
                return new HizmetRaporSatiri(h.Value, g?.Randevu ?? 0, g?.Tamamlanan ?? 0, (decimal)(g?.Ciro ?? 0));
            })
            .OrderByDescending(s => s.Ciro).ThenByDescending(s => s.Randevu).ThenBy(s => s.HizmetAdi)
            .ToList();

        model.BugunkuRandevular = await context.Randevular
            .AsNoTracking()
            .Include(r => r.EvcilHayvan)
            .Include(r => r.Veteriner)
            .Include(r => r.Hizmet)
            .Where(r => r.BaslangicZamani >= bugunBas && r.BaslangicZamani < yarinBas && GecerliDurumlar.Contains(r.Durum))
            .OrderBy(r => r.BaslangicZamani)
            .ToListAsync();

        return View(model);
    }

    /// <summary>
    /// Sonraki doz tarihi geçmiş ve o aşının daha yeni bir dozu yapılmamış kayıtların sayısı
    /// (Aşı Takvimi sayfasındaki "Gecikmiş" sekmesiyle aynı kural).
    /// </summary>
    private Task<int> GecikmisAsiSayisi(DateOnly bugun) =>
        context.AsiKayitlari.CountAsync(a =>
            a.SonrakiDozTarihi < bugun &&
            !context.AsiKayitlari.Any(b =>
                b.EvcilHayvanId == a.EvcilHayvanId && b.AsiAdi == a.AsiAdi &&
                (b.YapildigiTarih > a.YapildigiTarih || (b.YapildigiTarih == a.YapildigiTarih && b.Id > a.Id))));

    // GET: Admin/Kullanicilar?arama=ornek
    public async Task<IActionResult> Kullanicilar(string? arama)
    {
        var sorgu = kullaniciYoneticisi.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(arama))
        {
            var aranan = arama.Trim().ToUpperInvariant();
            sorgu = sorgu.Where(u => u.NormalizedEmail!.Contains(aranan));
        }
        var kullanicilar = await sorgu.OrderBy(u => u.Email).ToListAsync();

        // Rol, hayvan sayısı ve bağlı hekim bilgisi tek seferde okunur (her kullanıcı için ayrı sorgu atılmaz).
        var roller = await (from ur in context.UserRoles
                            join r in context.Roles on ur.RoleId equals r.Id
                            select new { ur.UserId, r.Name }).ToListAsync();
        var hayvanSayilari = await context.EvcilHayvanlar
            .GroupBy(e => e.SahipId)
            .Select(g => new { SahipId = g.Key, Sayi = g.Count() })
            .ToDictionaryAsync(x => x.SahipId, x => x.Sayi);
        var hekimler = await context.Veterinerler
            .Where(v => v.KullaniciId != null)
            .Select(v => new { v.KullaniciId, v.Ad, v.Soyad })
            .ToDictionaryAsync(v => v.KullaniciId!, v => $"{v.Ad} {v.Soyad}");

        var satirlar = kullanicilar.Select(u => new KullaniciSatiri(
                u.Id,
                u.Email ?? u.UserName ?? "-",
                roller.Where(r => r.UserId == u.Id).Select(r => r.Name!).OrderBy(r => r).ToList(),
                hayvanSayilari.GetValueOrDefault(u.Id),
                hekimler.GetValueOrDefault(u.Id)))
            .ToList();

        ViewBag.Arama = arama;
        return View(satirlar);
    }

    // GET: Admin/KullaniciSil/abc
    public async Task<IActionResult> KullaniciSil(string? id)
    {
        var (kullanici, hata) = await SilinebilirKullanici(id);
        if (kullanici is null && hata is null) return NotFound();
        if (hata is not null)
        {
            TempData["Hata"] = hata;
            return RedirectToAction(nameof(Kullanicilar));
        }

        ViewBag.HayvanSayisi = await context.EvcilHayvanlar.CountAsync(e => e.SahipId == kullanici!.Id);
        ViewBag.RandevuSayisi = await context.Randevular.CountAsync(r => r.EvcilHayvan!.SahipId == kullanici!.Id);
        return View(kullanici);
    }

    // POST: Admin/KullaniciSil/abc
    [HttpPost, ActionName("KullaniciSil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> KullaniciSilOnay(string id)
    {
        var (kullanici, hata) = await SilinebilirKullanici(id);
        if (kullanici is null && hata is null) return NotFound();
        if (hata is not null)
        {
            TempData["Hata"] = hata;
            return RedirectToAction(nameof(Kullanicilar));
        }

        // Hayvan fotoğraflarının dosya yolları, kayıtlar silinmeden önce alınır.
        var fotograflar = await context.EvcilHayvanlar
            .Where(e => e.SahipId == kullanici!.Id && e.FotografYolu != null)
            .Select(e => e.FotografYolu!)
            .ToListAsync();

        // Hayvanlar, aşı kayıtları ve randevular veritabanında Cascade ile birlikte silinir.
        var sonuc = await kullaniciYoneticisi.DeleteAsync(kullanici!);
        if (!sonuc.Succeeded)
        {
            TempData["Hata"] = "Kullanıcı silinemedi: " + string.Join(" ", sonuc.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Kullanicilar));
        }

        foreach (var yol in fotograflar)
        {
            var tamYol = Path.Combine(ortam.WebRootPath, "uploads", "hayvanlar", Path.GetFileName(yol));
            if (System.IO.File.Exists(tamYol)) System.IO.File.Delete(tamYol);
        }

        TempData["Mesaj"] = $"{kullanici!.Email} ve kayıtları silindi.";
        return RedirectToAction(nameof(Kullanicilar));
    }

    /// <summary>
    /// Yalnızca üye hesapları buradan silinir. Admin hesapları ve hekim hesapları
    /// (Veterinerler sayfasından yönetilir) silinemez; kişi kendi hesabını da silemez.
    /// </summary>
    private async Task<(IdentityUser? Kullanici, string? Hata)> SilinebilirKullanici(string? id)
    {
        if (string.IsNullOrEmpty(id)) return (null, null);
        var kullanici = await kullaniciYoneticisi.FindByIdAsync(id);
        if (kullanici is null) return (null, null);

        if (kullanici.Id == kullaniciYoneticisi.GetUserId(User))
            return (kullanici, "Kendi hesabınızı silemezsiniz.");
        if (await kullaniciYoneticisi.IsInRoleAsync(kullanici, Roller.Admin))
            return (kullanici, "Admin hesapları silinemez.");
        if (await context.Veterinerler.AnyAsync(v => v.KullaniciId == kullanici.Id))
            return (kullanici, "Bu hesap bir hekime bağlı; hekim hesapları Veterinerler sayfasından yönetilir.");

        return (kullanici, null);
    }
}
