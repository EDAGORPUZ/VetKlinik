using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;

namespace VetKlinik.Controllers;

/// <summary>
/// Kliniğin haftalık çalışma saatleri. Herkes görüntüleyebilir, yalnızca Admin düzenler.
/// Her gün için tek kayıt olduğundan ekleme/silme yoktur; 7 gün tek formda güncellenir.
/// </summary>
public class CalismaSaatleriController(ApplicationDbContext context) : Controller
{
    /// <summary>Pazartesi ilk gün olacak şekilde sıralama anahtarı.</summary>
    private static int HaftaSirasi(DayOfWeek gun) => ((int)gun + 6) % 7;

    private async Task<List<CalismaSaati>> TumGunler() =>
        (await context.CalismaSaatleri.AsNoTracking().ToListAsync())
            .OrderBy(c => HaftaSirasi(c.Gun))
            .ToList();

    // GET: CalismaSaatleri
    public async Task<IActionResult> Index()
    {
        return View(await TumGunler());
    }

    // GET: CalismaSaatleri/Edit
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Edit()
    {
        return View(await TumGunler());
    }

    // POST: CalismaSaatleri/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Edit(List<CalismaSaati> form)
    {
        var kayitlar = await context.CalismaSaatleri.ToListAsync();

        // Formdan gelen her satır, günüyle eşleşen kayda uygulanır; Id formdan alınmaz.
        if (form.Count != 7 || form.Select(f => f.Gun).Distinct().Count() != 7) return BadRequest();
        var gelenler = form.ToDictionary(f => f.Gun);

        // Hekimlerin müsaitlik saatleri yeni çalışma saatlerinin dışında kalıyorsa kaydedilmez;
        // önce hekim saatleri düzeltilmelidir. Böylece randevu alınabilecek bir saat kliniğin kapalı olduğu
        // bir zamana denk gelemez.
        if (ModelState.IsValid)
        {
            var musaitlikler = await context.MusaitlikSaatleri
                .AsNoTracking()
                .Include(m => m.Veteriner)
                .ToListAsync();

            var tasanlar = musaitlikler
                .Where(m => !gelenler[m.Gun].Kapsar(m.BaslangicSaati, m.BitisSaati))
                .OrderBy(m => HaftaSirasi(m.Gun)).ThenBy(m => m.BaslangicSaati)
                .Select(m => $"{m.Veteriner!.AdSoyad} ({VeterinerlerController.GunAdi(m.Gun)} " +
                             $"{m.BaslangicSaati:HH\\:mm}-{m.BitisSaati:HH\\:mm})")
                .ToList();

            if (tasanlar.Count > 0)
            {
                ModelState.AddModelError(string.Empty,
                    "Şu hekim müsaitlik saatleri yeni çalışma saatlerinin dışında kalıyor; önce bunları düzenleyin: " +
                    string.Join(", ", tasanlar));
            }
        }

        if (!ModelState.IsValid)
        {
            return View(form.OrderBy(f => HaftaSirasi(f.Gun)).ToList());
        }

        foreach (var kayit in kayitlar)
        {
            var yeni = gelenler[kayit.Gun];
            kayit.Acik = yeni.Acik;
            kayit.AcilisSaati = yeni.AcilisSaati;
            kayit.KapanisSaati = yeni.KapanisSaati;
        }
        await context.SaveChangesAsync();

        TempData["Mesaj"] = "Çalışma saatleri güncellendi.";
        return RedirectToAction(nameof(Index));
    }
}
