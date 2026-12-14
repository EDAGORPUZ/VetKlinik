using VetKlinik.Models.Entities;

namespace VetKlinik.Models.ViewModels;

/// <summary>Ana sayfada gösterilen hizmetler, çalışma saatleri ve hekim sayısı.</summary>
public class AnaSayfaModel
{
    public List<Hizmet> Hizmetler { get; set; } = [];
    public List<CalismaSaati> CalismaSaatleri { get; set; } = [];
    public int VeterinerSayisi { get; set; }

    public CalismaSaati? Bugun => CalismaSaatleri.FirstOrDefault(c => c.Gun == DateTime.Today.DayOfWeek);
}
