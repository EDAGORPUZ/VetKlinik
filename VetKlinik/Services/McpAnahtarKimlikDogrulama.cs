using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VetKlinik.Data;

namespace VetKlinik.Services;

/// <summary>
/// /mcp ucu için kimlik doğrulama: "Authorization: Bearer vk_..." başlığındaki kişisel anahtarı
/// veritabanındaki özetle karşılaştırır ve isteği o kullanıcı (rolleriyle birlikte) olarak işaretler.
/// Böylece MCP araçları, MVC sayfaları ve REST API ile aynı yetki kurallarıyla çalışır.
/// </summary>
public class McpAnahtarKimlikDogrulama(
    IOptionsMonitor<AuthenticationSchemeOptions> secenekler,
    ILoggerFactory gunluk,
    UrlEncoder kodlayici,
    ApplicationDbContext context,
    UserManager<IdentityUser> kullaniciYoneticisi,
    SignInManager<IdentityUser> girisYoneticisi)
    : AuthenticationHandler<AuthenticationSchemeOptions>(secenekler, gunluk, kodlayici)
{
    public const string SemaAdi = "McpAnahtari";
    public const string AnahtarOnEki = "vk_";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var baslik = Request.Headers.Authorization.ToString();
        if (!baslik.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return AuthenticateResult.NoResult();

        var anahtar = baslik["Bearer ".Length..].Trim();
        if (!anahtar.StartsWith(AnahtarOnEki)) return AuthenticateResult.Fail("Geçersiz anahtar biçimi.");

        var ozet = Ozet(anahtar);
        var kayit = await context.McpErisimAnahtarlari.FirstOrDefaultAsync(a => a.AnahtarOzeti == ozet);
        if (kayit is null) return AuthenticateResult.Fail("Anahtar bulunamadı veya iptal edilmiş.");

        var kullanici = await kullaniciYoneticisi.FindByIdAsync(kayit.KullaniciId);
        if (kullanici is null) return AuthenticateResult.Fail("Anahtarın sahibi bulunamadı.");

        kayit.SonKullanimTarihi = DateTime.Now;
        await context.SaveChangesAsync();

        // Kullanıcının id, e-posta ve rol bilgilerini içeren kimlik (çerezle girişte oluşanla aynı).
        var kimlik = await girisYoneticisi.CreateUserPrincipalAsync(kullanici);
        return AuthenticateResult.Success(new AuthenticationTicket(kimlik, SemaAdi));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }

    /// <summary>Yeni rastgele anahtar üretir: "vk_" + 32 bayt (base64url).</summary>
    public static string YeniAnahtar() =>
        AnahtarOnEki + Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string Ozet(string anahtar) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(anahtar)));

    private static string Base64UrlEncode(byte[] baytlar) =>
        Convert.ToBase64String(baytlar).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
