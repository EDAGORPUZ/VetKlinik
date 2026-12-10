using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

/// <summary>
/// Randevu sayfaları. İş kuralları (müsaitlik, çakışma, yetki) RandevuServisi'ndedir; bu controller
/// yalnızca formları hazırlar, servisi çağırır ve sonucu kullanıcıya gösterir.
/// - Üye: kendi hayvanları için randevu alır, bekleyen randevusunu değiştirir veya iptal eder.
/// - Veteriner: yalnızca kendi randevularını görür.
/// - Admin: tüm randevuları görür, kalıcı olarak silebilir.
/// Başkasına ait bir randevunun id'si yazılırsa 404 döner.
/// </summary>
[Authorize]
public class RandevularController(
    ApplicationDbContext context,
    UserManager<IdentityUser> kullaniciYoneticisi,
    RandevuServisi randevuServisi) : Controller
{
    private string KullaniciId => kullaniciYoneticisi.GetUserId(User)!;

    /// <summary>Servise verilecek kullanıcı bilgisi. Hekim hesabıysa bağlı olduğu hekim kaydı da bulunur.</summary>
    private async Task<IslemYapan> IslemYapanAsync()
    {
        int? veterinerId = null;
        if (User.IsInRole(Roller.Veteriner))
        {
            veterinerId = await context.Veterinerler
                .Where(v => v.KullaniciId == KullaniciId)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();
        }
        return new IslemYapan(KullaniciId, User.IsInRole(Roller.Admin), veterinerId);
    }

    /// <summary>Kullanıcının görmeye yetkili olduğu randevular. Tüm sorgular buradan başlar.</summary>
    private IQueryable<Randevu> GorulebilenRandevular(IslemYapan yapan)
    {
        var sorgu = context.Randevular.AsQueryable();
        if (yapan.Admin) return sorgu;
        if (yapan.VeterinerId is { } vetId) return sorgu.Where(r => r.VeterinerId == vetId);
        return sorgu.Where(r => r.EvcilHayvan!.SahipId == yapan.KullaniciId);
    }

    // GET: Randevular?filtre=gelecek
    public async Task<IActionResult> Index(string? filtre, RandevuDurumu? durum)
    {
        var yapan = await IslemYapanAsync();
        var simdi = DateTime.Now;

        var sorgu = GorulebilenRandevular(yapan)
            .AsNoTracking()
            .Include(r => r.EvcilHayvan).ThenInclude(e => e!.Sahip)
            .Include(r => r.Veteriner)
            .Include(r => r.Hizmet)
            .AsQueryable();

        filtre ??= "gelecek";
        sorgu = filtre switch
        {
            "gecmis" => sorgu.Where(r => r.BaslangicZamani < simdi),
            // Hekim/Admin için onay bekleyenler; saati geçmiş olanlar da görünsün ki reddedilebilsin.
            "bekleyen" => sorgu.Where(r => r.Durum == RandevuDurumu.Bekliyor),
            "tumu" => sorgu,
            _ => sorgu.Where(r => r.BaslangicZamani >= simdi)
        };
        if (durum is not null) sorgu = sorgu.Where(r => r.Durum == durum);

        var randevular = filtre is "gelecek" or "bekleyen"
            ? await sorgu.OrderBy(r => r.BaslangicZamani).ToListAsync()
            : await sorgu.OrderByDescending(r => r.BaslangicZamani).ToListAsync();

        ViewBag.Filtre = filtre;
        ViewBag.Durum = durum;
        ViewBag.IslemYapan = yapan;
        return View(randevular);
    }

    // GET: Randevular/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id is null) return NotFound();
        var yapan = await IslemYapanAsync();

        var randevu = await GorulebilenRandevular(yapan)
            .AsNoTracking()
            .Include(r => r.EvcilHayvan).ThenInclude(e => e!.Sahip)
            .Include(r => r.Veteriner)
            .Include(r => r.Hizmet)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (randevu is null) return NotFound();

        ViewBag.IslemYapan = yapan;
        return View(randevu);
    }

    // GET: Randevular/Create?hayvanId=3
    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> Create(int? hayvanId)
    {
        var model = new RandevuFormModel
        {
            EvcilHayvanId = hayvanId ?? 0,
            Tarih = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };
        await SecenekleriDoldur(model);
        if (model.HayvanSecenekleri.Count == 0)
        {
            TempData["Hata"] = "Randevu alabilmek için önce bir evcil hayvan eklemelisiniz.";
            return RedirectToAction(nameof(EvcilHayvanlarController.Create), "EvcilHayvanlar");
        }
        return View(model);
    }

    // POST: Randevular/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> Create(RandevuFormModel model)
    {
        if (ModelState.IsValid)
        {
            var istek = new RandevuIstegi(model.EvcilHayvanId, model.HizmetId, model.VeterinerId,
                model.Tarih!.Value.ToDateTime(model.Saat!.Value));
            var sonuc = await randevuServisi.OlusturAsync(istek, await IslemYapanAsync());

            if (sonuc.Basarili)
            {
                TempData["Mesaj"] = "Randevu talebiniz alındı. Veteriner onayladığında durumu \"Onaylandı\" olacak.";
                return RedirectToAction(nameof(Details), new { id = sonuc.Deger!.Id });
            }
            // Uygun olmayan saat, çakışma vb. nedenler kullanıcıya formda gösterilir.
            ModelState.AddModelError(string.Empty, sonuc.Hata!);
        }

        await SecenekleriDoldur(model);
        return View(model);
    }

    // GET: Randevular/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null) return NotFound();
        var randevu = await DegistirilebilirRandevu(id.Value);
        if (randevu is null) return NotFound();

        if (randevu.Durum != RandevuDurumu.Bekliyor || randevu.BaslangicZamani <= DateTime.Now)
        {
            TempData["Hata"] = "Yalnızca henüz başlamamış, bekleyen randevular değiştirilebilir.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var model = new RandevuFormModel
        {
            Id = randevu.Id,
            EvcilHayvanId = randevu.EvcilHayvanId,
            HayvanAdi = randevu.EvcilHayvan!.Ad,
            HizmetId = randevu.HizmetId,
            VeterinerId = randevu.VeterinerId,
            Tarih = DateOnly.FromDateTime(randevu.BaslangicZamani),
            Saat = TimeOnly.FromDateTime(randevu.BaslangicZamani)
        };
        await SecenekleriDoldur(model);
        return View(model);
    }

    // POST: Randevular/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RandevuFormModel model)
    {
        if (id != model.Id) return NotFound();
        var randevu = await DegistirilebilirRandevu(id);
        if (randevu is null) return NotFound();

        // Hayvan formdan değil kayıttan alınır.
        model.EvcilHayvanId = randevu.EvcilHayvanId;
        model.HayvanAdi = randevu.EvcilHayvan!.Ad;
        ModelState.Remove(nameof(RandevuFormModel.EvcilHayvanId));

        if (ModelState.IsValid)
        {
            var istek = new RandevuIstegi(randevu.EvcilHayvanId, model.HizmetId, model.VeterinerId,
                model.Tarih!.Value.ToDateTime(model.Saat!.Value));
            var sonuc = await randevuServisi.GuncelleAsync(id, istek, await IslemYapanAsync());

            if (sonuc.Bulunamadi && sonuc.Hata == "Randevu bulunamadı.") return NotFound();
            if (sonuc.Basarili)
            {
                TempData["Mesaj"] = "Randevu güncellendi.";
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError(string.Empty, sonuc.Hata!);
        }

        await SecenekleriDoldur(model);
        return View(model);
    }

    /// <summary>Değiştirme/iptal yetkisi olan randevu: hayvan sahibi veya Admin. Diğerleri için null (404).</summary>
    private async Task<Randevu?> DegistirilebilirRandevu(int id)
    {
        var admin = User.IsInRole(Roller.Admin);
        return await context.Randevular
            .AsNoTracking()
            .Include(r => r.EvcilHayvan)
            .FirstOrDefaultAsync(r => r.Id == id && (admin || r.EvcilHayvan!.SahipId == KullaniciId));
    }

    // POST: Randevular/Iptal/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Iptal(int id)
    {
        var sonuc = await randevuServisi.IptalEtAsync(id, await IslemYapanAsync());
        if (sonuc.Bulunamadi) return NotFound();

        if (sonuc.Basarili) TempData["Mesaj"] = "Randevu iptal edildi.";
        else TempData["Hata"] = sonuc.Hata;
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: Randevular/Onayla/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public async Task<IActionResult> Onayla(int id, string? donus) =>
        SonucuGoster(await randevuServisi.OnaylaAsync(id, await IslemYapanAsync()), "Randevu onaylandı.", id, donus);

    // POST: Randevular/Reddet/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public async Task<IActionResult> Reddet(int id, string? donus) =>
        SonucuGoster(await randevuServisi.ReddetAsync(id, await IslemYapanAsync()), "Randevu reddedildi.", id, donus);

    // POST: Randevular/Tamamla/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public async Task<IActionResult> Tamamla(int id, string? muayeneNotu) =>
        SonucuGoster(await randevuServisi.TamamlaAsync(id, muayeneNotu, await IslemYapanAsync()),
            "Randevu tamamlandı olarak işaretlendi.", id, null);

    // POST: Randevular/MuayeneNotu/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public async Task<IActionResult> MuayeneNotu(int id, string? muayeneNotu) =>
        SonucuGoster(await randevuServisi.MuayeneNotuKaydetAsync(id, muayeneNotu, await IslemYapanAsync()),
            "Muayene notu kaydedildi.", id, null);

    /// <summary>
    /// Servis sonucunu mesaj olarak gösterip detay sayfasına (veya listeden gelindiyse "Onay Bekleyen" listesine) döner.
    /// Yetkisiz kullanıcı için servis "bulunamadı" döndüğünden 404 verilir.
    /// </summary>
    private IActionResult SonucuGoster(IslemSonucu<Randevu> sonuc, string basariMesaji, int id, string? donus)
    {
        if (sonuc.Bulunamadi) return NotFound();

        if (sonuc.Basarili) TempData["Mesaj"] = basariMesaji;
        else TempData["Hata"] = sonuc.Hata;

        return donus == "liste"
            ? RedirectToAction(nameof(Index), new { filtre = "bekleyen" })
            : RedirectToAction(nameof(Details), new { id });
    }

    // GET: Randevular/Delete/5
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null) return NotFound();
        var randevu = await context.Randevular
            .AsNoTracking()
            .Include(r => r.EvcilHayvan).ThenInclude(e => e!.Sahip)
            .Include(r => r.Veteriner)
            .Include(r => r.Hizmet)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (randevu is null) return NotFound();
        return View(randevu);
    }

    // POST: Randevular/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var sonuc = await randevuServisi.SilAsync(id, await IslemYapanAsync());
        if (sonuc.Bulunamadi) return NotFound();

        TempData["Mesaj"] = "Randevu silindi.";
        return RedirectToAction(nameof(Index), new { filtre = "tumu" });
    }

    // GET: Randevular/UygunSaatler?hizmetId=1&tarih=2026-12-14&haricRandevuId=5
    /// <summary>Randevu formundaki "uygun saatler" listesi için JSON döner (servisin UygunSaatlerAsync metodu).</summary>
    [HttpGet]
    public async Task<IActionResult> UygunSaatler(int hizmetId, DateOnly tarih, int? haricRandevuId)
    {
        // Başkasının randevusunun id'si verilirse yok sayılır; o randevu dolu görünmeye devam eder.
        if (haricRandevuId is { } haric && await DegistirilebilirRandevu(haric) is null) haricRandevuId = null;

        var sonuc = await randevuServisi.UygunSaatlerAsync(hizmetId, tarih, haricRandevuId: haricRandevuId);
        if (sonuc.Bulunamadi) return NotFound(new { hata = sonuc.Hata });
        if (!sonuc.Basarili) return BadRequest(new { hata = sonuc.Hata });

        return Json(sonuc.Deger!.Select(h => new
        {
            veterinerId = h.VeterinerId,
            adSoyad = h.AdSoyad,
            saatler = h.Saatler.Select(s => s.ToString("HH:mm"))
        }));
    }

    private async Task SecenekleriDoldur(RandevuFormModel model)
    {
        model.HayvanSecenekleri = await context.EvcilHayvanlar
            .Where(e => e.SahipId == KullaniciId)
            .OrderBy(e => e.Ad)
            .Select(e => new SelectListItem($"{e.Ad} ({e.Tur})", e.Id.ToString()))
            .ToListAsync();

        model.HizmetSecenekleri = (await context.Hizmetler
                .OrderBy(h => h.Ad)
                .Select(h => new { h.Id, h.Ad, h.SureDakika, h.Ucret })
                .ToListAsync())
            .Select(h => new SelectListItem($"{h.Ad} ({h.SureDakika} dk, {h.Ucret:0.##} TL)", h.Id.ToString()))
            .ToList();

        model.HekimSecenekleri = (await context.Veterinerler
                .OrderBy(v => v.Ad).ThenBy(v => v.Soyad)
                .Select(v => new { v.Id, v.Ad, v.Soyad, Hizmetler = v.Hizmetler.Select(h => h.Id).ToList() })
                .ToListAsync())
            .Select(v => new HekimSecenegi(v.Id, $"{v.Ad} {v.Soyad}", v.Hizmetler))
            .ToList();
    }
}
