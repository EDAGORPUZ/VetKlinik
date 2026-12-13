using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Models.Entities;

/// <summary>
/// Kullanıcının yapay zekâ asistanına (MCP istemcisi) verdiği kişisel erişim anahtarı.
/// Anahtarın kendisi saklanmaz; yalnızca SHA-256 özeti tutulur. Anahtar oluşturulduğu anda
/// kullanıcıya bir kez gösterilir. MCP araçları bu anahtarın sahibi adına ve onun yetkileriyle çalışır.
/// </summary>
public class McpErisimAnahtari
{
    public int Id { get; set; }

    [Required]
    public string KullaniciId { get; set; } = string.Empty;
    public IdentityUser? Kullanici { get; set; }

    [Required(ErrorMessage = "Anahtar adı zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    [Display(Name = "Anahtar Adı")]
    public string Ad { get; set; } = string.Empty;

    /// <summary>Anahtarın SHA-256 özeti (onaltılık).</summary>
    [Required]
    [StringLength(64)]
    public string AnahtarOzeti { get; set; } = string.Empty;

    /// <summary>Anahtarın ilk birkaç karakteri; listede hangi anahtar olduğunu ayırt etmek için.</summary>
    [StringLength(12)]
    public string OnEk { get; set; } = string.Empty;

    [Display(Name = "Oluşturulma")]
    public DateTime OlusturulmaTarihi { get; set; } = DateTime.Now;

    [Display(Name = "Son Kullanım")]
    public DateTime? SonKullanimTarihi { get; set; }
}
