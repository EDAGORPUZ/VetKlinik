using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Dto;

namespace VetKlinik.Controllers.Api;

/// <summary>Kliniğin hizmetleri. Herkese açık.</summary>
[Route("api/hizmetler")]
public class HizmetlerApiController(ApplicationDbContext context) : ApiTemelController
{
    /// <summary>
    /// GET /api/hizmetler?ara=muayene&amp;maksimumUcret=1000&amp;maksimumSure=45
    /// Ada göre arama, ücret ve süre üst sınırıyla filtreleme (LINQ).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<HizmetDto>>> Listele(string? ara, decimal? maksimumUcret, int? maksimumSure)
    {
        if (maksimumUcret < 0 || maksimumSure < 0) return GecersizIstek("Üst sınırlar negatif olamaz.");

        var sorgu = context.Hizmetler.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(ara)) sorgu = sorgu.Where(h => h.Ad.Contains(ara.Trim()));
        if (maksimumSure is { } sure) sorgu = sorgu.Where(h => h.SureDakika <= sure);
        // Ücret veritabanında double tutulduğu için karşılaştırma double üzerinden yapılır.
        if (maksimumUcret is { } ucret) sorgu = sorgu.Where(h => (double)h.Ucret <= (double)ucret);

        return await sorgu
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .ToListAsync();
    }

    /// <summary>GET /api/hizmetler/5</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<HizmetDto>> Getir(int id)
    {
        var hizmet = await context.Hizmetler.AsNoTracking()
            .Where(h => h.Id == id)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .FirstOrDefaultAsync();

        return hizmet is null ? Bulunamadi($"{id} numaralı hizmet bulunamadı.") : hizmet;
    }
}
