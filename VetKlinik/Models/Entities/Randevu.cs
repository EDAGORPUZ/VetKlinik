using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Entities;

/// <summary>
/// Evcil hayvan için bir hekimden alınan hizmet randevusu.
/// Süre ve ücret, randevu anındaki hizmet bilgisinden kopyalanır; böylece hizmetin
/// fiyatı sonradan değişse bile geçmiş randevular ve ciro raporu doğru kalır.
/// </summary>
public class Randevu
{
    public int Id { get; set; }

    [Display(Name = "Evcil Hayvan")]
    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    [Display(Name = "Veteriner")]
    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    [Display(Name = "Hizmet")]
    public int HizmetId { get; set; }
    public Hizmet? Hizmet { get; set; }

    [Display(Name = "Tarih / Saat")]
    [DataType(DataType.DateTime)]
    public DateTime BaslangicZamani { get; set; }

    [Range(5, 480)]
    [Display(Name = "Süre (dk)")]
    public int SureDakika { get; set; }

    [Range(0, 100000)]
    [DataType(DataType.Currency)]
    [Display(Name = "Ücret (TL)")]
    public decimal Ucret { get; set; }

    [Display(Name = "Durum")]
    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;

    [StringLength(2000, ErrorMessage = "Muayene notu en fazla {1} karakter olabilir.")]
    [Display(Name = "Muayene Notu")]
    [DataType(DataType.MultilineText)]
    public string? MuayeneNotu { get; set; }

    [Display(Name = "Oluşturulma Tarihi")]
    public DateTime OlusturulmaTarihi { get; set; } = DateTime.Now;

    public DateTime BitisZamani => BaslangicZamani.AddMinutes(SureDakika);
}
