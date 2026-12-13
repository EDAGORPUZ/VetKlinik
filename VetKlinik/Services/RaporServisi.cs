using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;
using VetKlinik.Models.ViewModels;

namespace VetKlinik.Services;

/// <summary>
/// Raporlar. Admin paneli ve REST API aynı sorguyu kullansın diye tek yerde yazıldı.
/// </summary>
public class RaporServisi(ApplicationDbContext context)
{
    /// <summary>Rapora giren durumlar: reddedilen ve iptal edilen randevular sayılmaz.</summary>
    public static readonly RandevuDurumu[] GecerliDurumlar =
        [RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi];

    /// <summary>
    /// Verilen tarih aralığında (iki uç dahil) hizmet bazında randevu sayısı, tamamlanan sayısı ve ciro.
    /// Randevusu olmayan hizmetler de sıfırla listelenir. Ciroya yalnızca tamamlanan randevular girer;
    /// ücret randevu anında kopyalandığı için hizmetin fiyatı sonradan değişse de rapor doğru kalır.
    /// </summary>
    public async Task<List<HizmetRaporSatiri>> HizmetRaporuAsync(DateOnly baslangic, DateOnly bitis)
    {
        var aralikBas = baslangic.ToDateTime(TimeOnly.MinValue);
        var aralikSon = bitis.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // LINQ ile veritabanında gruplama: hizmet başına sayım ve toplam.
        var gruplar = await context.Randevular
            .Where(r => r.BaslangicZamani >= aralikBas && r.BaslangicZamani < aralikSon && GecerliDurumlar.Contains(r.Durum))
            .GroupBy(r => r.HizmetId)
            .Select(g => new
            {
                HizmetId = g.Key,
                Randevu = g.Count(),
                Tamamlanan = g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                Ciro = g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => (double)r.Ucret)
            })
            .ToListAsync();

        var hizmetler = await context.Hizmetler.AsNoTracking().Select(h => new { h.Id, h.Ad }).ToListAsync();

        return hizmetler
            .Select(h =>
            {
                var g = gruplar.FirstOrDefault(x => x.HizmetId == h.Id);
                return new HizmetRaporSatiri(h.Id, h.Ad, g?.Randevu ?? 0, g?.Tamamlanan ?? 0, (decimal)(g?.Ciro ?? 0));
            })
            .OrderByDescending(s => s.Ciro).ThenByDescending(s => s.Randevu).ThenBy(s => s.HizmetAdi)
            .ToList();
    }
}
