using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace VetKlinik.Areas.Identity.Pages.Account;

/// <summary>Identity'nin hazır giriş sayfasının Türkçe karşılığı.</summary>
[AllowAnonymous]
public class LoginModel(
    SignInManager<IdentityUser> girisYoneticisi,
    ILogger<LoginModel> logger,
    IWebHostEnvironment ortam,
    IConfiguration ayarlar) : PageModel
{
    [BindProperty]
    public GirisGirdisi Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    /// <summary>
    /// Sunum ve test kolaylığı için hazır hesaplar. Yalnızca geliştirme ortamında (yerel çalıştırma) gösterilir;
    /// yayındaki bir sitede şifreler sayfada görünmez.
    /// </summary>
    public List<HizliGiris> HizliGirisler { get; private set; } = [];

    public record HizliGiris(string Etiket, string Aciklama, string Eposta, string Sifre);

    private void HizliGirisleriHazirla()
    {
        if (!ortam.IsDevelopment()) return;

        void Ekle(string etiket, string aciklama, string? eposta, string? sifre)
        {
            if (!string.IsNullOrWhiteSpace(eposta) && !string.IsNullOrWhiteSpace(sifre))
                HizliGirisler.Add(new HizliGiris(etiket, aciklama, eposta, sifre));
        }

        Ekle("Admin", "Eda Görpüz", ayarlar["Admin:Eposta"], ayarlar["Admin:Sifre"]);
        Ekle("Üye", "Hayvan sahibi", ayarlar["OrnekVeri:UyeEposta"], ayarlar["OrnekVeri:UyeSifre"]);
        Ekle("Veteriner", "Dr. Ayşe Kaya", ayarlar["OrnekVeri:HekimEposta"], ayarlar["OrnekVeri:HekimSifre"]);
    }

    public class GirisGirdisi
    {
        [Required(ErrorMessage = "E-posta zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
        [Display(Name = "E-posta")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre zorunludur.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre")]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Beni hatırla")]
        public bool RememberMe { get; set; }
    }

    public async Task OnGetAsync(string? returnUrl = null)
    {
        // Yarım kalmış bir dış oturum çerezi varsa temizlenir.
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        ReturnUrl = returnUrl;
        HizliGirisleriHazirla();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        ReturnUrl = returnUrl;
        HizliGirisleriHazirla();
        if (!ModelState.IsValid) return Page();

        // Kullanıcı adı e-postayla aynıdır. Hatalı denemeler hesabı kilitlemez (Identity varsayılanı).
        var sonuc = await girisYoneticisi.PasswordSignInAsync(Input.Email.Trim(), Input.Password, Input.RememberMe,
            lockoutOnFailure: false);

        if (sonuc.Succeeded)
        {
            logger.LogInformation("Kullanıcı giriş yaptı.");
            return LocalRedirect(returnUrl);
        }
        if (sonuc.IsLockedOut)
        {
            return RedirectToPage("./Lockout");
        }

        ModelState.AddModelError(string.Empty, "E-posta veya şifre hatalı.");
        return Page();
    }
}
