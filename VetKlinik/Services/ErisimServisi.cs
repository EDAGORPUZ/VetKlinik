using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

/// <summary>
/// "Kim hangi kaydı görebilir / değiştirebilir?" kurallarının TEK yeri.
/// MVC sayfaları, REST API, MCP araçları ve RandevuServisi bu sınıfı kullanır; kural değişirse yalnızca burası değişir.
///
/// Kurallar:
/// - Admin her şeyi görür ve değiştirir.
/// - Veteriner tüm hayvanları ve aşı kayıtlarını görür (muayene için), randevulardan yalnızca kendisininkileri görür.
/// - Üye yalnızca kendi hayvanlarını, onların aşılarını ve randevularını görür.
/// - Hayvanı ve randevusunu yalnızca sahibi (veya Admin) değiştirir; randevuyu onaylama/reddetme/tamamlama
///   randevunun hekimine (veya Admin'e) aittir.
/// Yetkisi olmayan kayıtlar sorgudan hiç gelmez; böylece başkasının id'si yazıldığında "bulunamadı" (404) döner.
/// </summary>
public class ErisimServisi(ApplicationDbContext context)
{
    // ------------------------------------------------------------------ Sorgular (listeleme ve tek kayıt)

    /// <summary>Görülebilen evcil hayvanlar.</summary>
    public IQueryable<EvcilHayvan> GorulebilenHayvanlar(IslemYapan yapan) =>
        yapan.Admin || yapan.HekimRolunde
            ? context.EvcilHayvanlar
            : context.EvcilHayvanlar.Where(e => e.SahipId == yapan.KullaniciId);

    /// <summary>Değiştirilebilen (ve randevu alınabilen) evcil hayvanlar: sahibi veya Admin.</summary>
    public IQueryable<EvcilHayvan> DegistirilebilenHayvanlar(IslemYapan yapan) =>
        yapan.Admin
            ? context.EvcilHayvanlar
            : context.EvcilHayvanlar.Where(e => e.SahipId == yapan.KullaniciId);

    /// <summary>Görülebilen aşı kayıtları (hayvan görünürlüğüyle aynı kural).</summary>
    public IQueryable<AsiKaydi> GorulebilenAsiKayitlari(IslemYapan yapan) =>
        yapan.Admin || yapan.HekimRolunde
            ? context.AsiKayitlari
            : context.AsiKayitlari.Where(a => a.EvcilHayvan!.SahipId == yapan.KullaniciId);

    /// <summary>Görülebilen randevular: Admin hepsini, hekim kendisininkileri, üye kendi hayvanlarınınkileri.</summary>
    public IQueryable<Randevu> GorulebilenRandevular(IslemYapan yapan)
    {
        if (yapan.Admin) return context.Randevular;
        if (yapan.VeterinerId is { } vetId) return context.Randevular.Where(r => r.VeterinerId == vetId);
        if (yapan.HekimRolunde) return context.Randevular.Where(_ => false); // hekim kaydına bağlanmamış hekim hesabı
        return context.Randevular.Where(r => r.EvcilHayvan!.SahipId == yapan.KullaniciId);
    }

    /// <summary>Değiştirilebilen / iptal edilebilen randevular: hayvan sahibi veya Admin.</summary>
    public IQueryable<Randevu> DegistirilebilenRandevular(IslemYapan yapan) =>
        yapan.Admin
            ? context.Randevular
            : context.Randevular.Where(r => r.EvcilHayvan!.SahipId == yapan.KullaniciId);

    // ------------------------------------------------------------------ Tek kayıt üzerinde kontroller

    /// <summary>Hayvanı değiştirebilir mi? (sahibi veya Admin)</summary>
    public static bool HayvaniDegistirebilir(EvcilHayvan hayvan, IslemYapan yapan) =>
        yapan.Admin || hayvan.SahipId == yapan.KullaniciId;

    /// <summary>Randevuyu değiştirebilir / iptal edebilir mi? (hayvan sahibi veya Admin; EvcilHayvan yüklenmiş olmalı)</summary>
    public static bool RandevuyuDegistirebilir(Randevu randevu, IslemYapan yapan) =>
        yapan.Admin || randevu.EvcilHayvan!.SahipId == yapan.KullaniciId;

    /// <summary>Randevuyu onaylayabilir / reddedebilir / tamamlayabilir mi? (randevunun hekimi veya Admin)</summary>
    public static bool RandevuyuYonetebilir(Randevu randevu, IslemYapan yapan) =>
        yapan.Admin || (yapan.VeterinerId is { } id && randevu.VeterinerId == id);
}
