using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Veteriner hekimlerin yönetimi: uzmanlık alanları, verebildiği hizmetler, giriş hesabı ve müsaitlik saatleri.
/// Listeleme ve detay herkese açıktır; değişiklikleri yalnızca Admin yapabilir.
/// </summary>
public class VeterinerlerController(
    ApplicationDbContext context,
    UserManager<IdentityUser> kullaniciYoneticisi) : Controller
{
    // GET: Veterinerler
    public async Task<IActionResult> Index()
    {
        var veterinerler = await context.Veterinerler
            .AsNoTracking()
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .OrderBy(v => v.Ad).ThenBy(v => v.Soyad)
            .ToListAsync();

        return View(veterinerler);
    }

    // GET: Veterinerler/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id is null) return NotFound();

        var veteriner = await context.Veterinerler
            .AsNoTracking()
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.MusaitlikSaatleri)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (veteriner is null) return NotFound();

        return View(veteriner);
    }

    // GET: Veterinerler/Create
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Create()
    {
        var model = new VeterinerFormModel();
        await SecenekleriDoldur(model);
        return View(model);
    }

    // POST: Veterinerler/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Create(VeterinerFormModel model)
    {
        if (!ModelState.IsValid)
        {
            await SecenekleriDoldur(model);
            return View(model);
        }

        var veteriner = new Veteriner
        {
            Ad = model.Ad.Trim(),
            Soyad = model.Soyad.Trim(),
            Telefon = model.Telefon
        };
        await IliskileriAyarla(veteriner, model);

        if (!string.IsNullOrWhiteSpace(model.Eposta))
        {
            var hesapId = await HesapOlustur(model.Eposta, model.Sifre!);
            if (hesapId is null)
            {
                await SecenekleriDoldur(model);
                return View(model);
            }
            veteriner.KullaniciId = hesapId;
        }

        context.Veterinerler.Add(veteriner);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{veteriner.AdSoyad} eklendi. Şimdi müsaitlik saatlerini tanımlayabilirsiniz.";
        return RedirectToAction(nameof(Details), new { id = veteriner.Id });
    }

    // GET: Veterinerler/Edit/5
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null) return NotFound();

        var veteriner = await context.Veterinerler
            .AsNoTracking()
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (veteriner is null) return NotFound();

        var model = new VeterinerFormModel
        {
            Id = veteriner.Id,
            Ad = veteriner.Ad,
            Soyad = veteriner.Soyad,
            Telefon = veteriner.Telefon,
            SeciliUzmanlikIdleri = veteriner.Uzmanliklar.Select(u => u.Id).ToList(),
            SeciliHizmetIdleri = veteriner.Hizmetler.Select(h => h.Id).ToList(),
            MevcutHesapEposta = veteriner.Kullanici?.Email
        };
        await SecenekleriDoldur(model);
        return View(model);
    }

    // POST: Veterinerler/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Edit(int id, VeterinerFormModel model)
    {
        if (id != model.Id) return NotFound();

        var veteriner = await context.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (veteriner is null) return NotFound();

        model.MevcutHesapEposta = veteriner.Kullanici?.Email;
        if (!ModelState.IsValid)
        {
            await SecenekleriDoldur(model);
            return View(model);
        }

        veteriner.Ad = model.Ad.Trim();
        veteriner.Soyad = model.Soyad.Trim();
        veteriner.Telefon = model.Telefon;
        await IliskileriAyarla(veteriner, model);

        // Hesabı olmayan hekime düzenleme sırasında da hesap açılabilir.
        if (veteriner.KullaniciId is null && !string.IsNullOrWhiteSpace(model.Eposta))
        {
            var hesapId = await HesapOlustur(model.Eposta, model.Sifre!);
            if (hesapId is null)
            {
                await SecenekleriDoldur(model);
                return View(model);
            }
            veteriner.KullaniciId = hesapId;
        }

        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{veteriner.AdSoyad} güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // GET: Veterinerler/Delete/5
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null) return NotFound();

        var veteriner = await context.Veterinerler
            .AsNoTracking()
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);

        if (veteriner is null) return NotFound();

        ViewBag.RandevuSayisi = await context.Randevular.CountAsync(r => r.VeterinerId == id);
        return View(veteriner);
    }

    // POST: Veterinerler/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var veteriner = await context.Veterinerler.FindAsync(id);
        if (veteriner is null) return NotFound();

        // Randevusu olan hekim silinemez (veritabanında Restrict ilişkisi var).
        if (await context.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            TempData["Hata"] = $"{veteriner.AdSoyad} adına randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        var kullaniciId = veteriner.KullaniciId;
        context.Veterinerler.Remove(veteriner);
        await context.SaveChangesAsync();

        // Hekime ait giriş hesabı da silinir; aksi halde Veteriner rolünde sahipsiz bir hesap kalır.
        if (kullaniciId is not null && await kullaniciYoneticisi.FindByIdAsync(kullaniciId) is { } hesap)
        {
            await kullaniciYoneticisi.DeleteAsync(hesap);
        }

        TempData["Mesaj"] = $"{veteriner.AdSoyad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // POST: Veterinerler/MusaitlikEkle
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> MusaitlikEkle([Bind("VeterinerId,Gun,BaslangicSaati,BitisSaati")] MusaitlikSaati saat)
    {
        if (!await context.Veterinerler.AnyAsync(v => v.Id == saat.VeterinerId)) return NotFound();

        if (!ModelState.IsValid)
        {
            TempData["Hata"] = string.Join(" ", ModelState.Values
                .SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Details), new { id = saat.VeterinerId });
        }

        // Müsaitlik, kliniğin o günkü çalışma saatlerinin içinde olmalı.
        var calismaSaati = await context.CalismaSaatleri.AsNoTracking().FirstOrDefaultAsync(c => c.Gun == saat.Gun);
        if (calismaSaati is null || !calismaSaati.Kapsar(saat.BaslangicSaati, saat.BitisSaati))
        {
            TempData["Hata"] = calismaSaati is { Acik: true }
                ? $"Klinik {GunAdi(saat.Gun)} günleri {calismaSaati.AcilisSaati:HH\\:mm}-{calismaSaati.KapanisSaati:HH\\:mm} arasında açık; müsaitlik bu aralığın dışına taşamaz."
                : $"Klinik {GunAdi(saat.Gun)} günleri kapalı; bu güne müsaitlik eklenemez.";
            return RedirectToAction(nameof(Details), new { id = saat.VeterinerId });
        }

        // Aynı gün içinde çakışan iki aralık olmasın: [b1, s1) ile [b2, s2) çakışır <=> b1 < s2 && b2 < s1
        var cakisiyor = await context.MusaitlikSaatleri.AnyAsync(m =>
            m.VeterinerId == saat.VeterinerId &&
            m.Gun == saat.Gun &&
            m.BaslangicSaati < saat.BitisSaati &&
            saat.BaslangicSaati < m.BitisSaati);

        if (cakisiyor)
        {
            TempData["Hata"] = $"{GunAdi(saat.Gun)} günü için bu saatlerle çakışan bir müsaitlik aralığı zaten var.";
            return RedirectToAction(nameof(Details), new { id = saat.VeterinerId });
        }

        context.MusaitlikSaatleri.Add(saat);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{GunAdi(saat.Gun)} {saat.BaslangicSaati:HH\\:mm}-{saat.BitisSaati:HH\\:mm} müsaitlik saati eklendi.";
        return RedirectToAction(nameof(Details), new { id = saat.VeterinerId });
    }

    // POST: Veterinerler/MusaitlikSil/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> MusaitlikSil(int id)
    {
        var saat = await context.MusaitlikSaatleri.FindAsync(id);
        if (saat is null) return NotFound();

        context.MusaitlikSaatleri.Remove(saat);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = "Müsaitlik saati silindi.";
        return RedirectToAction(nameof(Details), new { id = saat.VeterinerId });
    }

    public static string GunAdi(DayOfWeek gun) =>
        CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetDayName(gun);

    private async Task SecenekleriDoldur(VeterinerFormModel model)
    {
        model.UzmanlikSecenekleri = await context.Uzmanliklar
            .OrderBy(u => u.Ad)
            .Select(u => new SelectListItem(u.Ad, u.Id.ToString(), model.SeciliUzmanlikIdleri.Contains(u.Id)))
            .ToListAsync();

        model.HizmetSecenekleri = await context.Hizmetler
            .OrderBy(h => h.Ad)
            .Select(h => new SelectListItem(h.Ad, h.Id.ToString(), model.SeciliHizmetIdleri.Contains(h.Id)))
            .ToListAsync();
    }

    /// <summary>Formda işaretlenen uzmanlık ve hizmetleri hekimin çoka-çok ilişkilerine yazar.</summary>
    private async Task IliskileriAyarla(Veteriner veteriner, VeterinerFormModel model)
    {
        var uzmanliklar = await context.Uzmanliklar
            .Where(u => model.SeciliUzmanlikIdleri.Contains(u.Id)).ToListAsync();
        var hizmetler = await context.Hizmetler
            .Where(h => model.SeciliHizmetIdleri.Contains(h.Id)).ToListAsync();

        veteriner.Uzmanliklar.Clear();
        foreach (var u in uzmanliklar) veteriner.Uzmanliklar.Add(u);

        veteriner.Hizmetler.Clear();
        foreach (var h in hizmetler) veteriner.Hizmetler.Add(h);
    }

    /// <summary>Veteriner rolünde giriş hesabı açar. Hata olursa ModelState'e yazar ve null döner.</summary>
    private async Task<string?> HesapOlustur(string eposta, string sifre)
    {
        var hesap = new IdentityUser { UserName = eposta, Email = eposta, EmailConfirmed = true };
        var sonuc = await kullaniciYoneticisi.CreateAsync(hesap, sifre);

        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
            {
                var mesaj = hata.Code is "DuplicateUserName" or "DuplicateEmail"
                    ? "Bu e-posta adresiyle kayıtlı bir hesap zaten var."
                    : hata.Description;
                ModelState.AddModelError(nameof(VeterinerFormModel.Eposta), mesaj);
            }
            return null;
        }

        await kullaniciYoneticisi.AddToRoleAsync(hesap, Roller.Veteriner);
        return hesap.Id;
    }
}
