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
/// Randevular. Oturum gerekir. Üye kendi hayvanlarının, hekim kendi randevularını, Admin tümünü görür.
/// Tüm kurallar (müsaitlik, çakışma, yetki) RandevuServisi'ndedir; MVC sayfalarıyla aynı davranır.
/// </summary>
[Authorize]
[Route("api/randevular")]
public class RandevularApiController(
    ApplicationDbContext context,
    RandevuServisi randevuServisi,
    IslemYapanServisi islemYapanServisi) : ApiTemelController
{
    private IQueryable<Randevu> GorulebilenRandevular(IslemYapan yapan)
    {
        var sorgu = context.Randevular.AsNoTracking();
        if (yapan.Admin) return sorgu;
        if (yapan.VeterinerId is { } vetId) return sorgu.Where(r => r.VeterinerId == vetId);
        return sorgu.Where(r => r.EvcilHayvan!.SahipId == yapan.KullaniciId);
    }

    private static IQueryable<RandevuDto> DtoyaCevir(IQueryable<Randevu> sorgu) =>
        sorgu.Select(r => new RandevuDto(
            r.Id,
            r.BaslangicZamani,
            r.BaslangicZamani.AddMinutes(r.SureDakika),
            r.Durum,
            r.EvcilHayvanId,
            r.EvcilHayvan!.Ad,
            r.VeterinerId,
            r.Veteriner!.Ad + " " + r.Veteriner.Soyad,
            r.HizmetId,
            r.Hizmet!.Ad,
            r.SureDakika,
            r.Ucret,
            r.MuayeneNotu));

    /// <summary>
    /// GET /api/randevular?durum=Bekliyor&amp;baslangic=2026-12-01&amp;bitis=2026-12-31&amp;evcilHayvanId=3&amp;veterinerId=2
    /// Kullanıcının görebildiği randevular; duruma, tarih aralığına, hayvana ve hekime göre filtrelenir (LINQ).
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<RandevuDto>>> Listele(RandevuDurumu? durum, DateOnly? baslangic, DateOnly? bitis,
        int? evcilHayvanId, int? veterinerId)
    {
        if (baslangic > bitis) return GecersizIstek("baslangic, bitis tarihinden sonra olamaz.");

        var sorgu = GorulebilenRandevular(await islemYapanServisi.OlusturAsync(User));
        if (durum is not null) sorgu = sorgu.Where(r => r.Durum == durum);
        if (baslangic is { } b) sorgu = sorgu.Where(r => r.BaslangicZamani >= b.ToDateTime(TimeOnly.MinValue));
        if (bitis is { } s) sorgu = sorgu.Where(r => r.BaslangicZamani < s.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (evcilHayvanId is { } h) sorgu = sorgu.Where(r => r.EvcilHayvanId == h);
        if (veterinerId is { } v) sorgu = sorgu.Where(r => r.VeterinerId == v);

        return await DtoyaCevir(sorgu.OrderBy(r => r.BaslangicZamani)).ToListAsync();
    }

    /// <summary>GET /api/randevular/5 — başkasının randevusu için 404.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RandevuDto>> Getir(int id)
    {
        var randevu = await DtoyaCevir(GorulebilenRandevular(await islemYapanServisi.OlusturAsync(User))
            .Where(r => r.Id == id)).FirstOrDefaultAsync();
        return randevu is null ? Bulunamadi($"{id} numaralı randevu bulunamadı.") : randevu;
    }

    /// <summary>
    /// POST /api/randevular — yalnızca Üye. "Bekliyor" durumunda randevu oluşturur.
    /// Başarılıysa 201 Created ve Location başlığı; saat uygun değilse nedeniyle birlikte 400;
    /// hayvan/hekim/hizmet yoksa (veya hayvan kullanıcının değilse) 404.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roller.Uye)]
    public async Task<ActionResult<RandevuDto>> Olustur(RandevuOlusturDto istek)
    {
        var sonuc = await randevuServisi.OlusturAsync(
            new RandevuIstegi(istek.EvcilHayvanId, istek.HizmetId, istek.VeterinerId, istek.BaslangicZamani!.Value),
            await islemYapanServisi.OlusturAsync(User));
        if (HataVarsa(sonuc) is { } hata) return hata;

        var dto = await DtoyaCevir(context.Randevular.Where(r => r.Id == sonuc.Deger!.Id)).FirstAsync();
        return CreatedAtAction(nameof(Getir), new { id = dto.Id }, dto);
    }

    /// <summary>POST /api/randevular/5/iptal — hayvan sahibi veya Admin.</summary>
    [HttpPost("{id:int}/iptal")]
    public Task<ActionResult<RandevuDto>> IptalEt(int id) =>
        DurumIslemi(id, (rid, y) => randevuServisi.IptalEtAsync(rid, y));

    /// <summary>POST /api/randevular/5/onayla — randevunun hekimi veya Admin.</summary>
    [HttpPost("{id:int}/onayla")]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public Task<ActionResult<RandevuDto>> Onayla(int id) =>
        DurumIslemi(id, (rid, y) => randevuServisi.OnaylaAsync(rid, y));

    /// <summary>POST /api/randevular/5/reddet — randevunun hekimi veya Admin.</summary>
    [HttpPost("{id:int}/reddet")]
    [Authorize(Roles = Roller.Admin + "," + Roller.Veteriner)]
    public Task<ActionResult<RandevuDto>> Reddet(int id) =>
        DurumIslemi(id, (rid, y) => randevuServisi.ReddetAsync(rid, y));

    /// <summary>DELETE /api/randevular/5 — yalnızca Admin; başarılıysa 204 No Content.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Sil(int id)
    {
        var sonuc = await randevuServisi.SilAsync(id, await islemYapanServisi.OlusturAsync(User));
        if (HataVarsa(sonuc) is { } hata) return hata;
        return NoContent();
    }

    private async Task<ActionResult<RandevuDto>> DurumIslemi(int id, Func<int, IslemYapan, Task<IslemSonucu<Randevu>>> islem)
    {
        var sonuc = await islem(id, await islemYapanServisi.OlusturAsync(User));
        if (HataVarsa(sonuc) is { } hata) return hata;
        return await DtoyaCevir(context.Randevular.Where(r => r.Id == id)).FirstAsync();
    }
}
