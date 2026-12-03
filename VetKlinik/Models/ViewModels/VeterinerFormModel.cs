using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.Models.ViewModels;

/// <summary>
/// Veteriner ekleme/düzenleme formu. Hekimin kendi bilgilerinin yanında seçilen uzmanlıkları,
/// verebildiği hizmetleri ve isteğe bağlı olarak giriş hesabını (e-posta + şifre) taşır.
/// </summary>
public class VeterinerFormModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla {1} karakter olabilir.")]
    public string Soyad { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(20, ErrorMessage = "Telefon en fazla {1} karakter olabilir.")]
    public string? Telefon { get; set; }

    [Display(Name = "Uzmanlık Alanları")]
    public List<int> SeciliUzmanlikIdleri { get; set; } = [];

    [Display(Name = "Verebildiği Hizmetler")]
    public List<int> SeciliHizmetIdleri { get; set; } = [];

    // Giriş hesabı: boş bırakılırsa hekim sisteme giriş yapamaz, sadece randevu alınabilir.
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "Giriş E-postası")]
    public string? Eposta { get; set; }

    [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az {2} karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string? Sifre { get; set; }

    /// <summary>Düzenlemede hekime bağlı hesap varsa e-postası (yalnızca gösterim için).</summary>
    public string? MevcutHesapEposta { get; set; }

    // Formdaki onay kutuları için seçenek listeleri
    public List<SelectListItem> UzmanlikSecenekleri { get; set; } = [];
    public List<SelectListItem> HizmetSecenekleri { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(Eposta) && string.IsNullOrWhiteSpace(Sifre))
        {
            yield return new ValidationResult("Giriş hesabı için şifre de girilmelidir.", [nameof(Sifre)]);
        }
        if (string.IsNullOrWhiteSpace(Eposta) && !string.IsNullOrWhiteSpace(Sifre))
        {
            yield return new ValidationResult("Şifre girildiyse e-posta da girilmelidir.", [nameof(Eposta)]);
        }
    }
}
