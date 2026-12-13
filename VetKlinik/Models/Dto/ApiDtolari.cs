using System.ComponentModel.DataAnnotations;
using VetKlinik.Models.Entities;

namespace VetKlinik.Models.Dto;

// REST API entity yerine bu sınıfları döndürür. Böylece navigasyon döngüleri, Identity alanları
// (şifre özeti vb.) ve iç alanlar dışarı sızmaz; API'nin şekli veritabanından bağımsız kalır.

public record HizmetDto(int Id, string Ad, string? Aciklama, int SureDakika, decimal Ucret);

public record VeterinerDto(int Id, string AdSoyad, string? Telefon, IReadOnlyList<string> Uzmanliklar,
    IReadOnlyList<HizmetOzetDto> Hizmetler);

public record HizmetOzetDto(int Id, string Ad);

public record MusaitlikDto(string Gun, TimeOnly Baslangic, TimeOnly Bitis);

public record VeterinerDetayDto(int Id, string AdSoyad, string? Telefon, IReadOnlyList<string> Uzmanliklar,
    IReadOnlyList<HizmetOzetDto> Hizmetler, IReadOnlyList<MusaitlikDto> MusaitlikSaatleri);

public record UygunHekimDto(int VeterinerId, string AdSoyad, IReadOnlyList<string> Saatler);

public record UygunHekimlerDto(int HizmetId, string HizmetAdi, int SureDakika, DateOnly Tarih, IReadOnlyList<UygunHekimDto> Hekimler);

public record EvcilHayvanDto(int Id, string Ad, string Tur, string? Irk, DateOnly DogumTarihi, decimal Kilo, string? FotografYolu);

/// <param name="Durum">Yok, Yapildi (yeni dozu yapılmış), Gecikmis, Yaklasiyor, Ileride.</param>
public record AsiKaydiDto(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi, AsiDozDurumu Durum);

/// <summary>Bir hayvanın aşı geçmişi ile yaklaşan ve gecikmiş dozları.</summary>
public record AsiTakvimiDto(int EvcilHayvanId, string HayvanAdi, IReadOnlyList<AsiKaydiDto> Gecmis,
    IReadOnlyList<AsiKaydiDto> Yaklasan, IReadOnlyList<AsiKaydiDto> Gecikmis);

public record RandevuDto(
    int Id,
    DateTime BaslangicZamani,
    DateTime BitisZamani,
    RandevuDurumu Durum,
    int EvcilHayvanId,
    string EvcilHayvanAdi,
    int VeterinerId,
    string VeterinerAdSoyad,
    int HizmetId,
    string HizmetAdi,
    int SureDakika,
    decimal Ucret,
    string? MuayeneNotu);

/// <summary>POST /api/randevular gövdesi.</summary>
public class RandevuOlusturDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir evcil hayvan id'si giriniz.")]
    public int EvcilHayvanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir hizmet id'si giriniz.")]
    public int HizmetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir veteriner id'si giriniz.")]
    public int VeterinerId { get; set; }

    /// <summary>Örnek: "2026-12-21T10:00:00".</summary>
    [Required(ErrorMessage = "Başlangıç zamanı zorunludur.")]
    public DateTime? BaslangicZamani { get; set; }
}

public record HizmetRaporuDto(DateOnly Baslangic, DateOnly Bitis, IReadOnlyList<HizmetRaporSatiriDto> Hizmetler,
    int ToplamRandevu, int ToplamTamamlanan, decimal ToplamCiro);

public record HizmetRaporSatiriDto(int HizmetId, string HizmetAdi, int RandevuSayisi, int TamamlananSayisi, decimal Ciro);
