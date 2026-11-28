using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Entities;

/// <summary>Evcil hayvana yapılan bir aşı ve varsa sonraki doz tarihi.</summary>
public class AsiKaydi : IValidatableObject
{
    public int Id { get; set; }

    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Aşı adı en fazla {1} karakter olabilir.")]
    [Display(Name = "Aşı Adı")]
    public string AsiAdi { get; set; } = string.Empty;

    [Display(Name = "Yapıldığı Tarih")]
    [DataType(DataType.Date)]
    public DateOnly YapildigiTarih { get; set; }

    [Display(Name = "Sonraki Doz Tarihi")]
    [DataType(DataType.Date)]
    public DateOnly? SonrakiDozTarihi { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SonrakiDozTarihi is { } sonraki && sonraki <= YapildigiTarih)
        {
            yield return new ValidationResult(
                "Sonraki doz tarihi, aşının yapıldığı tarihten sonra olmalıdır.",
                [nameof(SonrakiDozTarihi)]);
        }
    }
}
