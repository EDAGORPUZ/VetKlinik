using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.Models.ViewModels;

/// <summary>Randevu alma / değiştirme formu. Asıl kontroller RandevuServisi'nde yapılır.</summary>
public class RandevuFormModel
{
    /// <summary>Düzenlemede randevunun id'si; yeni randevuda 0.</summary>
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçiniz.")]
    [Display(Name = "Evcil Hayvan")]
    public int EvcilHayvanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçiniz.")]
    [Display(Name = "Hizmet")]
    public int HizmetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçiniz.")]
    [Display(Name = "Veteriner")]
    public int VeterinerId { get; set; }

    [Required(ErrorMessage = "Tarih zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "Saat zorunludur.")]
    [DataType(DataType.Time)]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    // Seçenek listeleri
    public List<SelectListItem> HayvanSecenekleri { get; set; } = [];
    public List<SelectListItem> HizmetSecenekleri { get; set; } = [];

    /// <summary>Hekimler ve verdikleri hizmetler; hizmet seçilince hekim listesi tarayıcıda buna göre süzülür.</summary>
    public List<HekimSecenegi> HekimSecenekleri { get; set; } = [];

    /// <summary>Düzenlemede hayvan değiştirilemez; yalnızca adı gösterilir.</summary>
    public string? HayvanAdi { get; set; }
}

public record HekimSecenegi(int Id, string AdSoyad, IReadOnlyList<int> HizmetIdleri);
