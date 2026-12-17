# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci No:** B241200015
- **Ad Soyad:** Eda Görpüz
- **Ders Grubu:** BSM A grubu
- **GitHub:** https://github.com/EDAGORPUZ/VetKlinik

Sakarya Üniversitesi, Web Programlama dersi proje ödevi (2026-2027 Güz).

## İçindekiler

1. [Projenin tanıtımı](#projenin-tanıtımı)
2. [Kurulum ve çalıştırma](#kurulum-ve-çalıştırma)
3. [Mimari](#mimari)
4. [Veritabanı modeli](#veritabanı-modeli)
5. [Roller ve yetkilendirme](#roller-ve-yetkilendirme)
6. [Randevu kuralları](#randevu-kuralları)
7. [Ekran görüntüleri](#ekran-görüntüleri)
8. [REST API](#rest-api)
9. [MCP sunucusu](#mcp-sunucusu)

## Projenin tanıtımı

VetKlinik, tek bir veteriner kliniğinin günlük işlerini yöneten bir web uygulamasıdır.

- **Hayvan sahibi (Üye)** evcil hayvanlarını kaydeder, boş saatleri görerek randevu alır, aşı tarihlerini ve muayene notlarını takip eder.
- **Veteriner** kendi randevularını onaylar veya reddeder, muayeneyi tamamlayıp not yazar, aşı kaydı ekler.
- **Admin** hizmetleri, hekimleri, çalışma saatlerini ve kullanıcıları yönetir, ciro raporunu görür.

Aynı bilgilere üç yoldan ulaşılabilir: web sayfaları, REST API ve yapay zekâ asistanlarının kullandığı MCP sunucusu. Örneğin hayvan sahibi asistanına "Pamuk'un bir sonraki aşısı ne zaman?" diye sorduğunda cevap doğrudan bu uygulamadan gelir.

**Kullanılan teknolojiler:** ASP.NET Core MVC (.NET 10), C#, Entity Framework Core (Code First, Migration), LINQ, SQLite, ASP.NET Core Identity, ModelContextProtocol.AspNetCore, Bootstrap 5, HTML5, CSS3, JavaScript, jQuery.

## Kurulum ve çalıştırma

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) dışında bir şey kurmak gerekmez.

```bash
git clone https://github.com/EDAGORPUZ/VetKlinik.git
cd VetKlinik
dotnet run --project VetKlinik --launch-profile http
```

Ardından http://localhost:5211 adresi açılır. İlk açılışta veritabanı, roller, admin hesabı ve örnek veriler kendiliğinden oluşur.

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | `B241200015@sakarya.edu.tr` | `sau` |
| Üye | `uye@vetklinik.test` | `uye123` |
| Veteriner | `hekim@vetklinik.test` | `hekim123` |

Bu hesaplar, uygulama yerelde çalışırken giriş sayfasındaki **Hızlı giriş** düğmeleriyle de seçilebilir. Veritabanı dosyası (`app.db`) ve yüklenen fotoğraflar depoya eklenmez.

## Mimari

```mermaid
flowchart LR
    K[Tarayıcı] --> MVC[MVC sayfaları]
    I[API istemcisi] --> API[REST API]
    A[Yapay zekâ asistanı] --> MCP[MCP araçları]
    MVC --> S[Servis katmanı]
    API --> S
    MCP --> S
    S --> EF[Entity Framework Core]
    EF --> DB[(SQLite)]
```

Randevu, yetki ve rapor kuralları `Services` klasöründedir. Sayfalar, API ve MCP araçları aynı servisleri çağırır, böylece bir kural değiştiğinde tek yerde değişir.

| Sınıf | Görevi |
|---|---|
| `RandevuServisi` | Müsaitlik, çakışma, randevu oluşturma, onay, ret, iptal, tamamlama ve muayene notu |
| `ErisimServisi` | Kimin hangi hayvanı, aşıyı ve randevuyu görebileceği ve değiştirebileceği |
| `RaporServisi` | Hizmet türüne göre randevu sayısı ve ciro |
| `AsiTakvimi` (`Models`) | Yaklaşan ve gecikmiş aşı dozlarının hesabı |
| `VetKlinikMcpAraclari` | MCP araçları; kural içermez, yukarıdaki sınıfları kullanır |

## Veritabanı modeli

```mermaid
erDiagram
    KULLANICI ||--o{ EVCIL_HAYVAN : "sahibidir"
    KULLANICI |o--o| VETERINER : "giriş hesabı"
    KULLANICI ||--o{ MCP_ANAHTARI : "oluşturur"
    EVCIL_HAYVAN ||--o{ ASI_KAYDI : "aşıları"
    EVCIL_HAYVAN ||--o{ RANDEVU : "randevuları"
    VETERINER ||--o{ RANDEVU : "bakar"
    HIZMET ||--o{ RANDEVU : "konusudur"
    VETERINER ||--o{ MUSAITLIK_SAATI : "çalışır"
    VETERINER }o--o{ UZMANLIK : "uzmanlıkları"
    VETERINER }o--o{ HIZMET : "verebildikleri"

    KULLANICI {
        string Id PK
        string Email
        string PasswordHash
    }
    EVCIL_HAYVAN {
        int Id PK
        string SahipId FK
        string Ad
        string Tur
        string Irk
        date DogumTarihi
        double Kilo
        string FotografYolu
    }
    ASI_KAYDI {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi
    }
    VETERINER {
        int Id PK
        string KullaniciId FK
        string Ad
        string Soyad
        string Telefon
    }
    UZMANLIK {
        int Id PK
        string Ad
    }
    HIZMET {
        int Id PK
        string Ad
        string Aciklama
        int SureDakika
        double Ucret
    }
    MUSAITLIK_SAATI {
        int Id PK
        int VeterinerId FK
        int Gun
        time BaslangicSaati
        time BitisSaati
    }
    RANDEVU {
        int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        datetime BaslangicZamani
        int SureDakika
        double Ucret
        int Durum
        string MuayeneNotu
        datetime OlusturulmaTarihi
    }
    CALISMA_SAATI {
        int Id PK
        int Gun UK
        bool Acik
        time AcilisSaati
        time KapanisSaati
    }
    MCP_ANAHTARI {
        int Id PK
        string KullaniciId FK
        string Ad
        string AnahtarOzeti UK
        string OnEk
        datetime OlusturulmaTarihi
        datetime SonKullanimTarihi
    }
```

- **Kullanıcı ve roller** ASP.NET Core Identity tablolarında tutulur (`AspNetUsers`, `AspNetRoles`).
- **Veteriner ile uzmanlık ve veteriner ile hizmet** arasında çoka-çok ilişki vardır. Ara tablolar `VeterinerUzmanliklari` ve `VeterinerHizmetleri`'dir.
- **Süre ve ücret randevuya kopyalanır.** Hizmetin fiyatı sonradan değişse bile eski randevular ve ciro raporu doğru kalır.
- **Silme davranışı:** Hayvan silinince aşıları ve randevuları da silinir (Cascade). Randevusu olan hekim veya hizmet silinemez (Restrict).
- **Çalışma saatleri** kliniğe aittir. Haftanın her günü için bir kayıt vardır, başka tabloya bağlı değildir.

## Roller ve yetkilendirme

| İşlem | Ziyaretçi | Üye | Veteriner | Admin |
|---|:---:|:---:|:---:|:---:|
| Hizmetleri, hekimleri ve çalışma saatlerini görme | ✓ | ✓ | ✓ | ✓ |
| Evcil hayvan ekleme | | ✓ | | |
| Evcil hayvanları görme | | kendi | tümü | tümü |
| Evcil hayvan düzenleme ve silme | | kendi | | tümü |
| Aşı kaydı görme | | kendi | tümü | tümü |
| Aşı kaydı ekleme, düzenleme, silme | | | ✓ | ✓ |
| Randevu alma | | ✓ | | |
| Randevu görme | | kendi | kendi | tümü |
| Bekleyen randevuyu değiştirme | | kendi | | tümü |
| Randevu iptali | | kendi | | tümü |
| Onaylama, reddetme, muayene notu | | | kendi | tümü |
| Randevuyu kalıcı silme | | | | ✓ |
| Hizmet, hekim, çalışma saati ve kullanıcı yönetimi, rapor | | | | ✓ |

Bir üye adres çubuğunda id değiştirerek başkasının hayvanını veya randevusunu açmaya çalışırsa 404 alır. Yetki kontrolü sorgunun içinde yapıldığı için kaydın var olduğu bile belli olmaz.

## Randevu kuralları

Randevu **Bekliyor** durumunda oluşur. Şu koşullardan biri sağlanmazsa kaydedilmez ve nedeni kullanıcıya gösterilir:

1. Saat ileride ve en fazla 90 gün sonra olmalı.
2. Hekim seçilen hizmeti veriyor olmalı.
3. Randevunun tamamı (başlangıç + hizmet süresi) kliniğin çalışma saatlerine sığmalı.
4. Randevunun tamamı hekimin müsait olduğu aralıklardan birine sığmalı.
5. Hekimin veya hayvanın bekleyen ya da onaylı başka bir randevusuyla çakışmamalı.

Çakışma kuralı: `mevcut.Baslangic < yeni.Bitis && yeni.Baslangic < mevcut.Bitis`. Örneğin 10:00-10:30 doluysa 10:15 çakışır, 10:30 çakışmaz.

```mermaid
stateDiagram-v2
    [*] --> Bekliyor
    Bekliyor --> Onaylandı: hekim veya admin
    Bekliyor --> Reddedildi: hekim veya admin
    Bekliyor --> İptalEdildi: hayvan sahibi veya admin
    Onaylandı --> İptalEdildi: hayvan sahibi veya admin
    Onaylandı --> Tamamlandı: saati gelince, muayene notuyla
```

Formlarda doğrulama iki tarafta yapılır: tarayıcıda jQuery Validation, sunucuda Data Annotations ve servis kuralları.

## Ekran görüntüleri

### Ana sayfa
![Ana sayfa](docs/ekranlar/ana-sayfa.png)

### Hayvan karnesi: aşılar ve muayene geçmişi
![Hayvan karnesi](docs/ekranlar/hayvan-karnesi.png)

### Randevu alma
Hizmet ve tarih seçilince yalnızca boş saatler listelenir.

![Randevu alma](docs/ekranlar/randevu-al.png)

### Çakışma uyarısı
![Çakışma uyarısı](docs/ekranlar/cakisma-uyarisi.png)

### Üyenin randevuları
![Randevularım](docs/ekranlar/randevularim.png)

### Veteriner: onay bekleyen randevular
![Onay bekleyen randevular](docs/ekranlar/onay-bekleyen.png)

### Veteriner: muayene notu
![Muayene notu](docs/ekranlar/muayene-notu.png)

### Aşı takvimi
![Aşı takvimi](docs/ekranlar/asi-takvimi.png)

### Admin paneli
![Admin paneli](docs/ekranlar/admin-paneli.png)

### Hekim ve müsaitlik saatleri
![Hekim detayı](docs/ekranlar/hekim-detay.png)

### Telefon görünümü
![Telefon görünümü](docs/ekranlar/mobil.png)

## REST API

API veritabanı nesnelerini değil DTO sınıflarını döndürür. `400` ve `404` hataları `application/problem+json` biçiminde, Türkçe açıklamayla gelir. Oturum gerektiren uçlar, siteye giriş yapınca oluşan çerezi kullanır.

| Yöntem | Uç | Erişim | Açıklama |
|---|---|---|---|
| GET | `/api/hizmetler?ara=&maksimumUcret=&maksimumSure=` | Herkes | Hizmetleri listeler ve süzer |
| GET | `/api/hizmetler/{id}` | Herkes | Tek hizmet |
| GET | `/api/veterinerler?uzmanlik=&hizmetId=&ara=` | Herkes | Hekimleri listeler ve süzer |
| GET | `/api/veterinerler/{id}` | Herkes | Hekim ve müsaitlik saatleri |
| GET | `/api/veterinerler/uygun?hizmetId=&tarih=` | Herkes | O tarihte uygun hekimler ve boş saatleri |
| GET | `/api/evcil-hayvanlar?tur=&ara=` | Oturum | Görülebilen hayvanlar |
| GET | `/api/evcil-hayvanlar/{id}` | Oturum | Tek hayvan |
| GET | `/api/evcil-hayvanlar/{id}/asilar` | Oturum | Aşı geçmişi, yaklaşan ve gecikmiş dozlar |
| GET | `/api/randevular?durum=&baslangic=&bitis=&evcilHayvanId=&veterinerId=` | Oturum | Görülebilen randevular |
| GET | `/api/randevular/{id}` | Oturum | Tek randevu |
| POST | `/api/randevular` | Üye | Randevu oluşturur |
| POST | `/api/randevular/{id}/iptal` | Sahibi, Admin | Randevuyu iptal eder |
| POST | `/api/randevular/{id}/onayla` | Hekimi, Admin | Randevuyu onaylar |
| POST | `/api/randevular/{id}/reddet` | Hekimi, Admin | Randevuyu reddeder |
| DELETE | `/api/randevular/{id}` | Admin | Randevuyu siler |
| GET | `/api/raporlar/hizmetler?baslangic=&bitis=` | Admin | Hizmet türüne göre randevu sayısı ve ciro |

**Durum kodları:** `200` başarılı, `201` oluşturuldu, `204` silindi, `400` geçersiz istek veya uygun olmayan saat, `401` oturum yok, `403` rol yetersiz, `404` kayıt yok ya da kullanıcıya ait değil.

### Örnek 1: Belirli bir tarihte uygun hekimler

```http
GET /api/veterinerler/uygun?hizmetId=3&tarih=2026-12-21
```

```json
{
  "hizmetId": 3,
  "hizmetAdi": "Kısırlaştırma",
  "sureDakika": 120,
  "tarih": "2026-12-21",
  "hekimler": [
    {
      "veterinerId": 2,
      "adSoyad": "Mehmet Demir",
      "saatler": ["13:00", "13:15", "13:30", "13:45", "14:00", "14:15", "14:30",
                  "14:45", "15:00", "15:15", "15:30", "15:45", "16:00"]
    }
  ]
}
```

Hekim 18:00'e kadar müsaittir. İşlem 120 dakika sürdüğü için son başlangıç saati 16:00'dır.

### Örnek 2: Randevu oluşturma

```http
POST /api/randevular
Content-Type: application/json

{
  "evcilHayvanId": 3,
  "hizmetId": 1,
  "veterinerId": 3,
  "baslangicZamani": "2026-12-22T11:00:00"
}
```

```http
HTTP/1.1 201 Created
Location: http://localhost:5211/api/randevular/15
```

```json
{
  "id": 15,
  "baslangicZamani": "2026-12-22T11:00:00",
  "bitisZamani": "2026-12-22T11:30:00",
  "durum": "Bekliyor",
  "evcilHayvanId": 3,
  "evcilHayvanAdi": "Limon",
  "veterinerId": 3,
  "veterinerAdSoyad": "Zeynep Arslan",
  "hizmetId": 1,
  "hizmetAdi": "Genel Muayene",
  "sureDakika": 30,
  "ucret": 750,
  "muayeneNotu": null
}
```

Aynı hekime 11:15 için istek gönderilirse `400` döner:

```json
{
  "title": "İstek işlenemedi",
  "status": 400,
  "detail": "Zeynep Arslan bu saatte dolu: 11:00-11:30 arasında başka bir randevusu var. Randevu 11:15-11:45 olacağı için çakışıyor."
}
```

## MCP sunucusu

MCP ucu `http://localhost:5211/mcp` adresindedir (Streamable HTTP).

| Araç | Tür | Açıklama |
|---|---|---|
| `hizmetleri_listele()` | Okuma | Hizmetler, süreleri ve ücretleri |
| `uygun_saatler(hizmetId, tarih)` | Okuma | O gün boş olan hekimler ve saatler |
| `asi_takvimi(hayvanAdi)` | Okuma | Hayvanın geçmiş, yaklaşan ve gecikmiş aşıları |
| `randevularim()` | Okuma | Kullanıcının yaklaşan randevuları |
| `randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarih, saat)` | **Yazma** | "Bekliyor" durumunda randevu oluşturur; uygun değilse nedenini açıklar |

**Yetkilendirme:** Kullanıcı **Hesabım → Yapay zekâ asistanı (MCP)** sayfasından kişisel bir erişim anahtarı oluşturur ve istediği zaman iptal eder. Anahtar yalnızca bir kez gösterilir, veritabanında SHA-256 özeti saklanır. Geçerli anahtar olmadan `401` döner. Araçlar anahtarın sahibi adına çalışır ve yalnızca onun web sayfalarında da görebildiği kayıtları döndürür.

### İstemciyi bağlama

VS Code için `.vscode/mcp.json`:

```json
{
  "servers": {
    "vetklinik": {
      "type": "http",
      "url": "http://localhost:5211/mcp",
      "headers": { "Authorization": "Bearer ANAHTARINIZ" }
    }
  }
}
```

MCP Inspector ile denemek için:

```bash
npx @modelcontextprotocol/inspector --transport http --server-url http://localhost:5211/mcp --header "Authorization: Bearer ANAHTARINIZ"
```

### MCP Inspector'dan araç çağrıları

"Pamuk'un bir sonraki aşısı ne zaman?" sorusunun cevabını veren `asi_takvimi`:

![MCP Inspector'da asi_takvimi çağrısı](docs/ekranlar/mcp-asi.png)

Veri yazan `randevu_olustur`:

![MCP Inspector'da randevu_olustur çağrısı](docs/ekranlar/mcp-randevu.png)

Aynı araç dolu bir saat için çağrılırsa randevu oluşturmaz, nedenini söyler:

```json
{
  "basarili": false,
  "neden": "Ayşe Kaya bu saatte dolu: 10:00-10:30 arasında başka bir randevusu var. Randevu 10:15-10:45 olacağı için çakışıyor."
}
```
