using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Services;

/// <summary>Identity'nin İngilizce hata mesajlarının Türkçe karşılıkları (kayıt, şifre değiştirme vb.).</summary>
public class TurkceIdentityHatalari : IdentityErrorDescriber
{
    private static IdentityError Hata(string kod, string mesaj) => new() { Code = kod, Description = mesaj };

    public override IdentityError DefaultError() => Hata(nameof(DefaultError), "Beklenmeyen bir hata oluştu.");
    public override IdentityError ConcurrencyFailure() => Hata(nameof(ConcurrencyFailure), "Kayıt başka biri tarafından değiştirildi; sayfayı yenileyip tekrar deneyin.");
    public override IdentityError PasswordMismatch() => Hata(nameof(PasswordMismatch), "Mevcut şifre hatalı.");
    public override IdentityError InvalidToken() => Hata(nameof(InvalidToken), "Geçersiz bağlantı veya kod.");
    public override IdentityError InvalidUserName(string? userName) => Hata(nameof(InvalidUserName), $"\"{userName}\" geçerli bir kullanıcı adı değil.");
    public override IdentityError InvalidEmail(string? email) => Hata(nameof(InvalidEmail), $"\"{email}\" geçerli bir e-posta adresi değil.");
    public override IdentityError DuplicateUserName(string userName) => Hata(nameof(DuplicateUserName), "Bu e-posta adresiyle kayıtlı bir hesap zaten var.");
    public override IdentityError DuplicateEmail(string email) => Hata(nameof(DuplicateEmail), "Bu e-posta adresiyle kayıtlı bir hesap zaten var.");
    public override IdentityError InvalidRoleName(string? role) => Hata(nameof(InvalidRoleName), $"\"{role}\" geçerli bir rol adı değil.");
    public override IdentityError DuplicateRoleName(string role) => Hata(nameof(DuplicateRoleName), $"\"{role}\" rolü zaten var.");
    public override IdentityError UserAlreadyHasPassword() => Hata(nameof(UserAlreadyHasPassword), "Kullanıcının zaten bir şifresi var.");
    public override IdentityError UserLockoutNotEnabled() => Hata(nameof(UserLockoutNotEnabled), "Bu kullanıcı için hesap kilitleme açık değil.");
    public override IdentityError UserAlreadyInRole(string role) => Hata(nameof(UserAlreadyInRole), $"Kullanıcı zaten \"{role}\" rolünde.");
    public override IdentityError UserNotInRole(string role) => Hata(nameof(UserNotInRole), $"Kullanıcı \"{role}\" rolünde değil.");
    public override IdentityError PasswordTooShort(int length) => Hata(nameof(PasswordTooShort), $"Şifre en az {length} karakter olmalıdır.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Hata(nameof(PasswordRequiresUniqueChars), $"Şifrede en az {uniqueChars} farklı karakter olmalıdır.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => Hata(nameof(PasswordRequiresNonAlphanumeric), "Şifrede en az bir sembol (ör. !, *, #) olmalıdır.");
    public override IdentityError PasswordRequiresDigit() => Hata(nameof(PasswordRequiresDigit), "Şifrede en az bir rakam olmalıdır.");
    public override IdentityError PasswordRequiresLower() => Hata(nameof(PasswordRequiresLower), "Şifrede en az bir küçük harf olmalıdır.");
    public override IdentityError PasswordRequiresUpper() => Hata(nameof(PasswordRequiresUpper), "Şifrede en az bir büyük harf olmalıdır.");
    public override IdentityError RecoveryCodeRedemptionFailed() => Hata(nameof(RecoveryCodeRedemptionFailed), "Kurtarma kodu kullanılamadı.");
    public override IdentityError LoginAlreadyAssociated() => Hata(nameof(LoginAlreadyAssociated), "Bu giriş yöntemi başka bir hesaba bağlı.");
}
