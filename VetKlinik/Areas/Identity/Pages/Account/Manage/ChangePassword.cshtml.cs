using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace VetKlinik.Areas.Identity.Pages.Account.Manage;

/// <summary>Şifre değiştirme. Mevcut şifre doğrulanır; başarılıysa oturum yenilenir.</summary>
[Authorize]
public class ChangePasswordModel(
    UserManager<IdentityUser> kullaniciYoneticisi,
    SignInManager<IdentityUser> girisYoneticisi) : PageModel
{
    [BindProperty]
    public SifreGirdisi Input { get; set; } = new();

    public class SifreGirdisi
    {
        [Required(ErrorMessage = "Mevcut şifre zorunludur.")]
        [DataType(DataType.Password)]
        [Display(Name = "Mevcut Şifre")]
        public string OldPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Yeni şifre zorunludur.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az {2}, en fazla {1} karakter olmalıdır.")]
        [DataType(DataType.Password)]
        [Display(Name = "Yeni Şifre")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
        [DataType(DataType.Password)]
        [Display(Name = "Yeni Şifre (Tekrar)")]
        [Compare(nameof(NewPassword), ErrorMessage = "Şifreler eşleşmiyor.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public IActionResult OnGet() => Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var kullanici = await kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici is null) return NotFound();

        var sonuc = await kullaniciYoneticisi.ChangePasswordAsync(kullanici, Input.OldPassword, Input.NewPassword);
        if (!sonuc.Succeeded)
        {
            // Hata metinleri TurkceIdentityHatalari sınıfından Türkçe gelir.
            foreach (var hata in sonuc.Errors) ModelState.AddModelError(string.Empty, hata.Description);
            return Page();
        }

        await girisYoneticisi.RefreshSignInAsync(kullanici);
        TempData["Mesaj"] = "Şifreniz değiştirildi.";
        return RedirectToPage("./Index");
    }
}
