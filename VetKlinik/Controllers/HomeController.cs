using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.ViewModels;

namespace VetKlinik.Controllers;

public class HomeController(ApplicationDbContext context) : Controller
{
    public async Task<IActionResult> Index()
    {
        var model = new AnaSayfaModel
        {
            Hizmetler = await context.Hizmetler.AsNoTracking().OrderBy(h => h.Ad).ToListAsync(),
            CalismaSaatleri = (await context.CalismaSaatleri.AsNoTracking().ToListAsync())
                .OrderBy(c => ((int)c.Gun + 6) % 7) // Pazartesi ilk gün
                .ToList(),
            VeterinerSayisi = await context.Veterinerler.CountAsync()
        };
        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
