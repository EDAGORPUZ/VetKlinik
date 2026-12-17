using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Services;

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
    UserManager<IdentityUser> kullaniciYoneticisi,
    IWebHostEnvironment ortam,
    ErisimServisi erisim,
    IslemYapanServisi islemYapanServisi) : Controller
{
    private const long MaksimumFotografBoyutu = 2 * 1024 * 1024; // 2 MB
    private static readonly string[] IzinliUzantilar = [".jpg", ".jpeg", ".png", ".webp"];
    private const string FotografKlasoru = "uploads/hayvanlar";

    private string KullaniciId => kullaniciYoneticisi.GetUserId(User)!;

    /// <summary>İşlemi yapan kullanıcı (istek boyunca bir kez hesaplanır). Yetki kuralları ErisimServisi'nde.</summary>
    private IslemYapan? yapan;
    private async Task<IslemYapan> Yapan() => yapan ??= await islemYapanServisi.OlusturAsync(User);

    /// <summary>Giriş yapan kullanıcının görmeye yetkili olduğu hayvanlar. Tüm sorgular buradan başlar.</summary>
    private async Task<IQueryable<EvcilHayvan>> GorulebilenHayvanlar() => erisim.GorulebilenHayvanlar(await Yapan());

    /// <summary>Değiştirme yetkisi: hayvanın sahibi veya Admin.</summary>
    private async Task<bool> DegistirebilirMi(EvcilHayvan hayvan) => ErisimServisi.HayvaniDegistirebilir(hayvan, await Yapan());

    // GET: EvcilHayvanlar
    public async Task<IActionResult> Index()
    {
        var hayvanlar = await (await GorulebilenHayvanlar())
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

        var hayvan = await (await GorulebilenHayvanlar())
            .AsNoTracking()
            .Include(e => e.Sahip)
            .Include(e => e.AsiKayitlari)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (hayvan is null) return NotFound();

        // Muayene geçmişi: tamamlanmış randevular ve hekimin girdiği notlar.
        ViewBag.Muayeneler = await context.Randevular
            .AsNoTracking()
            .Include(r => r.Veteriner)
            .Include(r => r.Hizmet)
            .Where(r => r.EvcilHayvanId == hayvan.Id && r.Durum == RandevuDurumu.Tamamlandi)
            .OrderByDescending(r => r.BaslangicZamani)
            .ToListAsync();

        // Hekim başka hekimin notunu geçmişte okur ama randevu sayfasını açamaz; ona bağlantı verilmez.
        ViewBag.AcilabilirRandevular = (await erisim.GorulebilenRandevular(await Yapan())
            .Where(r => r.EvcilHayvanId == hayvan.Id)
            .Select(r => r.Id)
            .ToListAsync()).ToHashSet();

        ViewBag.Degistirebilir = await DegistirebilirMi(hayvan);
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
    public async Task<IActionResult> Create([Bind("Ad,Tur,Irk,DogumTarihi,Kilo")] EvcilHayvan hayvan, IFormFile? fotograf)
    {
        // Sahip formdan alınmaz; her zaman giriş yapan kullanıcıdır.
        hayvan.SahipId = KullaniciId;
        ModelState.Remove(nameof(EvcilHayvan.SahipId));
        DogumTarihiniKontrolEt(hayvan);
        FotografiKontrolEt(fotograf);

        if (!ModelState.IsValid) return View(hayvan);

        if (fotograf is not null)
        {
            hayvan.FotografYolu = await FotografiKaydet(fotograf);
        }

        context.EvcilHayvanlar.Add(hayvan);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{hayvan.Ad} kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    // GET: EvcilHayvanlar/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id is null) return NotFound();

        var hayvan = await (await GorulebilenHayvanlar())
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id);

        if (hayvan is null || !await DegistirebilirMi(hayvan)) return NotFound();

        return View(hayvan);
    }

    // POST: EvcilHayvanlar/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Ad,Tur,Irk,DogumTarihi,Kilo")] EvcilHayvan form,
        IFormFile? fotograf, bool fotografiKaldir = false)
    {
        if (id != form.Id) return NotFound();

        // Kayıt veritabanından yeniden okunur; sahip bilgisi formdan değil buradan gelir.
        var hayvan = await (await GorulebilenHayvanlar()).FirstOrDefaultAsync(e => e.Id == id);
        if (hayvan is null || !await DegistirebilirMi(hayvan)) return NotFound();

        ModelState.Remove(nameof(EvcilHayvan.SahipId));
        DogumTarihiniKontrolEt(form);
        FotografiKontrolEt(fotograf);

        if (!ModelState.IsValid)
        {
            form.SahipId = hayvan.SahipId;
            form.FotografYolu = hayvan.FotografYolu;
            return View(form);
        }

        hayvan.Ad = form.Ad;
        hayvan.Tur = form.Tur;
        hayvan.Irk = form.Irk;
        hayvan.DogumTarihi = form.DogumTarihi;
        hayvan.Kilo = form.Kilo;

        // Yeni fotoğraf yüklendiyse veya kaldırma işaretlendiyse eski dosya silinir.
        if (fotograf is not null || fotografiKaldir)
        {
            FotografDosyasiniSil(hayvan.FotografYolu);
            hayvan.FotografYolu = fotograf is not null ? await FotografiKaydet(fotograf) : null;
        }

        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"{hayvan.Ad} güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // GET: EvcilHayvanlar/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id is null) return NotFound();

        var hayvan = await (await GorulebilenHayvanlar())
            .AsNoTracking()
            .Include(e => e.Sahip)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (hayvan is null || !await DegistirebilirMi(hayvan)) return NotFound();

        ViewBag.AsiSayisi = await context.AsiKayitlari.CountAsync(a => a.EvcilHayvanId == id);
        ViewBag.RandevuSayisi = await context.Randevular.CountAsync(r => r.EvcilHayvanId == id);
        return View(hayvan);
    }

    // POST: EvcilHayvanlar/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hayvan = await (await GorulebilenHayvanlar()).FirstOrDefaultAsync(e => e.Id == id);
        if (hayvan is null || !await DegistirebilirMi(hayvan)) return NotFound();

        // Aşı kayıtları ve randevular veritabanında Cascade ile birlikte silinir.
        context.EvcilHayvanlar.Remove(hayvan);
        await context.SaveChangesAsync();
        FotografDosyasiniSil(hayvan.FotografYolu);

        TempData["Mesaj"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Fotoğraf isteğe bağlıdır; yüklendiyse uzantı ve boyut kontrol edilir.</summary>
    private void FotografiKontrolEt(IFormFile? fotograf)
    {
        if (fotograf is null) return;

        var uzanti = Path.GetExtension(fotograf.FileName).ToLowerInvariant();
        if (!IzinliUzantilar.Contains(uzanti))
        {
            ModelState.AddModelError(nameof(EvcilHayvan.FotografYolu), "Yalnızca JPG, PNG veya WEBP fotoğraf yüklenebilir.");
        }
        else if (fotograf.Length == 0 || fotograf.Length > MaksimumFotografBoyutu)
        {
            ModelState.AddModelError(nameof(EvcilHayvan.FotografYolu), "Fotoğraf en fazla 2 MB olabilir.");
        }
    }

    /// <summary>
    /// Fotoğrafı wwwroot/uploads/hayvanlar altına rastgele (Guid) bir adla kaydeder.
    /// Kullanıcının verdiği dosya adı kullanılmaz; böylece aynı isimli dosyalar çakışmaz
    /// ve "../" gibi zararlı adlarla başka klasörlere yazılamaz.
    /// </summary>
    private async Task<string> FotografiKaydet(IFormFile fotograf)
    {
        var klasor = Path.Combine(ortam.WebRootPath, FotografKlasoru);
        Directory.CreateDirectory(klasor);

        var dosyaAdi = $"{Guid.NewGuid():N}{Path.GetExtension(fotograf.FileName).ToLowerInvariant()}";
        await using var akis = System.IO.File.Create(Path.Combine(klasor, dosyaAdi));
        await fotograf.CopyToAsync(akis);

        return $"/{FotografKlasoru}/{dosyaAdi}";
    }

    private void FotografDosyasiniSil(string? fotografYolu)
    {
        if (string.IsNullOrEmpty(fotografYolu)) return;

        var tamYol = Path.Combine(ortam.WebRootPath, FotografKlasoru, Path.GetFileName(fotografYolu));
        if (System.IO.File.Exists(tamYol))
        {
            System.IO.File.Delete(tamYol);
        }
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
