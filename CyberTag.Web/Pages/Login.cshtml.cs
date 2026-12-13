using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CyberTag.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Web.Pages;

public sealed class LoginModel(CyberTagDbContext db) : PageModel
{
    [BindProperty] public LoginInput Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var login = Passwords.NormalizeLogin(Input.Login);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Login == login);
        if (user is null || !Passwords.Verify(Input.Password, user.Password))
        {
            ModelState.AddModelError(string.Empty, "Неверный логин или пароль.");
            return Page();
        }

        // Идентификатор пользователя входит в защищённый билет в cookie.
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Role, user.Role)
            ], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        if (Url.IsLocalUrl(ReturnUrl))
            return LocalRedirect(ReturnUrl);

        return RedirectToPage("/Cabinet");
    }

    public sealed class LoginInput
    {
        [Display(Name = "Логин"), Required(ErrorMessage = "Введите логин.")]
        [StringLength(40, ErrorMessage = "Логин должен содержать не более 40 символов.")]
        public string Login { get; set; } = "";

        [Display(Name = "Пароль"), DataType(DataType.Password), Required(ErrorMessage = "Введите пароль.")]
        [StringLength(100, ErrorMessage = "Пароль должен содержать не более 100 символов.")]
        public string Password { get; set; } = "";
    }
}
