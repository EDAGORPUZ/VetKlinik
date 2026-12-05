using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;

namespace VetKlinik.Controllers;

/// <summary>
/// Evcil hayvan yönetimi.
/// - Üye: yalnızca kendi hayvanlarını görür, ekler, düzenler ve siler.
/// - Veteriner: tüm hayvanları görüntüleyebilir (muayene için), değişiklik yapamaz.
/// - Admin: tüm hayvanları görür, düzenler ve siler.
/// Başkasına ait bir hayvanın id'si adres çubuğuna yazılırsa 404 döner; kaydın varlığı bile belli edilmez.
/// </summary>
[Authorize]
public class EvcilHayvanlarController(
    ApplicationDbContext context,
    UserManager<IdentityUser> kullaniciYoneticisi) : Controller
{
    private string KullaniciId => kullaniciYoneticisi.GetUserId(User)!;

    private bool TumunuGorebilir => User.IsInRole(Roller.Admin) || User.IsInRole(Roller.Veteriner);

    /// <summary>Giriş yapan kullanıcının görmeye yetkili olduğu hayvanlar. Tüm sorgular buradan başlar.</summary>
    private IQueryable<EvcilHayvan> GorulebilenHayvanlar() =>
        TumunuGorebilir
            ? context.EvcilHayvanlar
            : context.EvcilHayvanlar.Where(e => e.SahipId == KullaniciId);

    /// <summary>Değiştirme yetkisi: hayvanın sahibi veya Admin.</summary>
    private bool DegistirebilirMi(EvcilHayvan hayvan) =>
        hayvan.SahipId == KullaniciId || User.IsInRole(Roller.Admin);

    // GET: EvcilHayvanlar
    public async Task<IActionResult> Index()
    {
        var hayvanlar = await GorulebilenHayvanlar()
            .AsNoTracking()
            .Include(e => e.Sahip)
            .OrderBy(e => e.Ad)
            .ToListAsync();

        return View(hayvanlar);
    }

    // GET: EvcilHayvanlar/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id is null) return NotFound();

        var hayvan = await GorulebilenHayvanlar()
            .AsNoTracking()
            .Include(e => e.Sahip)
            .Include(e => e.AsiKayitlari)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (hayvan is null) return NotFound();

        ViewBag.Degistirebilir = DegistirebilirMi(hayvan);
        return View(hayvan);
    }

    // GET: EvcilHayvanlar/Create
    [Authorize(Roles = Roller.Uye)]
    public IActionResult Create()
    {
        return View(new EvcilHayvan { DogumTarihi = DateOnly.FromDateTime(DateTime.Today) });
    }

    // POST: EvcilHayvanlar/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> Create([Bind("Ad,Tur,Irk,DogumTarihi,Kilo")] EvcilHayvan hayvan)
    {
        // Sahip formdan alınmaz; her zaman giriş yapan kullanıcıdır.
        hayvan.SahipId = KullaniciId;
        ModelState.Remove(nameof(EvcilHayvan.SahipId));
        DogumTarihiniKontrolEt(hayvan);

        if (!ModelState.IsValid) return View(hayvan);

        context.EvcilHayvanlar.Add(hayvan);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{hayvan.Ad} kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: EvcilHayvanlar/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null) return NotFound();

        var hayvan = await GorulebilenHayvanlar()
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id);

        if (hayvan is null || !DegistirebilirMi(hayvan)) return NotFound();

        return View(hayvan);
    }

    // POST: EvcilHayvanlar/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Ad,Tur,Irk,DogumTarihi,Kilo")] EvcilHayvan form)
    {
        if (id != form.Id) return NotFound();

        // Kayıt veritabanından yeniden okunur; sahip bilgisi formdan değil buradan gelir.
        var hayvan = await GorulebilenHayvanlar().FirstOrDefaultAsync(e => e.Id == id);
        if (hayvan is null || !DegistirebilirMi(hayvan)) return NotFound();

        ModelState.Remove(nameof(EvcilHayvan.SahipId));
        DogumTarihiniKontrolEt(form);

        if (!ModelState.IsValid)
        {
            form.SahipId = hayvan.SahipId;
            return View(form);
        }

        hayvan.Ad = form.Ad;
        hayvan.Tur = form.Tur;
        hayvan.Irk = form.Irk;
        hayvan.DogumTarihi = form.DogumTarihi;
        hayvan.Kilo = form.Kilo;
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{hayvan.Ad} güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // GET: EvcilHayvanlar/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null) return NotFound();

        var hayvan = await GorulebilenHayvanlar()
            .AsNoTracking()
            .Include(e => e.Sahip)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (hayvan is null || !DegistirebilirMi(hayvan)) return NotFound();

        ViewBag.AsiSayisi = await context.AsiKayitlari.CountAsync(a => a.EvcilHayvanId == id);
        ViewBag.RandevuSayisi = await context.Randevular.CountAsync(r => r.EvcilHayvanId == id);
        return View(hayvan);
    }

    // POST: EvcilHayvanlar/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hayvan = await GorulebilenHayvanlar().FirstOrDefaultAsync(e => e.Id == id);
        if (hayvan is null || !DegistirebilirMi(hayvan)) return NotFound();

        // Aşı kayıtları ve randevular veritabanında Cascade ile birlikte silinir.
        context.EvcilHayvanlar.Remove(hayvan);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    private void DogumTarihiniKontrolEt(EvcilHayvan hayvan)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        if (hayvan.DogumTarihi > bugun)
        {
            ModelState.AddModelError(nameof(EvcilHayvan.DogumTarihi), "Doğum tarihi bugünden sonra olamaz.");
        }
        else if (hayvan.DogumTarihi < bugun.AddYears(-60))
        {
            ModelState.AddModelError(nameof(EvcilHayvan.DogumTarihi), "Doğum tarihi 60 yıldan eski olamaz.");
        }
    }
}
