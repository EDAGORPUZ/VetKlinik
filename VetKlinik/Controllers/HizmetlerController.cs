using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Controllers;

/// <summary>
/// Kliniğin sunduğu hizmetlerin yönetimi.
/// Listeleme ve detay herkese açıktır; ekleme, düzenleme ve silme yalnızca Admin rolüne aittir.
/// </summary>
public class HizmetlerController(ApplicationDbContext context) : Controller
{
    // GET: Hizmetler
    public async Task<IActionResult> Index()
    {
        var hizmetler = await context.Hizmetler
            .AsNoTracking()
            .OrderBy(h => h.Ad)
            .ToListAsync();

        return View(hizmetler);
    }

    // GET: Hizmetler/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id is null) return NotFound();

        var hizmet = await context.Hizmetler
            .AsNoTracking()
            .Include(h => h.Veterinerler)
            .FirstOrDefaultAsync(h => h.Id == id);

        if (hizmet is null) return NotFound();

        return View(hizmet);
    }

    // GET: Hizmetler/Create
    [Authorize(Roles = "Admin")]
    public IActionResult Create()
    {
        return View(new Hizmet { SureDakika = 30 });
    }

    // POST: Hizmetler/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([Bind("Ad,Aciklama,SureDakika,Ucret")] Hizmet hizmet)
    {
        if (await AyniIsimdeHizmetVarMi(hizmet.Ad, haricId: null))
        {
            ModelState.AddModelError(nameof(Hizmet.Ad), "Bu isimde bir hizmet zaten var.");
        }

        if (!ModelState.IsValid) return View(hizmet);

        context.Hizmetler.Add(hizmet);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"\"{hizmet.Ad}\" hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: Hizmetler/Edit/5
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null) return NotFound();

        var hizmet = await context.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();

        return View(hizmet);
    }

    // POST: Hizmetler/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Ad,Aciklama,SureDakika,Ucret")] Hizmet hizmet)
    {
        if (id != hizmet.Id) return NotFound();

        if (await AyniIsimdeHizmetVarMi(hizmet.Ad, haricId: id))
        {
            ModelState.AddModelError(nameof(Hizmet.Ad), "Bu isimde bir hizmet zaten var.");
        }

        if (!ModelState.IsValid) return View(hizmet);

        if (!await context.Hizmetler.AnyAsync(h => h.Id == id)) return NotFound();

        context.Update(hizmet);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"\"{hizmet.Ad}\" hizmeti güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: Hizmetler/Delete/5
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null) return NotFound();

        var hizmet = await context.Hizmetler
            .AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == id);

        if (hizmet is null) return NotFound();

        ViewBag.RandevuSayisi = await context.Randevular.CountAsync(r => r.HizmetId == id);
        return View(hizmet);
    }

    // POST: Hizmetler/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hizmet = await context.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();

        // Randevusu olan hizmet silinemez (veritabanında Restrict ilişkisi var).
        if (await context.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            TempData["Hata"] = $"\"{hizmet.Ad}\" hizmetine ait randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        context.Hizmetler.Remove(hizmet);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"\"{hizmet.Ad}\" hizmeti silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> AyniIsimdeHizmetVarMi(string? ad, int? haricId)
    {
        // Formda boş bırakılan ad null gelir; "zorunludur" mesajını modeldeki [Required] verir.
        if (string.IsNullOrWhiteSpace(ad)) return false;

        var aranan = ad.Trim().ToLower();
        return await context.Hizmetler.AnyAsync(h => h.Ad.ToLower() == aranan && h.Id != haricId);
    }
}
