using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Entities;

/// <summary>
/// Kliniğin haftanın bir günündeki çalışma saatleri. Her gün için tek kayıt vardır (7 kayıt).
/// Hekim müsaitlik saatleri ve randevular bu aralığın dışına taşamaz.
/// </summary>
public class CalismaSaati : IValidatableObject
{
    public int Id { get; set; }

    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Açık")]
    public bool Acik { get; set; }

    [Display(Name = "Açılış Saati")]
    [DataType(DataType.Time)]
    public TimeOnly AcilisSaati { get; set; }

    [Display(Name = "Kapanış Saati")]
    [DataType(DataType.Time)]
    public TimeOnly KapanisSaati { get; set; }

    /// <summary>Verilen aralık bu günün çalışma saatlerinin içinde mi?</summary>
    public bool Kapsar(TimeOnly baslangic, TimeOnly bitis) =>
        Acik && AcilisSaati <= baslangic && bitis <= KapanisSaati;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Acik && KapanisSaati <= AcilisSaati)
        {
            yield return new ValidationResult(
                "Kapanış saati açılış saatinden sonra olmalıdır.",
                [nameof(KapanisSaati)]);
        }
    }
}
