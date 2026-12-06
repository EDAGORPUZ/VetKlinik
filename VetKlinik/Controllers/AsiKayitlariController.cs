using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;

namespace VetKlinik.Controllers;

/// <summary>
/// Aşı kayıtları ve aşı takvimi.
/// - Üye: yalnızca kendi hayvanlarının aşılarını görür, değişiklik yapamaz.
/// - Veteriner ve Admin: tüm aşıları görür; aşı ekler, düzenler ve siler.
/// Aşı tıbbi bir kayıt olduğu için hayvan sahibi tarafından girilmez.
/// Başkasının hayvanına ait bir kayda erişilmeye çalışılırsa 404 döner.
/// </summary>
[Authorize]
public class AsiKayitlariController(
    ApplicationDbContext context,
    UserManager<IdentityUser> kullaniciYoneticisi) : Controller
{
    private const string YonetimRolleri = Roller.Admin + "," + Roller.Veteriner;

    private string KullaniciId => kullaniciYoneticisi.GetUserId(User)!;

    private bool TumunuGorebilir => User.IsInRole(Roller.Admin) || User.IsInRole(Roller.Veteriner);

    private static DateOnly Bugun => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Giriş yapan kullanıcının görmeye yetkili olduğu aşı kayıtları. Tüm sorgular buradan başlar.</summary>
    private IQueryable<AsiKaydi> GorulebilenKayitlar() =>
        TumunuGorebilir
            ? context.AsiKayitlari
            : context.AsiKayitlari.Where(a => a.EvcilHayvan!.SahipId == KullaniciId);

    private IQueryable<EvcilHayvan> GorulebilenHayvanlar() =>
        TumunuGorebilir
            ? context.EvcilHayvanlar
            : context.EvcilHayvanlar.Where(e => e.SahipId == KullaniciId);

    // GET: AsiKayitlari?durum=yaklasan&hayvanId=3
    /// <summary>Aşı takvimi: tüm kayıtlar veya yalnızca yaklaşan / gecikmiş dozlar.</summary>
    public async Task<IActionResult> Index(string? durum, int? hayvanId)
    {
        var sorgu = GorulebilenKayitlar()
            .AsNoTracking()
            .Include(a => a.EvcilHayvan).ThenInclude(e => e!.Sahip)
            .AsQueryable();

        if (hayvanId is not null)
        {
            sorgu = sorgu.Where(a => a.EvcilHayvanId == hayvanId);
        }

        var bugun = Bugun;
        var sinir = bugun.AddDays(AsiTakvimi.YaklasanGunSayisi);

        // Aynı aşının sonradan yeni dozu girildiyse eski kaydın "sonraki doz" tarihi artık takip edilmez.
        // Bu yüzden yaklaşan/gecikmiş filtrelerinde yalnızca her hayvan + aşı adının en son kaydına bakılır.
        sorgu = durum switch
        {
            "yaklasan" => SonKayitlar(sorgu).Where(a => a.SonrakiDozTarihi >= bugun && a.SonrakiDozTarihi <= sinir),
            "gecikmis" => SonKayitlar(sorgu).Where(a => a.SonrakiDozTarihi < bugun),
            _ => sorgu
        };

        var kayitlar = durum is "yaklasan" or "gecikmis"
            ? await sorgu.OrderBy(a => a.SonrakiDozTarihi).ToListAsync()
            : await sorgu.OrderByDescending(a => a.YapildigiTarih).ThenBy(a => a.AsiAdi).ToListAsync();

        ViewBag.Durum = durum;
        ViewBag.HayvanId = hayvanId;
        ViewBag.Hayvanlar = await GorulebilenHayvanlar().AsNoTracking().OrderBy(e => e.Ad).ToListAsync();
        return View(kayitlar);
    }

    /// <summary>Her hayvan ve aşı adı için yalnızca en son yapılan dozu bırakır.</summary>
    private IQueryable<AsiKaydi> SonKayitlar(IQueryable<AsiKaydi> sorgu) =>
        sorgu.Where(a => !context.AsiKayitlari.Any(b =>
            b.EvcilHayvanId == a.EvcilHayvanId &&
            b.AsiAdi == a.AsiAdi &&
            (b.YapildigiTarih > a.YapildigiTarih || (b.YapildigiTarih == a.YapildigiTarih && b.Id > a.Id))));

    // GET: AsiKayitlari/Create?hayvanId=3
    [Authorize(Roles = YonetimRolleri)]
    public async Task<IActionResult> Create(int? hayvanId)
    {
        if (hayvanId is null) return NotFound();

        var hayvan = await context.EvcilHayvanlar.AsNoTracking().FirstOrDefaultAsync(e => e.Id == hayvanId);
        if (hayvan is null) return NotFound();

        ViewBag.Hayvan = hayvan;
        return View(new AsiKaydi { EvcilHayvanId = hayvan.Id, YapildigiTarih = Bugun });
    }

    // POST: AsiKayitlari/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = YonetimRolleri)]
    public async Task<IActionResult> Create([Bind("EvcilHayvanId,AsiAdi,YapildigiTarih,SonrakiDozTarihi")] AsiKaydi kayit)
    {
        var hayvan = await context.EvcilHayvanlar.AsNoTracking().FirstOrDefaultAsync(e => e.Id == kayit.EvcilHayvanId);
        if (hayvan is null) return NotFound();

        kayit.AsiAdi = kayit.AsiAdi?.Trim() ?? string.Empty;
        TarihleriKontrolEt(kayit, hayvan);

        if (!ModelState.IsValid)
        {
            ViewBag.Hayvan = hayvan;
            return View(kayit);
        }

        context.AsiKayitlari.Add(kayit);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{hayvan.Ad} için {kayit.AsiAdi} aşısı kaydedildi.";
        return RedirectToAction(nameof(EvcilHayvanlarController.Details), "EvcilHayvanlar", new { id = hayvan.Id });
    }

    // GET: AsiKayitlari/Edit/5
    [Authorize(Roles = YonetimRolleri)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null) return NotFound();

        var kayit = await context.AsiKayitlari
            .AsNoTracking()
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (kayit is null) return NotFound();

        ViewBag.Hayvan = kayit.EvcilHayvan;
        return View(kayit);
    }

    // POST: AsiKayitlari/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = YonetimRolleri)]
    public async Task<IActionResult> Edit(int id, [Bind("Id,AsiAdi,YapildigiTarih,SonrakiDozTarihi")] AsiKaydi form)
    {
        if (id != form.Id) return NotFound();

        // Kaydın hangi hayvana ait olduğu formdan değil veritabanından alınır.
        var kayit = await context.AsiKayitlari
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (kayit is null) return NotFound();

        form.EvcilHayvanId = kayit.EvcilHayvanId;
        form.AsiAdi = form.AsiAdi?.Trim() ?? string.Empty;
        TarihleriKontrolEt(form, kayit.EvcilHayvan!);

        if (!ModelState.IsValid)
        {
            ViewBag.Hayvan = kayit.EvcilHayvan;
            return View(form);
        }

        kayit.AsiAdi = form.AsiAdi;
        kayit.YapildigiTarih = form.YapildigiTarih;
        kayit.SonrakiDozTarihi = form.SonrakiDozTarihi;
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{kayit.AsiAdi} aşı kaydı güncellendi.";
        return RedirectToAction(nameof(EvcilHayvanlarController.Details), "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    // GET: AsiKayitlari/Delete/5
    [Authorize(Roles = YonetimRolleri)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null) return NotFound();

        var kayit = await context.AsiKayitlari
            .AsNoTracking()
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (kayit is null) return NotFound();

        return View(kayit);
    }

    // POST: AsiKayitlari/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = YonetimRolleri)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var kayit = await context.AsiKayitlari.FirstOrDefaultAsync(a => a.Id == id);
        if (kayit is null) return NotFound();

        context.AsiKayitlari.Remove(kayit);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{kayit.AsiAdi} aşı kaydı silindi.";
        return RedirectToAction(nameof(EvcilHayvanlarController.Details), "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    /// <summary>
    /// Aşı bugünden ileri bir tarihte ya da hayvan doğmadan önce yapılmış olamaz.
    /// "Sonraki doz, yapıldığı tarihten sonra olmalı" kuralı modeldeki Validate metodunda.
    /// </summary>
    private void TarihleriKontrolEt(AsiKaydi kayit, EvcilHayvan hayvan)
    {
        if (kayit.YapildigiTarih > Bugun)
        {
            ModelState.AddModelError(nameof(AsiKaydi.YapildigiTarih), "Aşının yapıldığı tarih bugünden sonra olamaz.");
        }
        else if (kayit.YapildigiTarih < hayvan.DogumTarihi)
        {
            ModelState.AddModelError(nameof(AsiKaydi.YapildigiTarih),
                $"Aşı, hayvanın doğum tarihinden ({hayvan.DogumTarihi:dd.MM.yyyy}) önce yapılmış olamaz.");
        }
    }
}
