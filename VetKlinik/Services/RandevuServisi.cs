using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

/// <summary>İşlemi yapan kullanıcı. MVC, REST API ve MCP kendi oturum bilgisinden bunu oluşturur.</summary>
/// <param name="KullaniciId">Identity kullanıcı id'si.</param>
/// <param name="Admin">Admin rolünde mi?</param>
/// <param name="VeterinerId">Kullanıcı bir hekim hesabıysa o hekimin id'si.</param>
/// <param name="HekimRolunde">Veteriner rolünde mi? (hekim kaydına bağlı olmasa bile)</param>
public record IslemYapan(string KullaniciId, bool Admin, int? VeterinerId, bool HekimRolunde = false);

public record RandevuIstegi(int EvcilHayvanId, int HizmetId, int VeterinerId, DateTime BaslangicZamani);

/// <summary>Servis işlemlerinin sonucu. Başarısızsa Hata kullanıcıya gösterilecek nedeni içerir.</summary>
public record IslemSonucu<T>(T? Deger, string? Hata, bool Bulunamadi = false)
{
    public bool Basarili => Hata is null && !Bulunamadi;

    public static IslemSonucu<T> Tamam(T deger) => new(deger, null);
    public static IslemSonucu<T> Hatali(string hata) => new(default, hata);
    public static IslemSonucu<T> Yok(string hata = "Kayıt bulunamadı.") => new(default, hata, Bulunamadi: true);
}

public record UygunHekim(int VeterinerId, string AdSoyad, IReadOnlyList<TimeOnly> Saatler);

/// <summary>
/// Randevu iş kuralları tek yerde: MVC sayfaları, REST API ve MCP araçları yalnızca bu servisi çağırır.
/// Kurallar:
/// - Randevu ileri bir tarihte ve en fazla <see cref="IleriGunSiniri"/> gün sonrası için alınabilir.
/// - Hekim seçilen hizmeti veriyor olmalı.
/// - Randevunun tamamı (başlangıç + hizmet süresi) kliniğin çalışma saatleri ve hekimin
///   o günkü müsaitlik aralıklarından birinin içinde kalmalı.
/// - Hekimin ve hayvanın aktif (Bekliyor / Onaylandı) randevularıyla çakışmamalı.
/// - Randevu "Bekliyor" durumunda oluşur; süre ve ücret hizmetten kopyalanır.
/// </summary>
public class RandevuServisi(ApplicationDbContext context, ErisimServisi erisim)
{
    public const int IleriGunSiniri = 90;

    /// <summary>Uygun saatler listelenirken kullanılan aralık (dakika).</summary>
    public const int SaatAraligiDakika = 15;

    /// <summary>Çakışma hesabına giren durumlar. Reddedilen ve iptal edilen randevular saati boşaltır.</summary>
    private static readonly RandevuDurumu[] AktifDurumlar = [RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi];

    /// <summary>
    /// Kontrol ile kayıt arasında başka bir istek aynı saati alamasın diye randevu oluşturma işlemleri sıraya alınır.
    /// (Uygulama tek sunucuda çalıştığı için bu kilit yeterlidir.)
    /// </summary>
    private static readonly SemaphoreSlim OlusturmaKilidi = new(1, 1);

    // ------------------------------------------------------------------ Oluşturma

    public async Task<IslemSonucu<Randevu>> OlusturAsync(RandevuIstegi istek, IslemYapan yapan)
    {
        // Hayvan yalnızca sahibi (veya Admin) tarafından randevuya eklenebilir.
        // Başkasının hayvanı "bulunamadı" olarak döner; kaydın varlığı belli edilmez.
        var hayvan = await erisim.DegistirilebilenHayvanlar(yapan).AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == istek.EvcilHayvanId);
        if (hayvan is null) return IslemSonucu<Randevu>.Yok("Evcil hayvan bulunamadı.");

        var hizmet = await context.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == istek.HizmetId);
        if (hizmet is null) return IslemSonucu<Randevu>.Yok("Hizmet bulunamadı.");

        var veteriner = await context.Veterinerler.AsNoTracking()
            .Include(v => v.Hizmetler)
            .FirstOrDefaultAsync(v => v.Id == istek.VeterinerId);
        if (veteriner is null) return IslemSonucu<Randevu>.Yok("Veteriner bulunamadı.");

        if (veteriner.Hizmetler.All(h => h.Id != hizmet.Id))
            return IslemSonucu<Randevu>.Hatali($"{veteriner.AdSoyad} \"{hizmet.Ad}\" hizmetini vermiyor.");

        var baslangic = DakikayaYuvarla(istek.BaslangicZamani);

        await OlusturmaKilidi.WaitAsync();
        try
        {
            var hata = await UygunlukHatasi(veteriner, hizmet.SureDakika, baslangic, hayvan.Id);
            if (hata is not null) return IslemSonucu<Randevu>.Hatali(hata);

            var randevu = new Randevu
            {
                EvcilHayvanId = hayvan.Id,
                VeterinerId = veteriner.Id,
                HizmetId = hizmet.Id,
                BaslangicZamani = baslangic,
                SureDakika = hizmet.SureDakika,
                Ucret = hizmet.Ucret,
                Durum = RandevuDurumu.Bekliyor,
                OlusturulmaTarihi = DateTime.Now
            };
            context.Randevular.Add(randevu);
            await context.SaveChangesAsync();
            return IslemSonucu<Randevu>.Tamam(randevu);
        }
        finally
        {
            OlusturmaKilidi.Release();
        }
    }

    /// <summary>
    /// Bekleyen randevunun hekimini, hizmetini veya saatini değiştirir (hayvan değişmez).
    /// Hayvan sahibi veya Admin yapabilir; aynı kurallar yeniden kontrol edilir, randevunun kendisi çakışma sayılmaz.
    /// Hizmet değişirse süre ve ücret yeni hizmetten kopyalanır.
    /// </summary>
    public async Task<IslemSonucu<Randevu>> GuncelleAsync(int randevuId, RandevuIstegi istek, IslemYapan yapan)
    {
        var randevu = await context.Randevular
            .Include(r => r.EvcilHayvan)
            .FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu is null || !SahipVeyaAdmin(randevu, yapan)) return IslemSonucu<Randevu>.Yok("Randevu bulunamadı.");

        if (randevu.Durum != RandevuDurumu.Bekliyor)
            return IslemSonucu<Randevu>.Hatali($"Yalnızca bekleyen randevular değiştirilebilir; bu randevu \"{DurumAdi(randevu.Durum)}\".");
        if (randevu.BaslangicZamani <= DateTime.Now)
            return IslemSonucu<Randevu>.Hatali("Başlamış veya geçmiş bir randevu değiştirilemez.");

        var hizmet = await context.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == istek.HizmetId);
        if (hizmet is null) return IslemSonucu<Randevu>.Yok("Hizmet bulunamadı.");

        var veteriner = await context.Veterinerler.AsNoTracking()
            .Include(v => v.Hizmetler)
            .FirstOrDefaultAsync(v => v.Id == istek.VeterinerId);
        if (veteriner is null) return IslemSonucu<Randevu>.Yok("Veteriner bulunamadı.");

        if (veteriner.Hizmetler.All(h => h.Id != hizmet.Id))
            return IslemSonucu<Randevu>.Hatali($"{veteriner.AdSoyad} \"{hizmet.Ad}\" hizmetini vermiyor.");

        var baslangic = DakikayaYuvarla(istek.BaslangicZamani);

        await OlusturmaKilidi.WaitAsync();
        try
        {
            var hata = await UygunlukHatasi(veteriner, hizmet.SureDakika, baslangic, randevu.EvcilHayvanId, haricRandevuId: randevu.Id);
            if (hata is not null) return IslemSonucu<Randevu>.Hatali(hata);

            randevu.VeterinerId = veteriner.Id;
            randevu.HizmetId = hizmet.Id;
            randevu.BaslangicZamani = baslangic;
            randevu.SureDakika = hizmet.SureDakika;
            randevu.Ucret = hizmet.Ucret;
            await context.SaveChangesAsync();
            return IslemSonucu<Randevu>.Tamam(randevu);
        }
        finally
        {
            OlusturmaKilidi.Release();
        }
    }

    /// <summary>Randevuyu kalıcı olarak siler. Yalnızca Admin (hayvan sahibi silmez, iptal eder).</summary>
    public async Task<IslemSonucu<Randevu>> SilAsync(int randevuId, IslemYapan yapan)
    {
        if (!yapan.Admin) return IslemSonucu<Randevu>.Yok("Randevu bulunamadı.");

        var randevu = await context.Randevular.FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu is null) return IslemSonucu<Randevu>.Yok("Randevu bulunamadı.");

        context.Randevular.Remove(randevu);
        await context.SaveChangesAsync();
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    private static DateTime DakikayaYuvarla(DateTime t) => new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0);

    /// <summary>
    /// Randevunun alınabilir olup olmadığını kontrol eder. Uygunsa null, değilse nedenini döner.
    /// Nedenler kullanıcıya (ve MCP üzerinden yapay zekâ asistanına) gösterilecek şekilde yazılmıştır.
    /// </summary>
    private async Task<string?> UygunlukHatasi(Veteriner veteriner, int sureDakika, DateTime baslangic, int? evcilHayvanId,
        int? haricRandevuId = null)
    {
        var bitis = baslangic.AddMinutes(sureDakika);
        var simdi = DateTime.Now;

        if (baslangic <= simdi)
            return "Geçmiş bir saate randevu alınamaz.";
        if (baslangic.Date > simdi.Date.AddDays(IleriGunSiniri))
            return $"En fazla {IleriGunSiniri} gün sonrası için randevu alınabilir.";
        if (bitis.Date != baslangic.Date)
            return "Randevu gece yarısını geçemez.";

        var gun = baslangic.DayOfWeek;
        var gunAdi = GunAdi(gun);
        var bas = TimeOnly.FromDateTime(baslangic);
        var bit = TimeOnly.FromDateTime(bitis);

        var calisma = await context.CalismaSaatleri.AsNoTracking().FirstOrDefaultAsync(c => c.Gun == gun);
        if (calisma is null || !calisma.Acik)
            return $"Klinik {gunAdi} günleri kapalı.";
        if (!calisma.Kapsar(bas, bit))
            return $"Klinik {gunAdi} günleri {calisma.AcilisSaati:HH\\:mm}-{calisma.KapanisSaati:HH\\:mm} arasında açık; " +
                   $"{bas:HH\\:mm}-{bit:HH\\:mm} randevusu bu aralığa sığmıyor.";

        var musaitlikler = await context.MusaitlikSaatleri.AsNoTracking()
            .Where(m => m.VeterinerId == veteriner.Id && m.Gun == gun)
            .OrderBy(m => m.BaslangicSaati)
            .ToListAsync();
        if (musaitlikler.Count == 0)
            return $"{veteriner.AdSoyad} {gunAdi} günleri çalışmıyor.";
        if (!musaitlikler.Any(m => m.BaslangicSaati <= bas && bit <= m.BitisSaati))
            return $"{veteriner.AdSoyad} {gunAdi} günleri yalnızca şu saatlerde müsait: " +
                   string.Join(", ", musaitlikler.Select(m => $"{m.BaslangicSaati:HH\\:mm}-{m.BitisSaati:HH\\:mm}")) +
                   $". {bas:HH\\:mm}-{bit:HH\\:mm} randevusu (hizmet süresi {sureDakika} dk) bu aralıklara sığmıyor.";

        // Çakışma: [b1, s1) ile [b2, s2) çakışır <=> b1 < s2 && b2 < s1. Hizmet süresi bitiş zamanına dahildir.
        var gunlukRandevular = await AktifRandevular(baslangic.Date)
            .Where(r => r.VeterinerId == veteriner.Id || (evcilHayvanId != null && r.EvcilHayvanId == evcilHayvanId))
            .Where(r => haricRandevuId == null || r.Id != haricRandevuId)
            .ToListAsync();

        var hekimCakismasi = gunlukRandevular.FirstOrDefault(r =>
            r.VeterinerId == veteriner.Id && r.BaslangicZamani < bitis && baslangic < r.BitisZamani);
        if (hekimCakismasi is not null)
            return $"{veteriner.AdSoyad} bu saatte dolu: {hekimCakismasi.BaslangicZamani:HH\\:mm}-{hekimCakismasi.BitisZamani:HH\\:mm} " +
                   $"arasında başka bir randevusu var. Randevu {bas:HH\\:mm}-{bit:HH\\:mm} olacağı için çakışıyor.";

        var hayvanCakismasi = gunlukRandevular.FirstOrDefault(r =>
            r.EvcilHayvanId == evcilHayvanId && r.BaslangicZamani < bitis && baslangic < r.BitisZamani);
        if (hayvanCakismasi is not null)
            return $"Bu hayvanın {hayvanCakismasi.BaslangicZamani:HH\\:mm}-{hayvanCakismasi.BitisZamani:HH\\:mm} " +
                   "arasında başka bir randevusu var.";

        return null;
    }

    /// <summary>Verilen güne ait, saati dolu sayılan randevular.</summary>
    private IQueryable<Randevu> AktifRandevular(DateTime gun) =>
        context.Randevular.AsNoTracking()
            .Where(r => AktifDurumlar.Contains(r.Durum) &&
                        r.BaslangicZamani >= gun && r.BaslangicZamani < gun.AddDays(1));

    // ------------------------------------------------------------------ Uygun saatler

    /// <summary>
    /// Seçilen hizmeti veren hekimlerin verilen tarihteki boş başlangıç saatleri
    /// (<see cref="SaatAraligiDakika"/> dakikalık adımlarla). İsteğe bağlı olarak tek hekime daraltılabilir.
    /// Randevu düzenlenirken o randevunun kendisi <paramref name="haricRandevuId"/> ile hesaptan çıkarılır.
    /// </summary>
    public async Task<IslemSonucu<List<UygunHekim>>> UygunSaatlerAsync(int hizmetId, DateOnly tarih, int? veterinerId = null,
        int? haricRandevuId = null)
    {
        var hizmet = await context.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null) return IslemSonucu<List<UygunHekim>>.Yok("Hizmet bulunamadı.");

        var gunBaslangici = tarih.ToDateTime(TimeOnly.MinValue);
        var simdi = DateTime.Now;
        if (tarih < DateOnly.FromDateTime(simdi))
            return IslemSonucu<List<UygunHekim>>.Hatali("Geçmiş bir tarih için uygun saat aranamaz.");
        if (gunBaslangici > simdi.Date.AddDays(IleriGunSiniri))
            return IslemSonucu<List<UygunHekim>>.Hatali($"En fazla {IleriGunSiniri} gün sonrası için randevu alınabilir.");

        var sonuc = new List<UygunHekim>();
        var calisma = await context.CalismaSaatleri.AsNoTracking().FirstOrDefaultAsync(c => c.Gun == tarih.DayOfWeek);
        if (calisma is null || !calisma.Acik) return IslemSonucu<List<UygunHekim>>.Tamam(sonuc);

        var hekimler = await context.Veterinerler.AsNoTracking()
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
            .Where(v => veterinerId == null || v.Id == veterinerId)
            .Include(v => v.MusaitlikSaatleri.Where(m => m.Gun == tarih.DayOfWeek))
            .OrderBy(v => v.Ad).ThenBy(v => v.Soyad)
            .ToListAsync();

        var hekimIdleri = hekimler.Select(h => h.Id).ToList();
        var doluRandevular = await AktifRandevular(gunBaslangici)
            .Where(r => hekimIdleri.Contains(r.VeterinerId))
            .Where(r => haricRandevuId == null || r.Id != haricRandevuId) // düzenlenen randevunun kendi saati boş sayılır
            .ToListAsync();

        var sure = TimeSpan.FromMinutes(hizmet.SureDakika);
        foreach (var hekim in hekimler)
        {
            var saatler = new List<TimeOnly>();
            foreach (var aralik in hekim.MusaitlikSaatleri.OrderBy(m => m.BaslangicSaati))
            {
                // Aralık, kliniğin çalışma saatleriyle kesiştirilir.
                var ilk = aralik.BaslangicSaati > calisma.AcilisSaati ? aralik.BaslangicSaati : calisma.AcilisSaati;
                var son = aralik.BitisSaati < calisma.KapanisSaati ? aralik.BitisSaati : calisma.KapanisSaati;

                for (var bas = ilk; bas.Add(sure) <= son && bas.Add(sure) > bas; bas = bas.AddMinutes(SaatAraligiDakika))
                {
                    var b = tarih.ToDateTime(bas);
                    var s = b.Add(sure);
                    if (b <= simdi) continue;
                    if (doluRandevular.Any(r => r.VeterinerId == hekim.Id && r.BaslangicZamani < s && b < r.BitisZamani)) continue;
                    if (!saatler.Contains(bas)) saatler.Add(bas);
                }
            }
            if (saatler.Count > 0) sonuc.Add(new UygunHekim(hekim.Id, hekim.AdSoyad, saatler.Order().ToList()));
        }

        return IslemSonucu<List<UygunHekim>>.Tamam(sonuc);
    }

    // ------------------------------------------------------------------ Durum değişiklikleri

    /// <summary>Bekleyen, henüz başlamamış randevuyu onaylar. Yalnızca Admin veya randevunun hekimi.</summary>
    public Task<IslemSonucu<Randevu>> OnaylaAsync(int randevuId, IslemYapan yapan) =>
        DurumDegistir(randevuId, yapan, RandevuDurumu.Onaylandi, [RandevuDurumu.Bekliyor], HekimVeyaAdmin,
            r => r.BaslangicZamani <= DateTime.Now ? "Başlama saati geçmiş bir randevu onaylanamaz; reddedebilirsiniz." : null);

    /// <summary>Bekleyen randevuyu reddeder. Yalnızca Admin veya randevunun hekimi.</summary>
    public Task<IslemSonucu<Randevu>> ReddetAsync(int randevuId, IslemYapan yapan) =>
        DurumDegistir(randevuId, yapan, RandevuDurumu.Reddedildi, [RandevuDurumu.Bekliyor], HekimVeyaAdmin);

    /// <summary>Bekleyen veya onaylanmış, henüz başlamamış randevuyu iptal eder. Hayvan sahibi veya Admin.</summary>
    public async Task<IslemSonucu<Randevu>> IptalEtAsync(int randevuId, IslemYapan yapan)
    {
        var sonuc = await DurumDegistir(randevuId, yapan, RandevuDurumu.IptalEdildi,
            [RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi], SahipVeyaAdmin,
            r => r.BaslangicZamani <= DateTime.Now ? "Başlamış veya geçmiş bir randevu iptal edilemez." : null);
        return sonuc;
    }

    /// <summary>
    /// Onaylanmış ve saati gelmiş randevuyu "Tamamlandı" yapar; isteğe bağlı olarak muayene notunu da kaydeder.
    /// Yalnızca Admin veya randevunun hekimi.
    /// </summary>
    public async Task<IslemSonucu<Randevu>> TamamlaAsync(int randevuId, string? muayeneNotu, IslemYapan yapan)
    {
        if (NotHatasi(muayeneNotu) is { } notHatasi) return IslemSonucu<Randevu>.Hatali(notHatasi);

        var sonuc = await DurumDegistir(randevuId, yapan, RandevuDurumu.Tamamlandi, [RandevuDurumu.Onaylandi], HekimVeyaAdmin,
            r => r.BaslangicZamani > DateTime.Now ? "Saati henüz gelmemiş bir randevu tamamlanamaz." : null,
            r => r.MuayeneNotu = NotuTemizle(muayeneNotu));
        return sonuc;
    }

    /// <summary>Tamamlanmış randevunun muayene notunu ekler veya günceller. Yalnızca Admin veya randevunun hekimi.</summary>
    public async Task<IslemSonucu<Randevu>> MuayeneNotuKaydetAsync(int randevuId, string? muayeneNotu, IslemYapan yapan)
    {
        if (NotHatasi(muayeneNotu) is { } notHatasi) return IslemSonucu<Randevu>.Hatali(notHatasi);

        var randevu = await context.Randevular.FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu is null || !HekimVeyaAdmin(randevu, yapan)) return IslemSonucu<Randevu>.Yok("Randevu bulunamadı.");
        if (randevu.Durum != RandevuDurumu.Tamamlandi)
            return IslemSonucu<Randevu>.Hatali("Muayene notu yalnızca tamamlanmış randevulara girilebilir.");

        randevu.MuayeneNotu = NotuTemizle(muayeneNotu);
        await context.SaveChangesAsync();
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    public const int MuayeneNotuUzunlugu = 2000;

    private static string? NotHatasi(string? not) =>
        not?.Trim().Length > MuayeneNotuUzunlugu ? $"Muayene notu en fazla {MuayeneNotuUzunlugu} karakter olabilir." : null;

    private static string? NotuTemizle(string? not) => string.IsNullOrWhiteSpace(not) ? null : not.Trim();

    // Yetki kuralları ErisimServisi'nde; burada yalnızca kısa adlarla kullanılır.
    private static bool HekimVeyaAdmin(Randevu r, IslemYapan y) => ErisimServisi.RandevuyuYonetebilir(r, y);
    private static bool SahipVeyaAdmin(Randevu r, IslemYapan y) => ErisimServisi.RandevuyuDegistirebilir(r, y);

    private async Task<IslemSonucu<Randevu>> DurumDegistir(int randevuId, IslemYapan yapan, RandevuDurumu yeniDurum,
        RandevuDurumu[] izinliEskiDurumlar, Func<Randevu, IslemYapan, bool> yetkili, Func<Randevu, string?>? ekKontrol = null,
        Action<Randevu>? ekDegisiklik = null)
    {
        var randevu = await context.Randevular
            .Include(r => r.EvcilHayvan)
            .FirstOrDefaultAsync(r => r.Id == randevuId);

        // Yetkisi olmayan kullanıcıya da "bulunamadı" denir; başkasının randevusunun varlığı belli edilmez.
        if (randevu is null || !yetkili(randevu, yapan)) return IslemSonucu<Randevu>.Yok("Randevu bulunamadı.");

        if (!izinliEskiDurumlar.Contains(randevu.Durum))
            return IslemSonucu<Randevu>.Hatali($"\"{DurumAdi(randevu.Durum)}\" durumundaki randevu \"{DurumAdi(yeniDurum)}\" yapılamaz.");

        if (ekKontrol?.Invoke(randevu) is { } hata) return IslemSonucu<Randevu>.Hatali(hata);

        randevu.Durum = yeniDurum;
        ekDegisiklik?.Invoke(randevu);
        await context.SaveChangesAsync();
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    // ------------------------------------------------------------------ Yardımcılar

    public static string GunAdi(DayOfWeek gun) =>
        System.Globalization.CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetDayName(gun);

    public static string DurumAdi(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Bekliyor => "Bekliyor",
        RandevuDurumu.Onaylandi => "Onaylandı",
        RandevuDurumu.Reddedildi => "Reddedildi",
        RandevuDurumu.Tamamlandi => "Tamamlandı",
        RandevuDurumu.IptalEdildi => "İptal Edildi",
        _ => durum.ToString()
    };
}
