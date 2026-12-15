using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;
using VetKlinik.Models.Entities;

namespace VetKlinik.Data;

/// <summary>
/// Uygulamanın boş görünmemesi ve sunumda tüm akışların gösterilebilmesi için örnek veri ekler:
/// hekimler (uzmanlık, hizmet, müsaitlik), iki üye ve hayvanları, aşı kayıtları ve farklı
/// durumlarda randevular. Yalnızca veritabanında henüz hiç hekim yokken ve "OrnekVeri:Ekle" açıkken çalışır;
/// mevcut verilere dokunmaz. Tarihler uygulamanın ilk açıldığı güne göre hesaplanır.
/// </summary>
public static class OrnekVeriTohumlayici
{
    public static async Task EkleAsync(IServiceProvider servisler)
    {
        using var scope = servisler.CreateScope();
        var sp = scope.ServiceProvider;
        var ayarlar = sp.GetRequiredService<IConfiguration>().GetSection("OrnekVeri");
        if (!ayarlar.GetValue<bool>("Ekle")) return;

        var context = sp.GetRequiredService<ApplicationDbContext>();
        if (await context.Veterinerler.AnyAsync()) return;

        var kullaniciYoneticisi = sp.GetRequiredService<UserManager<IdentityUser>>();

        // ---------------------------------------------------------------- Hesaplar
        var uye = await HesapOlustur(kullaniciYoneticisi, ayarlar["UyeEposta"]!, ayarlar["UyeSifre"]!, Roller.Uye);
        var uye2 = await HesapOlustur(kullaniciYoneticisi, ayarlar["Uye2Eposta"]!, ayarlar["UyeSifre"]!, Roller.Uye);
        var hekimHesabi = await HesapOlustur(kullaniciYoneticisi, ayarlar["HekimEposta"]!, ayarlar["HekimSifre"]!, Roller.Veteriner);

        // ---------------------------------------------------------------- Hekimler
        var uzmanliklar = await context.Uzmanliklar.ToDictionaryAsync(u => u.Id);
        var hizmetler = await context.Hizmetler.ToDictionaryAsync(h => h.Id);
        const int Muayene = 1, Asi = 2, Kisirlastirma = 3, Dis = 4, Tiras = 5;
        const int KucukHayvan = 1, Egzotik = 2, Cerrahi = 3, Dermatoloji = 4, DisHekimligi = 5;

        Veteriner Hekim(string ad, string soyad, string tel, int[] uzm, int[] hiz, string? kullaniciId = null)
        {
            var v = new Veteriner { Ad = ad, Soyad = soyad, Telefon = tel, KullaniciId = kullaniciId };
            foreach (var u in uzm) v.Uzmanliklar.Add(uzmanliklar[u]);
            foreach (var h in hiz) v.Hizmetler.Add(hizmetler[h]);
            return v;
        }

        var ayse = Hekim("Ayşe", "Kaya", "0264 111 22 33", [KucukHayvan, Dermatoloji], [Muayene, Asi, Tiras], hekimHesabi.Id);
        var mehmet = Hekim("Mehmet", "Demir", "0264 111 22 34", [Cerrahi, KucukHayvan], [Muayene, Kisirlastirma, Dis]);
        var zeynep = Hekim("Zeynep", "Arslan", "0264 111 22 35", [Egzotik], [Muayene, Asi]);
        var can = Hekim("Can", "Öztürk", "0264 111 22 36", [DisHekimligi], [Dis, Muayene]);
        context.Veterinerler.AddRange(ayse, mehmet, zeynep, can);

        // Müsaitlik saatleri kliniğin çalışma saatleri içinde (hafta içi 09-18, cumartesi 10-16).
        void Musait(Veteriner v, DayOfWeek gun, int bas, int bit) =>
            v.MusaitlikSaatleri.Add(new MusaitlikSaati { Gun = gun, BaslangicSaati = new(bas, 0), BitisSaati = new(bit, 0) });

        foreach (var g in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
            Musait(ayse, g, 9, 13);
        Musait(ayse, DayOfWeek.Saturday, 10, 14);
        foreach (var g in new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday })
            Musait(mehmet, g, 13, 18);
        foreach (var g in new[] { DayOfWeek.Tuesday, DayOfWeek.Thursday })
            Musait(zeynep, g, 9, 17);
        foreach (var g in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday })
            Musait(can, g, 14, 18);

        // ---------------------------------------------------------------- Evcil hayvanlar
        var pamuk = new EvcilHayvan { Ad = "Pamuk", Tur = "Kedi", Irk = "Van Kedisi", DogumTarihi = new(2023, 3, 10), Kilo = 4.2m, SahipId = uye.Id };
        var karabas = new EvcilHayvan { Ad = "Karabaş", Tur = "Köpek", Irk = "Kangal", DogumTarihi = new(2021, 6, 1), Kilo = 42m, SahipId = uye.Id };
        var limon = new EvcilHayvan { Ad = "Limon", Tur = "Kuş", Irk = "Muhabbet Kuşu", DogumTarihi = new(2024, 5, 20), Kilo = 0.04m, SahipId = uye.Id };
        var boncuk = new EvcilHayvan { Ad = "Boncuk", Tur = "Tavşan", Irk = "Hollanda Lop", DogumTarihi = new(2022, 9, 15), Kilo = 1.8m, SahipId = uye2.Id };
        context.EvcilHayvanlar.AddRange(pamuk, karabas, limon, boncuk);

        // ---------------------------------------------------------------- Aşı kayıtları
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        void AsiEkle(EvcilHayvan h, string ad, int kacGunOnce, int? sonrakiDozGunSonra) =>
            h.AsiKayitlari.Add(new AsiKaydi
            {
                AsiAdi = ad,
                YapildigiTarih = bugun.AddDays(-kacGunOnce),
                SonrakiDozTarihi = sonrakiDozGunSonra is { } s ? bugun.AddDays(s) : null
            });

        AsiEkle(pamuk, "Kedi Karma (FVRCP)", 358, 7);       // yaklaşan doz
        AsiEkle(pamuk, "Kuduz", 372, -7);                   // gecikmiş doz
        AsiEkle(pamuk, "İç Parazit", 14, 76);
        AsiEkle(karabas, "Kuduz", 100, 265);
        AsiEkle(karabas, "Karma (DHPPi)", 400, -35);        // yeni dozu yapıldı (aşağıdaki kayıt)
        AsiEkle(karabas, "Karma (DHPPi)", 30, 335);
        AsiEkle(karabas, "Leptospiroz", 200, 165);
        AsiEkle(boncuk, "Tavşan Karma (RHD)", 170, 20);     // yaklaşan doz

        // ---------------------------------------------------------------- Randevular
        // Tarihler bu haftanın pazartesisine göre hesaplanır; saatler hekimlerin müsaitlik aralıklarına uyar
        // ve çakışmaz. Süre ve ücret, gerçek akıştaki gibi hizmetten kopyalanır.
        var buPazartesi = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
        DateTime Zaman(int hafta, DayOfWeek gun, int saat, int dakika = 0) =>
            buPazartesi.AddDays(hafta * 7 + ((int)gun + 6) % 7).AddHours(saat).AddMinutes(dakika);

        void Randevu(EvcilHayvan h, Veteriner v, int hizmetId, DateTime zaman, RandevuDurumu durum, string? not = null)
        {
            var hizmet = hizmetler[hizmetId];
            context.Randevular.Add(new Randevu
            {
                EvcilHayvan = h,
                Veteriner = v,
                Hizmet = hizmet,
                BaslangicZamani = zaman,
                SureDakika = hizmet.SureDakika,
                Ucret = hizmet.Ucret,
                Durum = durum,
                MuayeneNotu = not,
                // Geçmiş randevular 4 gün önce, gelecektekiler dün alınmış görünür (oluşturulma tarihi gelecekte olamaz).
                OlusturulmaTarihi = (zaman.AddDays(-4) < DateTime.Today ? zaman.AddDays(-4) : DateTime.Today.AddDays(-1)).Date.AddHours(20)
            });
        }

        // Geçmiş: tamamlanan (muayene notlu), iptal ve reddedilen randevular
        Randevu(pamuk, ayse, Muayene, Zaman(-2, DayOfWeek.Monday, 10), RandevuDurumu.Tamamlandi,
            "Genel durumu iyi, kilo ideal aralıkta. Tüylerde hafif dökülme var; mevsimsel olabilir. Omega-3 desteği önerildi.");
        Randevu(pamuk, ayse, Asi, Zaman(-2, DayOfWeek.Monday, 10, 30), RandevuDurumu.Tamamlandi,
            "İç parazit uygulaması yapıldı. Bir sonraki uygulama 3 ay sonra.");
        Randevu(karabas, mehmet, Kisirlastirma, Zaman(-1, DayOfWeek.Wednesday, 14), RandevuDurumu.Tamamlandi,
            "Operasyon sorunsuz tamamlandı. 10 gün yakalık kullanılacak, dikişler 10. gün kontrol edilecek. Antibiyotik 5 gün.");
        Randevu(limon, zeynep, Muayene, Zaman(-1, DayOfWeek.Tuesday, 11), RandevuDurumu.Tamamlandi,
            "Gaga ve tırnaklar normal. Tüy yapısı sağlıklı. Kafes hijyeni ve vitamin desteği konuşuldu.");
        Randevu(boncuk, can, Dis, Zaman(-1, DayOfWeek.Thursday, 15), RandevuDurumu.Tamamlandi,
            "Azı dişlerinde uzama vardı, törpülendi. Saman ağırlıklı beslenme önerildi.");
        Randevu(karabas, ayse, Tiras, Zaman(-1, DayOfWeek.Friday, 9), RandevuDurumu.IptalEdildi);
        Randevu(boncuk, zeynep, Muayene, Zaman(-1, DayOfWeek.Thursday, 10), RandevuDurumu.Reddedildi);

        // Bugün (Ayşe Hekim'in çalıştığı günlerde): onaylanmış randevu; saati geçince hekim "Tamamla" diyebilir.
        if (DateTime.Today.DayOfWeek != DayOfWeek.Sunday)
            Randevu(pamuk, ayse, Muayene, DateTime.Today.AddHours(12), RandevuDurumu.Onaylandi);

        // Gelecek hafta: onaylı ve onay bekleyen randevular
        Randevu(pamuk, ayse, Muayene, Zaman(1, DayOfWeek.Tuesday, 10), RandevuDurumu.Onaylandi);
        Randevu(karabas, mehmet, Dis, Zaman(1, DayOfWeek.Wednesday, 15), RandevuDurumu.Bekliyor);
        Randevu(limon, zeynep, Asi, Zaman(1, DayOfWeek.Thursday, 9, 30), RandevuDurumu.Bekliyor);
        Randevu(boncuk, can, Muayene, Zaman(1, DayOfWeek.Monday, 14, 30), RandevuDurumu.Onaylandi);
        Randevu(karabas, ayse, Asi, Zaman(1, DayOfWeek.Friday, 11), RandevuDurumu.Bekliyor);

        await context.SaveChangesAsync();
    }

    private static async Task<IdentityUser> HesapOlustur(UserManager<IdentityUser> yonetici, string eposta, string sifre, string rol)
    {
        var kullanici = await yonetici.FindByEmailAsync(eposta);
        if (kullanici is null)
        {
            kullanici = new IdentityUser { UserName = eposta, Email = eposta, EmailConfirmed = true };
            var sonuc = await yonetici.CreateAsync(kullanici, sifre);
            if (!sonuc.Succeeded)
                throw new InvalidOperationException($"Örnek hesap oluşturulamadı ({eposta}): " +
                                                    string.Join(", ", sonuc.Errors.Select(e => e.Description)));
        }
        if (!await yonetici.IsInRoleAsync(kullanici, rol)) await yonetici.AddToRoleAsync(kullanici, rol);
        return kullanici;
    }
}
