using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Dto;
using VetKlinik.Models.Entities;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>
/// Evcil hayvanlar ve aşı takvimi. Oturum gerekir. Üye yalnızca kendi hayvanlarını görür;
/// başkasının hayvanının id'si verilirse 404 döner. Hekim ve Admin tüm hayvanları görür.
/// </summary>
[Authorize]
[Route("api/evcil-hayvanlar")]
public class EvcilHayvanlarApiController(ApplicationDbContext context, IslemYapanServisi islemYapanServisi) : ApiTemelController
{
    private async Task<IQueryable<EvcilHayvan>> GorulebilenHayvanlar()
    {
        var yapan = await islemYapanServisi.OlusturAsync(User);
        return yapan.Admin || User.IsInRole(Roller.Veteriner)
            ? context.EvcilHayvanlar.AsNoTracking()
            : context.EvcilHayvanlar.AsNoTracking().Where(e => e.SahipId == yapan.KullaniciId);
    }

    /// <summary>GET /api/evcil-hayvanlar?tur=kedi&amp;ara=pati</summary>
    [HttpGet]
    public async Task<ActionResult<List<EvcilHayvanDto>>> Listele(string? tur, string? ara)
    {
        var sorgu = await GorulebilenHayvanlar();
        if (!string.IsNullOrWhiteSpace(tur)) sorgu = sorgu.Where(e => e.Tur.ToLower() == tur.Trim().ToLower());
        if (!string.IsNullOrWhiteSpace(ara)) sorgu = sorgu.Where(e => e.Ad.ToLower().Contains(ara.Trim().ToLower()));

        return await sorgu
            .OrderBy(e => e.Ad)
            .Select(e => new EvcilHayvanDto(e.Id, e.Ad, e.Tur, e.Irk, e.DogumTarihi, e.Kilo, e.FotografYolu))
            .ToListAsync();
    }

    /// <summary>GET /api/evcil-hayvanlar/5</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<EvcilHayvanDto>> Getir(int id)
    {
        var hayvan = await (await GorulebilenHayvanlar())
            .Where(e => e.Id == id)
            .Select(e => new EvcilHayvanDto(e.Id, e.Ad, e.Tur, e.Irk, e.DogumTarihi, e.Kilo, e.FotografYolu))
            .FirstOrDefaultAsync();

        return hayvan is null ? Bulunamadi($"{id} numaralı evcil hayvan bulunamadı.") : hayvan;
    }

    /// <summary>
    /// GET /api/evcil-hayvanlar/5/asilar
    /// Aşı geçmişi (en yeni önce), önümüzdeki 30 gün içindeki dozlar ve gecikmiş dozlar.
    /// Aynı aşının yeni dozu yapılmışsa eski kaydın sonraki doz tarihi takip edilmez.
    /// </summary>
    [HttpGet("{id:int}/asilar")]
    public async Task<ActionResult<AsiTakvimiDto>> AsiTakvimi(int id)
    {
        var hayvan = await (await GorulebilenHayvanlar())
            .Include(e => e.AsiKayitlari)
            .FirstOrDefaultAsync(e => e.Id == id);
        if (hayvan is null) return Bulunamadi($"{id} numaralı evcil hayvan bulunamadı.");

        return AsiTakvimiOlustur(hayvan);
    }

    /// <summary>Aşı takvimi DTO'su; MCP aracı da aynı sonucu döndürsün diye ayrı tutuldu.</summary>
    public static AsiTakvimiDto AsiTakvimiOlustur(EvcilHayvan hayvan)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var yenisiYapilanlar = Models.AsiTakvimi.YenisiYapilanlar(hayvan.AsiKayitlari);

        var kayitlar = hayvan.AsiKayitlari
            .OrderByDescending(a => a.YapildigiTarih).ThenBy(a => a.AsiAdi)
            .Select(a => new AsiKaydiDto(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi,
                Models.AsiTakvimi.Durum(a, bugun, yenisiYapilanlar.Contains(a.Id))))
            .ToList();

        return new AsiTakvimiDto(
            hayvan.Id,
            hayvan.Ad,
            kayitlar,
            kayitlar.Where(a => a.Durum == AsiDozDurumu.Yaklasiyor).OrderBy(a => a.SonrakiDozTarihi).ToList(),
            kayitlar.Where(a => a.Durum == AsiDozDurumu.Gecikmis).OrderBy(a => a.SonrakiDozTarihi).ToList());
    }
}
