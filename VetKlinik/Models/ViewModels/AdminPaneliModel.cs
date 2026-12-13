using VetKlinik.Models.Entities;

namespace VetKlinik.Models.ViewModels;

/// <summary>Admin panelinin özet sayıları, rapor tablosu ve günün randevuları.</summary>
public class AdminPaneliModel
{
    public int UyeSayisi { get; set; }
    public int VeterinerSayisi { get; set; }
    public int HayvanSayisi { get; set; }
    public int BugunkuRandevuSayisi { get; set; }
    public int OnayBekleyenSayisi { get; set; }
    public int GecikmisAsiSayisi { get; set; }

    /// <summary>Rapor aralığı (iki uç dahil).</summary>
    public DateOnly RaporBaslangic { get; set; }
    public DateOnly RaporBitis { get; set; }

    public List<HizmetRaporSatiri> HizmetRaporu { get; set; } = [];
    public decimal ToplamCiro => HizmetRaporu.Sum(s => s.Ciro);
    public int ToplamTamamlanan => HizmetRaporu.Sum(s => s.Tamamlanan);

    public List<Randevu> BugunkuRandevular { get; set; } = [];
}

/// <param name="Randevu">Aralıktaki geçerli randevular (reddedilen ve iptal edilenler hariç).</param>
/// <param name="Tamamlanan">Tamamlanan randevular; ciro yalnızca bunlardan hesaplanır.</param>
public record HizmetRaporSatiri(int HizmetId, string HizmetAdi, int Randevu, int Tamamlanan, decimal Ciro);

/// <summary>Kullanıcı listesindeki bir satır.</summary>
public record KullaniciSatiri(string Id, string Eposta, IReadOnlyList<string> Roller, int HayvanSayisi, string? HekimAdi);
