using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Entities;

/// <summary>Veteriner hekimlerin uzmanlık alanları (küçük hayvan, egzotik hayvan, cerrahi vb.).</summary>
public class Uzmanlik
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Uzmanlık adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Uzmanlık adı en fazla {1} karakter olabilir.")]
    [Display(Name = "Uzmanlık Alanı")]
    public string Ad { get; set; } = string.Empty;

    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
}
