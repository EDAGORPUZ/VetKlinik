using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

/// <summary>
/// Kullanıcının kendi MCP erişim anahtarlarını oluşturduğu ve iptal ettiği sayfa.
/// Her kullanıcı yalnızca kendi anahtarlarını görür.
/// </summary>
[Authorize]
public class McpErisimController(ApplicationDbContext context, UserManager<IdentityUser> kullaniciYoneticisi) : Controller
{
    private const int AnahtarSiniri = 5;

    private string KullaniciId => kullaniciYoneticisi.GetUserId(User)!;

    // GET: McpErisim
    public async Task<IActionResult> Index()
    {
        // Kullanıcının hiç anahtarı yoksa sayfayı ilk açışında otomatik bir anahtar oluşturulur ve bir kez gösterilir.
        // Anahtar depoya veya ayar dosyasına yazılmaz; her kullanıcı kendi anahtarını kendi hesabından alır.
        if (!await context.McpErisimAnahtarlari.AnyAsync(a => a.KullaniciId == KullaniciId))
        {
            ViewData["YeniAnahtar"] = await AnahtarOlustur("Otomatik anahtar");
            ViewData["OtomatikOlustu"] = true;
        }

        var anahtarlar = await context.McpErisimAnahtarlari
            .AsNoTracking()
            .Where(a => a.KullaniciId == KullaniciId)
            .OrderByDescending(a => a.OlusturulmaTarihi)
            .ToListAsync();

        ViewBag.McpAdresi = $"{Request.Scheme}://{Request.Host}/mcp";
        return View(anahtarlar);
    }

    // POST: McpErisim/Olustur
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Olustur(string? ad)
    {
        ad = ad?.Trim();
        if (string.IsNullOrEmpty(ad) || ad.Length > 50)
        {
            TempData["Hata"] = "Anahtar adı 1-50 karakter olmalıdır.";
            return RedirectToAction(nameof(Index));
        }
        if (await context.McpErisimAnahtarlari.CountAsync(a => a.KullaniciId == KullaniciId) >= AnahtarSiniri)
        {
            TempData["Hata"] = $"En fazla {AnahtarSiniri} anahtarınız olabilir; yenisi için eskilerden birini silin.";
            return RedirectToAction(nameof(Index));
        }

        // Anahtar veritabanında saklanmadığı için yalnızca bu seferlik gösterilir.
        TempData["YeniAnahtar"] = await AnahtarOlustur(ad);
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Yeni anahtar üretir, yalnızca özetini kaydeder ve anahtarın kendisini döner.</summary>
    private async Task<string> AnahtarOlustur(string ad)
    {
        var anahtar = McpAnahtarKimlikDogrulama.YeniAnahtar();
        context.McpErisimAnahtarlari.Add(new McpErisimAnahtari
        {
            KullaniciId = KullaniciId,
            Ad = ad,
            AnahtarOzeti = McpAnahtarKimlikDogrulama.Ozet(anahtar),
            OnEk = anahtar[..8],
            OlusturulmaTarihi = DateTime.Now
        });
        await context.SaveChangesAsync();
        return anahtar;
    }

    // POST: McpErisim/Sil/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil(int id)
    {
        var anahtar = await context.McpErisimAnahtarlari.FirstOrDefaultAsync(a => a.Id == id && a.KullaniciId == KullaniciId);
        if (anahtar is null) return NotFound();

        context.McpErisimAnahtarlari.Remove(anahtar);
        await context.SaveChangesAsync();

        TempData["Mesaj"] = $"\"{anahtar.Ad}\" anahtarı iptal edildi; bu anahtarla artık bağlanılamaz.";
        return RedirectToAction(nameof(Index));
    }
}
