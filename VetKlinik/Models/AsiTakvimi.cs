using VetKlinik.Models.Dto;
using VetKlinik.Models.Entities;

namespace VetKlinik.Models;

public enum AsiDozDurumu
{
    /// <summary>Tekrar dozu yok.</summary>
    Yok,
    /// <summary>Aynı aşının daha yeni bir dozu yapılmış; bu kaydın sonraki doz tarihi artık geçerli değil.</summary>
    Yapildi,
    Gecikmis,
    Yaklasiyor,
    Ileride
}

/// <summary>Aşı kayıtlarının takvim durumunu hesaplayan yardımcı metotlar (liste ve detay sayfaları ortak kullanır).</summary>
public static class AsiTakvimi
{
    public const int YaklasanGunSayisi = 30;

    /// <summary>
    /// Aynı hayvan ve aşı adı için daha yeni bir kaydı bulunan (yani sonraki dozu yapılmış) kayıtların id'leri.
    /// Verilen liste o hayvanların tüm kayıtlarını içermelidir.
    /// </summary>
    public static HashSet<int> YenisiYapilanlar(IEnumerable<AsiKaydi> kayitlar) =>
        kayitlar
            .GroupBy(a => (a.EvcilHayvanId, a.AsiAdi))
            .SelectMany(g => g.OrderByDescending(a => a.YapildigiTarih).ThenByDescending(a => a.Id).Skip(1))
            .Select(a => a.Id)
            .ToHashSet();

    /// <summary>
    /// Aynı kuralın veritabanı sorgusu hâli: her hayvan ve aşı adı için yalnızca en son yapılan doz.
    /// Aşı Takvimi sayfası ve admin panelindeki sayaç bunu kullanır.
    /// </summary>
    public static IQueryable<AsiKaydi> SonDozlar(IQueryable<AsiKaydi> kayitlar, IQueryable<AsiKaydi> tumKayitlar) =>
        kayitlar.Where(a => !tumKayitlar.Any(b =>
            b.EvcilHayvanId == a.EvcilHayvanId &&
            b.AsiAdi == a.AsiAdi &&
            (b.YapildigiTarih > a.YapildigiTarih || (b.YapildigiTarih == a.YapildigiTarih && b.Id > a.Id))));

    /// <summary>Sonraki doz tarihi geçmiş kayıtlar.</summary>
    public static IQueryable<AsiKaydi> Gecikenler(IQueryable<AsiKaydi> kayitlar, IQueryable<AsiKaydi> tumKayitlar, DateOnly bugun) =>
        SonDozlar(kayitlar, tumKayitlar).Where(a => a.SonrakiDozTarihi < bugun);

    /// <summary>Sonraki dozu önümüzdeki <see cref="YaklasanGunSayisi"/> gün içinde olan kayıtlar.</summary>
    public static IQueryable<AsiKaydi> Yaklasanlar(IQueryable<AsiKaydi> kayitlar, IQueryable<AsiKaydi> tumKayitlar, DateOnly bugun)
    {
        var sinir = bugun.AddDays(YaklasanGunSayisi);
        return SonDozlar(kayitlar, tumKayitlar).Where(a => a.SonrakiDozTarihi >= bugun && a.SonrakiDozTarihi <= sinir);
    }

    public static AsiDozDurumu Durum(AsiKaydi kayit, DateOnly bugun, bool yenisiYapildi)
    {
        if (kayit.SonrakiDozTarihi is not { } sonraki) return AsiDozDurumu.Yok;
        if (yenisiYapildi) return AsiDozDurumu.Yapildi;
        if (sonraki < bugun) return AsiDozDurumu.Gecikmis;
        if (sonraki <= bugun.AddDays(YaklasanGunSayisi)) return AsiDozDurumu.Yaklasiyor;
        return AsiDozDurumu.Ileride;
    }

    /// <summary>
    /// Bir hayvanın aşı geçmişi, yaklaşan (30 gün) ve gecikmiş dozları. REST API ve MCP aracı aynı sonucu döndürür.
    /// Hayvanın AsiKayitlari yüklenmiş olmalıdır.
    /// </summary>
    public static AsiTakvimiDto DtoOlustur(EvcilHayvan hayvan)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var yenisiYapilanlar = YenisiYapilanlar(hayvan.AsiKayitlari);

        var kayitlar = hayvan.AsiKayitlari
            .OrderByDescending(a => a.YapildigiTarih).ThenBy(a => a.AsiAdi)
            .Select(a => new AsiKaydiDto(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi,
                Durum(a, bugun, yenisiYapilanlar.Contains(a.Id))))
            .ToList();

        return new AsiTakvimiDto(
            hayvan.Id,
            hayvan.Ad,
            kayitlar,
            kayitlar.Where(a => a.Durum == AsiDozDurumu.Yaklasiyor).OrderBy(a => a.SonrakiDozTarihi).ToList(),
            kayitlar.Where(a => a.Durum == AsiDozDurumu.Gecikmis).OrderBy(a => a.SonrakiDozTarihi).ToList());
    }
}
