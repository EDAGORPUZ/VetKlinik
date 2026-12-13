using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Models;
using VetKlinik.Models.Dto;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>Raporlar. Yalnızca Admin.</summary>
[Authorize(Roles = Roller.Admin)]
[Route("api/raporlar")]
public class RaporlarApiController(RaporServisi raporServisi) : ApiTemelController
{
    /// <summary>
    /// GET /api/raporlar/hizmetler?baslangic=2026-12-01&amp;bitis=2026-12-31
    /// Hizmet türüne göre randevu sayısı ve ciro. Tarih verilmezse bu ay. Admin panelindeki raporla aynı sorgu.
    /// </summary>
    [HttpGet("hizmetler")]
    public async Task<ActionResult<HizmetRaporuDto>> HizmetRaporu(DateOnly? baslangic, DateOnly? bitis)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var ilk = baslangic ?? new DateOnly(bugun.Year, bugun.Month, 1);
        var son = bitis ?? ilk.AddMonths(1).AddDays(-1);
        if (son < ilk) return GecersizIstek("bitis, baslangic tarihinden önce olamaz.");
        if (son.DayNumber - ilk.DayNumber > 366) return GecersizIstek("Rapor aralığı en fazla bir yıl olabilir.");

        var satirlar = await raporServisi.HizmetRaporuAsync(ilk, son);
        return new HizmetRaporuDto(
            ilk,
            son,
            satirlar.Select(s => new HizmetRaporSatiriDto(s.HizmetId, s.HizmetAdi, s.Randevu, s.Tamamlanan, s.Ciro)).ToList(),
            satirlar.Sum(s => s.Randevu),
            satirlar.Sum(s => s.Tamamlanan),
            satirlar.Sum(s => s.Ciro));
    }
}
