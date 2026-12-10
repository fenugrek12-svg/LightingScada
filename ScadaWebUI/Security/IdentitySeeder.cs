using Microsoft.AspNetCore.Identity;

namespace ScadaWebUI.Security;

/// <summary>
/// Під час старту створює ролі та обліковий запис адміністратора.
/// Пароль адміністратора береться з user-secrets (AdminAccount:Password), а не з коду.
/// </summary>
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
        var config = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        foreach (string role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        string? email = config["AdminAccount:Email"];
        string? password = config["AdminAccount:Password"];

        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        IdentityUser? admin = await userManager.FindByEmailAsync(email);
        if (admin == null)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning(
                    "Пароль адміністратора не задано. Виконайте: dotnet user-secrets set \"AdminAccount:Password\" \"<пароль>\"");
                return;
            }

            admin = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            IdentityResult result = await userManager.CreateAsync(admin, password);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException("Не вдалося створити адміністратора: " + result.Errors.First().Description);
            }
        }

        if (!await userManager.IsInRoleAsync(admin, AppRoles.Admin))
        {
            await userManager.AddToRoleAsync(admin, AppRoles.Admin);
        }
    }
}
