using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VetKlinik.Models;

namespace VetKlinik.Areas.Identity.Pages.Account;

/// <summary>
/// Hayvan sahiplerinin üye olduğu sayfa. Identity'nin hazır kayıt sayfasının yerine geçer;
/// kayıt olan her kullanıcı otomatik olarak "Uye" rolüne atanır.
/// </summary>
[AllowAnonymous]
public class RegisterModel(
    UserManager<IdentityUser> kullaniciYoneticisi,
    SignInManager<IdentityUser> girisYoneticisi,
    ILogger<RegisterModel> logger) : PageModel
{
    [BindProperty]
    public KayitGirdisi Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class KayitGirdisi
    {
        [Required(ErrorMessage = "E-posta zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
        [Display(Name = "E-posta")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre zorunludur.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az {2}, en fazla {1} karakter olmalıdır.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
        [DataType(DataType.Password)]
        [Display(Name = "Şifre (Tekrar)")]
        [Compare(nameof(Password), ErrorMessage = "Şifreler eşleşmiyor.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var kullanici = new IdentityUser { UserName = Input.Email, Email = Input.Email };
        var sonuc = await kullaniciYoneticisi.CreateAsync(kullanici, Input.Password);

        if (sonuc.Succeeded)
        {
            await kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Uye);
            logger.LogInformation("Yeni üye kaydı oluşturuldu: {Eposta}", Input.Email);

            await girisYoneticisi.SignInAsync(kullanici, isPersistent: false);
            return LocalRedirect(returnUrl);
        }

        // Mesajlar TurkceIdentityHatalari'ndan Türkçe gelir. Aynı e-posta için hem kullanıcı adı hem e-posta
        // tekrarı bildirildiğinden aynı mesaj iki kez gösterilmesin diye tekilleştirilir.
        foreach (var mesaj in sonuc.Errors.Select(h => h.Description).Distinct())
        {
            ModelState.AddModelError(string.Empty, mesaj);
        }

        return Page();
    }
}
