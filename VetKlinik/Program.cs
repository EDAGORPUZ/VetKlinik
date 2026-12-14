using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<IdentityUser>(options =>
    {
        // E-posta gönderimi olmadığı için hesap onayı istenmez.
        options.SignIn.RequireConfirmedAccount = false;

        // Ödevde istenen admin şifresi ("sau") kabul edilebilsin diye şifre kuralları gevşetildi.
        options.Password.RequiredLength = 3;
        options.Password.RequiredUniqueChars = 1;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<TurkceIdentityHatalari>();

// Model bağlama (ör. sayı alanına harf girilmesi) mesajları Türkçe; MVC sayfaları, Razor Pages ve API ortak kullanır.
builder.Services.Configure<MvcOptions>(o =>
{
    var m = o.ModelBindingMessageProvider;
    m.SetValueMustNotBeNullAccessor(_ => "Bu alan zorunludur.");
    m.SetMissingBindRequiredValueAccessor(alan => $"{alan} alanı zorunludur.");
    m.SetMissingKeyOrValueAccessor(() => "Değer zorunludur.");
    m.SetMissingRequestBodyRequiredValueAccessor(() => "İstek gövdesi boş olamaz.");
    m.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"\"{deger}\" değeri {alan} için geçerli değil.");
    m.SetNonPropertyAttemptedValueIsInvalidAccessor(deger => $"\"{deger}\" geçerli bir değer değil.");
    m.SetUnknownValueIsInvalidAccessor(alan => $"{alan} için girilen değer geçerli değil.");
    m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Girilen değer geçerli değil.");
    m.SetValueIsInvalidAccessor(deger => $"\"{deger}\" geçerli değil.");
    m.SetValueMustBeANumberAccessor(alan => $"{alan} bir sayı olmalıdır.");
    m.SetNonPropertyValueMustBeANumberAccessor(() => "Bu alan bir sayı olmalıdır.");
});
// API cevaplarında enum'lar sayı yerine ad olarak yazılır ("Bekliyor", "Onaylandi"...).
builder.Services.AddControllersWithViews()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(o =>
    {
        // API'de doğrulama hatası olursa 400 ve Türkçe başlıklı "problem details" döner.
        o.InvalidModelStateResponseFactory = c =>
        {
            var problem = new ValidationProblemDetails(c.ModelState)
            {
                Title = "Gönderilen veriler geçersiz.",
                Status = StatusCodes.Status400BadRequest
            };
            return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
        };
    });

// /api altındaki isteklerde oturum yoksa giriş sayfasına yönlendirmek yerine 401, yetki yoksa 403 döner.
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Events.OnRedirectToLogin = c => ApiIstegiMi(c.Request) ? DurumKoduYaz(c.Response, 401) : Yonlendir(c);
    o.Events.OnRedirectToAccessDenied = c => ApiIstegiMi(c.Request) ? DurumKoduYaz(c.Response, 403) : Yonlendir(c);

    static bool ApiIstegiMi(HttpRequest r) => r.Path.StartsWithSegments("/api");
    static Task DurumKoduYaz(HttpResponse r, int kod) { r.StatusCode = kod; return Task.CompletedTask; }
    static Task Yonlendir(Microsoft.AspNetCore.Authentication.RedirectContext<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions> c)
    {
        c.Response.Redirect(c.RedirectUri);
        return Task.CompletedTask;
    }
});

// Randevu iş kuralları (çakışma, müsaitlik, uygun saatler) tek serviste; MVC, API ve MCP bunu kullanır.
builder.Services.AddScoped<ErisimServisi>();
builder.Services.AddScoped<RandevuServisi>();
builder.Services.AddScoped<RaporServisi>();
builder.Services.AddScoped<IslemYapanServisi>();

// MCP sunucusu: yapay zekâ asistanı (Claude Desktop, VS Code, MCP Inspector) /mcp ucuna kişisel erişim anahtarıyla bağlanır.
// Anahtar "Authorization: Bearer vk_..." başlığında gönderilir; araçlar anahtarın sahibi adına çalışır.
builder.Services.AddHttpContextAccessor();
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, McpAnahtarKimlikDogrulama>(McpAnahtarKimlikDogrulama.SemaAdi, null);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Mcp", p => p.AddAuthenticationSchemes(McpAnahtarKimlikDogrulama.SemaAdi).RequireAuthenticatedUser());
builder.Services.AddMcpServer(o => o.ServerInfo = new() { Name = "VetKlinik", Version = "1.0.0" })
    .WithHttpTransport(o => o.Stateless = true)
    // Türkçe karakterler "\u015F" gibi kaçış kodlarına çevrilmeden yazılsın; asistan cevabı doğrudan okuyabilsin.
    .WithTools<VetKlinikMcpAraclari>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    });

var app = builder.Build();

// Migration'ları uygula, rolleri ve admin kullanıcısını oluştur.
await VeriTohumlayici.TohumlaAsync(app.Services);
// Veritabanı boşsa örnek hekim, üye, hayvan, aşı ve randevu verileri eklenir (appsettings: OrnekVeri:Ekle).
await OrnekVeriTohumlayici.EkleAsync(app.Services);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// Türkçe kültür kullanılır; ancak ondalık ayırıcı nokta yapılır. Böylece <input type="number">
// ve jQuery Validation ile gelen "750.50" gibi değerler doğru okunur.
var kultur = (CultureInfo)CultureInfo.GetCultureInfo("tr-TR").Clone();
kultur.NumberFormat.NumberDecimalSeparator = ".";
kultur.NumberFormat.NumberGroupSeparator = ",";
kultur.NumberFormat.CurrencyDecimalSeparator = ".";
kultur.NumberFormat.CurrencyGroupSeparator = ",";
var lokalizasyon = new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(kultur),
    SupportedCultures = [kultur],
    SupportedUICultures = [kultur]
};
lokalizasyon.RequestCultureProviders.Clear();
app.UseRequestLocalization(lokalizasyon);

// MapStaticAssets yalnızca derleme anındaki dosyaları sunar; çalışma anında yüklenen
// hayvan fotoğrafları (wwwroot/uploads) için UseStaticFiles da gerekir.
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapMcp("/mcp").RequireAuthorization("Mcp");

app.MapRazorPages()
   .WithStaticAssets();

app.Run();
