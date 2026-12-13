using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models.Entities;

namespace VetKlinik.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext(options)
{
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<Uzmanlik> Uzmanliklar => Set<Uzmanlik>();
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<MusaitlikSaati> MusaitlikSaatleri => Set<MusaitlikSaati>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<CalismaSaati> CalismaSaatleri => Set<CalismaSaati>();
    public DbSet<McpErisimAnahtari> McpErisimAnahtarlari => Set<McpErisimAnahtari>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // SQLite decimal türünü yerel olarak desteklemediği için (SUM / ORDER BY sorgularında hata verir)
        // para ve kilo alanları veritabanında double olarak saklanır.
        builder.Entity<Hizmet>().Property(h => h.Ucret).HasConversion<double>();
        builder.Entity<Randevu>().Property(r => r.Ucret).HasConversion<double>();
        builder.Entity<EvcilHayvan>().Property(e => e.Kilo).HasConversion<double>();

        // Veteriner <-> Uzmanlık ve Veteriner <-> Hizmet çoka-çok ilişkileri
        builder.Entity<Veteriner>()
            .HasMany(v => v.Uzmanliklar)
            .WithMany(u => u.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerUzmanliklari"));

        builder.Entity<Veteriner>()
            .HasMany(v => v.Hizmetler)
            .WithMany(h => h.Veterinerler)
            .UsingEntity(j => j.ToTable("VeterinerHizmetleri"));

        builder.Entity<Veteriner>()
            .HasOne(v => v.Kullanici)
            .WithMany()
            .HasForeignKey(v => v.KullaniciId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.Entity<Veteriner>().HasIndex(v => v.KullaniciId).IsUnique();
        builder.Entity<Veteriner>().Ignore(v => v.AdSoyad);

        builder.Entity<MusaitlikSaati>()
            .HasOne(m => m.Veteriner)
            .WithMany(v => v.MusaitlikSaatleri)
            .HasForeignKey(m => m.VeterinerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<EvcilHayvan>()
            .HasOne(e => e.Sahip)
            .WithMany()
            .HasForeignKey(e => e.SahipId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<AsiKaydi>()
            .HasOne(a => a.EvcilHayvan)
            .WithMany(e => e.AsiKayitlari)
            .HasForeignKey(a => a.EvcilHayvanId)
            .OnDelete(DeleteBehavior.Cascade);

        // Randevusu bulunan hizmet veya hekim silinemesin; geçmiş kayıtlar korunur.
        builder.Entity<Randevu>(r =>
        {
            r.HasOne(x => x.EvcilHayvan).WithMany(e => e.Randevular)
                .HasForeignKey(x => x.EvcilHayvanId).OnDelete(DeleteBehavior.Cascade);
            r.HasOne(x => x.Veteriner).WithMany(v => v.Randevular)
                .HasForeignKey(x => x.VeterinerId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.Hizmet).WithMany(h => h.Randevular)
                .HasForeignKey(x => x.HizmetId).OnDelete(DeleteBehavior.Restrict);

            r.Ignore(x => x.BitisZamani);
            // Çakışma kontrolü hekim + tarih üzerinden sorgulanacağı için indeks eklenir.
            r.HasIndex(x => new { x.VeterinerId, x.BaslangicZamani });
        });

        // MCP erişim anahtarları: kullanıcı silinince anahtarları da silinir; özet tekil ve aranabilir.
        builder.Entity<McpErisimAnahtari>(a =>
        {
            a.HasOne(x => x.Kullanici).WithMany().HasForeignKey(x => x.KullaniciId).OnDelete(DeleteBehavior.Cascade);
            a.HasIndex(x => x.AnahtarOzeti).IsUnique();
        });

        // Her gün için tek çalışma saati kaydı olabilir.
        builder.Entity<CalismaSaati>().HasIndex(c => c.Gun).IsUnique();

        // Başlangıç verileri
        builder.Entity<CalismaSaati>().HasData(
            Enum.GetValues<DayOfWeek>().Select(gun => gun switch
            {
                DayOfWeek.Sunday => new CalismaSaati { Id = (int)gun + 1, Gun = gun, Acik = false, AcilisSaati = new TimeOnly(9, 0), KapanisSaati = new TimeOnly(18, 0) },
                DayOfWeek.Saturday => new CalismaSaati { Id = (int)gun + 1, Gun = gun, Acik = true, AcilisSaati = new TimeOnly(10, 0), KapanisSaati = new TimeOnly(16, 0) },
                _ => new CalismaSaati { Id = (int)gun + 1, Gun = gun, Acik = true, AcilisSaati = new TimeOnly(9, 0), KapanisSaati = new TimeOnly(18, 0) }
            }));

        builder.Entity<Uzmanlik>().HasData(
            new Uzmanlik { Id = 1, Ad = "Küçük Hayvan" },
            new Uzmanlik { Id = 2, Ad = "Egzotik Hayvan" },
            new Uzmanlik { Id = 3, Ad = "Cerrahi" },
            new Uzmanlik { Id = 4, Ad = "Dermatoloji" },
            new Uzmanlik { Id = 5, Ad = "Diş Hekimliği" });

        builder.Entity<Hizmet>().HasData(
            new Hizmet { Id = 1, Ad = "Genel Muayene", SureDakika = 30, Ucret = 750m, Aciklama = "Genel sağlık kontrolü" },
            new Hizmet { Id = 2, Ad = "Aşı Uygulaması", SureDakika = 15, Ucret = 500m, Aciklama = "Karma, kuduz vb. aşılar" },
            new Hizmet { Id = 3, Ad = "Kısırlaştırma", SureDakika = 120, Ucret = 4500m, Aciklama = "Kısırlaştırma operasyonu" },
            new Hizmet { Id = 4, Ad = "Diş Temizliği", SureDakika = 60, Ucret = 2000m, Aciklama = "Diş taşı temizliği" },
            new Hizmet { Id = 5, Ad = "Tıraş ve Bakım", SureDakika = 45, Ucret = 900m, Aciklama = "Tüy tıraşı, tırnak kesimi ve banyo" });
    }
}
