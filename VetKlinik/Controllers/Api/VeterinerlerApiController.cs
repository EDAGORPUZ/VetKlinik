using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Dto;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>Veteriner hekimler ve uygun hekim/saat sorgusu. Herkese açık.</summary>
[Route("api/veterinerler")]
public class VeterinerlerApiController(ApplicationDbContext context, RandevuServisi randevuServisi) : ApiTemelController
{
    /// <summary>
    /// GET /api/veterinerler?uzmanlik=cerrahi&amp;hizmetId=3&amp;ara=ayşe
    /// Tüm hekimleri listeler; uzmanlık adına, verdiği hizmete ve ada göre filtrelenebilir (LINQ).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<VeterinerDto>>> Listele(string? uzmanlik, int? hizmetId, string? ara)
    {
        var sorgu = context.Veterinerler.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(uzmanlik))
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => u.Ad.ToLower().Contains(uzmanlik.Trim().ToLower())));
        if (hizmetId is { } hid)
            sorgu = sorgu.Where(v => v.Hizmetler.Any(h => h.Id == hid));
        if (!string.IsNullOrWhiteSpace(ara))
            sorgu = sorgu.Where(v => (v.Ad + " " + v.Soyad).ToLower().Contains(ara.Trim().ToLower()));

        return await sorgu
            .OrderBy(v => v.Ad).ThenBy(v => v.Soyad)
            .Select(v => new VeterinerDto(
                v.Id,
                v.Ad + " " + v.Soyad,
                v.Telefon,
                v.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
                v.Hizmetler.OrderBy(h => h.Ad).Select(h => new HizmetOzetDto(h.Id, h.Ad)).ToList()))
            .ToListAsync();
    }

    /// <summary>GET /api/veterinerler/5 — hekim ve haftalık müsaitlik saatleri.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<VeterinerDetayDto>> Getir(int id)
    {
        var v = await context.Veterinerler.AsNoTracking()
            .Include(x => x.Uzmanliklar)
            .Include(x => x.Hizmetler)
            .Include(x => x.MusaitlikSaatleri)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return Bulunamadi($"{id} numaralı veteriner bulunamadı.");

        return new VeterinerDetayDto(
            v.Id,
            v.AdSoyad,
            v.Telefon,
            v.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
            v.Hizmetler.OrderBy(h => h.Ad).Select(h => new HizmetOzetDto(h.Id, h.Ad)).ToList(),
            v.MusaitlikSaatleri
                .OrderBy(m => ((int)m.Gun + 6) % 7).ThenBy(m => m.BaslangicSaati)
                .Select(m => new MusaitlikDto(RandevuServisi.GunAdi(m.Gun), m.BaslangicSaati, m.BitisSaati))
                .ToList());
    }

    /// <summary>
    /// GET /api/veterinerler/uygun?hizmetId=1&amp;tarih=2026-12-21
    /// Belirli bir tarihte seçilen hizmeti verebilecek, boş saati olan hekimler ve boş başlangıç saatleri.
    /// Kurallar randevu sayfasıyla aynıdır (RandevuServisi).
    /// </summary>
    [HttpGet("uygun")]
    public async Task<ActionResult<UygunHekimlerDto>> UygunHekimler(int hizmetId, DateOnly? tarih)
    {
        if (tarih is null) return GecersizIstek("tarih parametresi zorunludur (yyyy-MM-dd).");

        var hizmet = await context.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null) return Bulunamadi($"{hizmetId} numaralı hizmet bulunamadı.");

        var sonuc = await randevuServisi.UygunSaatlerAsync(hizmetId, tarih.Value);
        if (HataVarsa(sonuc) is { } hata) return hata;

        return new UygunHekimlerDto(hizmet.Id, hizmet.Ad, hizmet.SureDakika, tarih.Value,
            sonuc.Deger!.Select(h => new UygunHekimDto(h.VeterinerId, h.AdSoyad,
                h.Saatler.Select(s => s.ToString("HH:mm")).ToList())).ToList());
    }
}
