using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace VetKlinik.Areas.Identity.Pages.Account;

/// <summary>Çıkış. Menüdeki "Çıkış Yap" düğmesi buraya POST eder.</summary>
[AllowAnonymous]
public class LogoutModel(SignInManager<IdentityUser> girisYoneticisi, ILogger<LogoutModel> logger) : PageModel
{
    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        await girisYoneticisi.SignOutAsync();
        logger.LogInformation("Kullanıcı çıkış yaptı.");

        // Yalnızca site içi adreslere yönlendirilir.
        return returnUrl is not null && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToPage();
    }
}
