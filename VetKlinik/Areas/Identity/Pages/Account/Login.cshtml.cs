using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace VetKlinik.Areas.Identity.Pages.Account;

/// <summary>Identity'nin hazır giriş sayfasının Türkçe karşılığı.</summary>
[AllowAnonymous]
public class LoginModel(SignInManager<IdentityUser> girisYoneticisi, ILogger<LoginModel> logger) : PageModel
{
    [BindProperty]
    public GirisGirdisi Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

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
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        ReturnUrl = returnUrl;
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
