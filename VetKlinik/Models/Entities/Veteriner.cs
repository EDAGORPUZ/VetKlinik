using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Models.Entities;

/// <summary>Klinikte görev yapan veteriner hekim.</summary>
public class Veteriner
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla {1} karakter olabilir.")]
    public string Soyad { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(20)]
    public string? Telefon { get; set; }

    /// <summary>Hekimin sisteme giriş yaptığı Identity kullanıcısı (Veteriner rolü).</summary>
    public string? KullaniciId { get; set; }
    public IdentityUser? Kullanici { get; set; }

    [Display(Name = "Ad Soyad")]
    public string AdSoyad => $"{Ad} {Soyad}";

    public ICollection<Uzmanlik> Uzmanliklar { get; set; } = new List<Uzmanlik>();
    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();
    public ICollection<MusaitlikSaati> MusaitlikSaatleri { get; set; } = new List<MusaitlikSaati>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
