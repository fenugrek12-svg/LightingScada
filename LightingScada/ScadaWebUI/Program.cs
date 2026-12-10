using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using ScadaWebUI.Data;
using ScadaWebUI.Notifications;
using ScadaWebUI.Security;
using ScadaWebUI.Services;

var builder = WebApplication.CreateBuilder(args);

// ─── База даних (EF Core, SQL Server LocalDB, Code First) ───
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// ─── Автентифікація (ASP.NET Core Identity) ───
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;

    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;

    options.Lockout.MaxFailedAccessAttempts = 3;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.AllowedForNewUsers = true;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    // зміна ролі адміністратором діє не пізніше ніж через 1 хв
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "LightingScada.Auth";
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(20);
    options.SlidingExpiration = true;
    options.LoginPath = "/Identity/Account/Login";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
});

// ─── Авторизація: ролі та політики ───
builder.Services.AddAuthorization(options =>
{
    // усі сторінки за замовчуванням лише для автентифікованих користувачів
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy(Policies.CanMonitor, p =>
        p.RequireRole(AppRoles.Operator, AppRoles.Technician, AppRoles.Admin));

    options.AddPolicy(Policies.CanControl, p =>
        p.RequireRole(AppRoles.Operator, AppRoles.Technician, AppRoles.Admin));

    options.AddPolicy(Policies.CanConfigure, p =>
        p.RequireRole(AppRoles.Technician, AppRoles.Admin));
});

// ─── SCADA-сервіси ───
builder.Services.AddSingleton<MqttConnection>();
builder.Services.AddSingleton<TelemetryCache>();
builder.Services.AddSingleton<LampStateCache>();
builder.Services.AddSingleton<SettingsStore>();
builder.Services.AddSingleton<AlarmMonitor>();
builder.Services.AddSingleton<SnapshotBuilder>();
builder.Services.AddScoped<ControlService>();

builder.Services.AddHostedService<MqttBackgroundService>();
builder.Services.AddHostedService<HistoryRecorder>();

// ─── Сповіщення (Telegram + журнал сервера) ───
builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection("Telegram"));
builder.Services.AddHttpClient();
builder.Services.AddSingleton<INotificationChannel, TelegramChannel>();
builder.Services.AddSingleton<INotificationChannel, LogChannel>();
builder.Services.AddSingleton<NotificationService>();

builder.Services.AddControllersWithViews();

builder.Services.Configure<RazorPagesOptions>(options =>
{
    options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/Login");
    options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/Register");
    options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/AccessDenied");
    options.Conventions.AllowAnonymousToAreaPage("Identity", "/Account/Lockout");
});

var app = builder.Build();

// ─── Ініціалізація: міграції БД, налаштування, ролі й адміністратор ───
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();

    await scope.ServiceProvider.GetRequiredService<SettingsStore>().LoadAsync();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();

app.Run();
