using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Dto;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

/// <summary>
/// Yapay zekâ asistanının çağırabileceği MCP araçları.
/// Her istek, kişisel erişim anahtarının sahibi olan kullanıcı adına çalışır (McpAnahtarKimlikDogrulama).
/// İş kuralları MVC sayfaları ve REST API ile aynı servislerdedir (RandevuServisi, AsiTakvimi);
/// burada yalnızca asistanın anlayacağı girdiler (ör. hayvan adı) id'lere çevrilir.
/// </summary>
[McpServerToolType]
public class VetKlinikMcpAraclari(
    ApplicationDbContext context,
    RandevuServisi randevuServisi,
    IslemYapanServisi islemYapanServisi,
    IHttpContextAccessor httpBaglami)
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private ClaimsPrincipal Kullanici =>
        httpBaglami.HttpContext?.User ?? throw new InvalidOperationException("İstek bağlamı bulunamadı.");

    // ------------------------------------------------------------------ Okuma araçları

    [McpServerTool(Name = "hizmetleri_listele", ReadOnly = true)]
    [Description("Kliniğin sunduğu hizmetleri id, süre (dakika) ve ücretleriyle listeler. Diğer araçlardaki hizmetId buradan alınır.")]
    public async Task<List<HizmetDto>> HizmetleriListele() =>
        await context.Hizmetler.AsNoTracking()
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .ToListAsync();

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Verilen tarihte, seçilen hizmeti verebilecek ve boş saati olan hekimleri ve boş başlangıç saatlerini (15 dakikalık adımlarla) listeler. Kliniğin çalışma saatleri, hekimin müsaitliği, mevcut randevular ve hizmet süresi dikkate alınır.")]
    public async Task<object> UygunSaatler(
        [Description("Hizmet id'si (hizmetleri_listele ile öğrenilebilir).")] int hizmetId,
        [Description("Tarih, yyyy-MM-dd biçiminde (ör. 2026-12-21).")] string tarih)
    {
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            return Hata("Tarih yyyy-MM-dd biçiminde olmalıdır (ör. 2026-12-21).");

        var hizmet = await context.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null) return Hata($"{hizmetId} numaralı hizmet yok. hizmetleri_listele ile geçerli id'leri görebilirsiniz.");

        var sonuc = await randevuServisi.UygunSaatlerAsync(hizmetId, gun);
        if (!sonuc.Basarili) return Hata(sonuc.Hata!);

        var gunAdi = gun.ToString("dd MMMM yyyy dddd", Tr);
        if (sonuc.Deger!.Count == 0)
            return new { tarih = gunAdi, hizmet = hizmet.Ad, mesaj = "Bu tarihte bu hizmet için boş saat yok. Başka bir gün deneyin.", hekimler = Array.Empty<object>() };

        return new
        {
            tarih = gunAdi,
            hizmet = hizmet.Ad,
            sureDakika = hizmet.SureDakika,
            ucret = hizmet.Ucret,
            hekimler = sonuc.Deger.Select(h => new
            {
                veterinerId = h.VeterinerId,
                adSoyad = h.AdSoyad,
                saatler = h.Saatler.Select(s => s.ToString("HH:mm"))
            })
        };
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Evcil hayvanın geçmiş aşılarını, önümüzdeki 30 gün içinde yapılması gereken (yaklaşan) ve tarihi geçmiş (gecikmiş) dozlarını döner. Kullanıcı yalnızca kendi hayvanlarını sorgulayabilir.")]
    public async Task<object> AsiTakvimiGetir(
        [Description("Evcil hayvanın adı (ör. Pamuk). Büyük/küçük harf önemsizdir.")] string hayvanAdi)
    {
        var (hayvan, hata) = await HayvanBul(hayvanAdi, asilarlaBirlikte: true);
        if (hayvan is null) return Hata(hata!);

        var takvim = AsiTakvimi.DtoOlustur(hayvan);
        string Tarih(DateOnly? t) => t?.ToString("dd.MM.yyyy") ?? "-";
        string DurumAdi(AsiDozDurumu d) => d switch
        {
            AsiDozDurumu.Gecikmis => "gecikmiş",
            AsiDozDurumu.Yaklasiyor => "yaklaşıyor",
            AsiDozDurumu.Ileride => "ileride",
            AsiDozDurumu.Yapildi => "sonraki dozu yapıldı",
            _ => "tekrar dozu yok"
        };

        var siradaki = takvim.Gecmis
            .Where(a => a.Durum is AsiDozDurumu.Yaklasiyor or AsiDozDurumu.Ileride or AsiDozDurumu.Gecikmis)
            .OrderBy(a => a.SonrakiDozTarihi)
            .FirstOrDefault();

        return new
        {
            hayvan = takvim.HayvanAdi,
            bugun = DateTime.Today.ToString("dd.MM.yyyy"),
            siradakiAsi = siradaki is null ? null : new { siradaki.AsiAdi, tarih = Tarih(siradaki.SonrakiDozTarihi), durum = DurumAdi(siradaki.Durum) },
            gecikmis = takvim.Gecikmis.Select(a => new { a.AsiAdi, sonrakiDoz = Tarih(a.SonrakiDozTarihi) }),
            yaklasan = takvim.Yaklasan.Select(a => new { a.AsiAdi, sonrakiDoz = Tarih(a.SonrakiDozTarihi) }),
            gecmis = takvim.Gecmis.Select(a => new
            {
                a.AsiAdi,
                yapildigiTarih = Tarih(a.YapildigiTarih),
                sonrakiDoz = Tarih(a.SonrakiDozTarihi),
                durum = DurumAdi(a.Durum)
            })
        };
    }

    [McpServerTool(Name = "randevularim", ReadOnly = true)]
    [Description("Kullanıcının yaklaşan randevularını (bugünden itibaren) listeler. Hekim hesabında hekimin kendi randevuları, Admin hesabında tümü döner.")]
    public async Task<object> Randevularim()
    {
        var yapan = await islemYapanServisi.OlusturAsync(Kullanici);
        var sorgu = context.Randevular.AsNoTracking().Where(r => r.BaslangicZamani >= DateTime.Today);
        if (!yapan.Admin)
        {
            sorgu = yapan.VeterinerId is { } vetId
                ? sorgu.Where(r => r.VeterinerId == vetId)
                : sorgu.Where(r => r.EvcilHayvan!.SahipId == yapan.KullaniciId);
        }

        var liste = await sorgu
            .OrderBy(r => r.BaslangicZamani)
            .Take(50)
            .Select(r => new
            {
                r.Id,
                r.BaslangicZamani,
                r.SureDakika,
                r.Durum,
                Hayvan = r.EvcilHayvan!.Ad,
                Hizmet = r.Hizmet!.Ad,
                Veteriner = r.Veteriner!.Ad + " " + r.Veteriner.Soyad
            })
            .ToListAsync();

        return liste.Select(r => new
        {
            id = r.Id,
            zaman = r.BaslangicZamani.ToString("dd.MM.yyyy dddd HH:mm", Tr),
            sureDakika = r.SureDakika,
            durum = RandevuServisi.DurumAdi(r.Durum),
            hayvan = r.Hayvan,
            hizmet = r.Hizmet,
            veteriner = r.Veteriner
        }).ToList();
    }

    // ------------------------------------------------------------------ Yazma aracı

    [McpServerTool(Name = "randevu_olustur", Destructive = false, Idempotent = false)]
    [Description("Kullanıcının evcil hayvanı için \"Bekliyor\" durumunda randevu oluşturur; randevu veteriner onayladığında kesinleşir. Saat uygun değilse (klinik kapalı, hekim müsait değil, başka randevuyla çakışıyor vb.) randevu oluşturulmaz ve nedeni açıklanır. Önce uygun_saatler ile boş saatleri kontrol etmek önerilir. Yalnızca üye (hayvan sahibi) hesapları kullanabilir.")]
    public async Task<object> RandevuOlustur(
        [Description("Evcil hayvanın adı (ör. Pamuk).")] string hayvanAdi,
        [Description("Hizmet id'si (hizmetleri_listele).")] int hizmetId,
        [Description("Veteriner id'si (uygun_saatler sonucundaki veterinerId).")] int veterinerId,
        [Description("Tarih, yyyy-MM-dd (ör. 2026-12-21).")] string tarih,
        [Description("Başlangıç saati, HH:mm (ör. 10:30).")] string saat)
    {
        if (!Kullanici.IsInRole(Roller.Uye))
            return Hata("Randevuyu yalnızca hayvan sahibi (üye) hesapları oluşturabilir.");
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            return Hata("Tarih yyyy-MM-dd biçiminde olmalıdır (ör. 2026-12-21).");
        if (!TimeOnly.TryParseExact(saat, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var baslangic))
            return Hata("Saat HH:mm biçiminde olmalıdır (ör. 10:30).");

        var (hayvan, hata) = await HayvanBul(hayvanAdi, asilarlaBirlikte: false);
        if (hayvan is null) return Hata(hata!);

        var sonuc = await randevuServisi.OlusturAsync(
            new RandevuIstegi(hayvan.Id, hizmetId, veterinerId, gun.ToDateTime(baslangic)),
            await islemYapanServisi.OlusturAsync(Kullanici));

        if (!sonuc.Basarili)
            return new { basarili = false, neden = sonuc.Hata };

        var r = await context.Randevular.AsNoTracking()
            .Include(x => x.Veteriner).Include(x => x.Hizmet)
            .FirstAsync(x => x.Id == sonuc.Deger!.Id);

        return new
        {
            basarili = true,
            mesaj = "Randevu talebi oluşturuldu; veteriner onayladığında kesinleşecek.",
            randevu = new
            {
                id = r.Id,
                durum = RandevuServisi.DurumAdi(r.Durum),
                hayvan = hayvan.Ad,
                hizmet = r.Hizmet!.Ad,
                veteriner = r.Veteriner!.AdSoyad,
                zaman = r.BaslangicZamani.ToString("dd.MM.yyyy dddd HH:mm", Tr) + " - " + r.BitisZamani.ToString("HH:mm"),
                ucret = r.Ucret
            }
        };
    }

    // ------------------------------------------------------------------ Yardımcılar

    /// <summary>
    /// Ada göre, kullanıcının görebildiği hayvanı bulur (üye: yalnızca kendi hayvanları).
    /// Bulunamazsa veya aynı adda birden fazla hayvan varsa açıklayıcı bir hata döner.
    /// </summary>
    private async Task<(EvcilHayvan? Hayvan, string? Hata)> HayvanBul(string hayvanAdi, bool asilarlaBirlikte)
    {
        if (string.IsNullOrWhiteSpace(hayvanAdi)) return (null, "Hayvan adı boş olamaz.");

        var yapan = await islemYapanServisi.OlusturAsync(Kullanici);
        var tumunuGorebilir = yapan.Admin || Kullanici.IsInRole(Roller.Veteriner);

        var sorgu = context.EvcilHayvanlar.AsNoTracking().AsQueryable();
        if (!tumunuGorebilir) sorgu = sorgu.Where(e => e.SahipId == yapan.KullaniciId);
        if (asilarlaBirlikte) sorgu = sorgu.Include(e => e.AsiKayitlari);

        // Türkçe büyük/küçük harf eşleştirmesi (İ/i, I/ı) veritabanında güvenilir olmadığından bellekte yapılır.
        var aranan = hayvanAdi.Trim();
        var adaylar = (await sorgu.ToListAsync())
            .Where(e => string.Compare(e.Ad, aranan, Tr, CompareOptions.IgnoreCase) == 0)
            .ToList();

        if (adaylar.Count == 1) return (adaylar[0], null);
        if (adaylar.Count > 1)
            return (null, $"\"{aranan}\" adında {adaylar.Count} hayvan var; lütfen daha belirgin bir ad kullanın.");

        var mevcut = tumunuGorebilir
            ? ""
            : " Kayıtlı hayvanlarınız: " + string.Join(", ", await context.EvcilHayvanlar
                .Where(e => e.SahipId == yapan.KullaniciId).OrderBy(e => e.Ad).Select(e => e.Ad).ToListAsync());
        return (null, $"\"{aranan}\" adında bir evcil hayvanınız bulunamadı.{mevcut}");
    }

    private static object Hata(string mesaj) => new { basarili = false, neden = mesaj };
}
