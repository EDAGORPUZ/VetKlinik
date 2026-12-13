using Microsoft.AspNetCore.Mvc;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>
/// API controller'larının ortak tabanı. Hatalar RFC 7807 "problem details" biçiminde döner:
/// 400 (kural/doğrulama hatası), 404 (kayıt yok veya kullanıcının değil), 401/403 (oturum/yetki).
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiTemelController : ControllerBase
{
    protected ObjectResult Bulunamadi(string mesaj) =>
        Problem(title: "Bulunamadı", detail: mesaj, statusCode: StatusCodes.Status404NotFound);

    protected ObjectResult GecersizIstek(string mesaj) =>
        Problem(title: "İstek işlenemedi", detail: mesaj, statusCode: StatusCodes.Status400BadRequest);

    /// <summary>Servis sonucu başarısızsa uygun hata cevabını, başarılıysa null döner.</summary>
    protected ObjectResult? HataVarsa<T>(IslemSonucu<T> sonuc) =>
        sonuc.Bulunamadi ? Bulunamadi(sonuc.Hata!)
        : !sonuc.Basarili ? GecersizIstek(sonuc.Hata!)
        : null;
}
