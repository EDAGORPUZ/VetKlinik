using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Models.Entities;

/// <summary>Bir hayvan sahibine (Üye) ait evcil hayvan.</summary>
public class EvcilHayvan
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hayvanın adı zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(50, ErrorMessage = "Tür en fazla {1} karakter olabilir.")]
    [Display(Name = "Tür")]
    public string Tur { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Irk en fazla {1} karakter olabilir.")]
    [Display(Name = "Irk")]
    public string? Irk { get; set; }

    [Display(Name = "Doğum Tarihi")]
    [DataType(DataType.Date)]
    public DateOnly DogumTarihi { get; set; }

    [Range(0.01, 500, ErrorMessage = "Kilo {1} ile {2} kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal Kilo { get; set; }

    [StringLength(260)]
    [Display(Name = "Fotoğraf")]
    public string? FotografYolu { get; set; }

    /// <summary>Hayvanın sahibi olan Identity kullanıcısı; yetki kontrolleri bu alana göre yapılır.</summary>
    [Required]
    public string SahipId { get; set; } = string.Empty;
    public IdentityUser? Sahip { get; set; }

    public ICollection<AsiKaydi> AsiKayitlari { get; set; } = new List<AsiKaydi>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
