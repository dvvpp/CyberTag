using System.ComponentModel.DataAnnotations;
using CyberTag.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Web.Pages;

public sealed class RegisterModel(CyberTagDbContext db) : PageModel
{
    [BindProperty] public RegisterInput Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var digits = string.Concat(Input.Phone.Where(char.IsAsciiDigit));
        if (digits.Length is < 10 or > 15)
        {
            ModelState.AddModelError("Input.Phone", "Укажите номер из 10–15 цифр.");
            return Page();
        }

        var phone = Input.Phone.StartsWith('+') ? "+" + digits : digits;
        var login = Passwords.NormalizeLogin(Input.Login);
        if (await db.Users.AnyAsync(user => user.Login == login))
        {
            ModelState.AddModelError("Input.Login", "Этот логин уже занят.");
            return Page();
        }

        // Роль назначает сервер при регистрации каждого нового клиента.
        db.Users.Add(new User
        {
            Login = login, Password = Passwords.Hash(Input.Password),
            FullName = Input.FullName.Trim(), Phone = phone, Role = Roles.Client
        });
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 })
        {
            // Уникальный индекс защищает от двух одновременных регистраций с одним логином.
            ModelState.AddModelError("Input.Login", "Этот логин уже занят.");
            return Page();
        }

        return RedirectToPage("/Login", new { returnUrl = ReturnUrl });
    }

    public sealed class RegisterInput
    {
        [Display(Name = "Имя"), Required(ErrorMessage = "Введите имя.")]
        [StringLength(100, ErrorMessage = "Имя должно содержать не более 100 символов.")]
        public string FullName { get; set; } = "";

        [Display(Name = "Логин"), Required(ErrorMessage = "Введите логин.")]
        [RegularExpression(@"[\p{L}\p{Nd}_.-]{3,40}", ErrorMessage = "Введите 3–40 букв, цифр или знаков . _ -.")]
        public string Login { get; set; } = "";

        [Display(Name = "Телефон"), Required(ErrorMessage = "Введите номер телефона.")]
        [RegularExpression(@"\+?[0-9 ()-]{10,32}", ErrorMessage = "Укажите телефон с цифрами, пробелами, скобками или дефисами.")]
        public string Phone { get; set; } = "";

        [Display(Name = "Пароль"), DataType(DataType.Password), Required(ErrorMessage = "Введите пароль.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Введите пароль от 6 до 100 символов.")]
        public string Password { get; set; } = "";
    }
}
