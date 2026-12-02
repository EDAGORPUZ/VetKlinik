namespace VetKlinik.Models;

/// <summary>Sistemdeki rol adları. [Authorize(Roles = ...)] içinde sabit metin yerine bunlar kullanılır.</summary>
public static class Roller
{
    public const string Admin = "Admin";
    public const string Veteriner = "Veteriner";
    public const string Uye = "Uye";

    public static readonly string[] Tumu = [Admin, Veteriner, Uye];
}
