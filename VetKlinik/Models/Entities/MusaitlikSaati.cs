using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Entities;

/// <summary>Hekimin haftanın belirli bir gününde randevu kabul ettiği saat aralığı.</summary>
public class MusaitlikSaati : IValidatableObject
{
    public int Id { get; set; }

    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Başlangıç Saati")]
    [DataType(DataType.Time)]
    public TimeOnly BaslangicSaati { get; set; }

    [Display(Name = "Bitiş Saati")]
    [DataType(DataType.Time)]
    public TimeOnly BitisSaati { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BitisSaati <= BaslangicSaati)
        {
            yield return new ValidationResult(
                "Bitiş saati başlangıç saatinden sonra olmalıdır.",
                [nameof(BitisSaati)]);
        }
    }
}
