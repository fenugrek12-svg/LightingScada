using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ScadaWebUI.Data;

namespace ScadaWebUI.Areas.Identity.Pages.Account;

/// <summary>
/// Вхід користувача. Кожна спроба (успішна, невдала, блокування) записується в журнал LoginEvents (ЛР10).
/// </summary>
[AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly SignInManager<IdentityUser> _signInManager;
    private readonly ApplicationDbContext _db;
    private readonly ILogger<LoginModel> _logger;

    public LoginModel(SignInManager<IdentityUser> signInManager, ApplicationDbContext db, ILogger<LoginModel> logger)
    {
        _signInManager = signInManager;
        _db = db;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Вкажіть email")]
        [EmailAddress(ErrorMessage = "Некоректний email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Вкажіть пароль")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
    }

    public async Task OnGetAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl ?? Url.Content("~/");
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        ReturnUrl = returnUrl;

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await _signInManager.PasswordSignInAsync(
            Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: true);

        _db.LoginEvents.Add(new LoginEvent
        {
            UserName = Input.Email,
            Succeeded = result.Succeeded,
            Result = result.Succeeded ? "Успішно"
                   : result.IsLockedOut ? "Заблоковано"
                   : result.IsNotAllowed ? "Вхід заборонено"
                   : "Невірний email або пароль",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            TimeUtc = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        if (result.Succeeded)
        {
            _logger.LogInformation("Користувач {Email} увійшов.", Input.Email);
            return LocalRedirect(returnUrl);
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Обліковий запис тимчасово заблоковано (5 хв) через невдалі спроби входу.");
            return Page();
        }

        ModelState.AddModelError(string.Empty, "Невірний email або пароль.");
        return Page();
    }
}
