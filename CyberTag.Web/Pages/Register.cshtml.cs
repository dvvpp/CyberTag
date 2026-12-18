using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using CyberTag.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Web.Pages;

public sealed partial class RegisterModel(CyberTagDbContext db) : PageModel
{
    [BindProperty] public RegisterInput Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? ReturnUrl { get; set; }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var digits = string.Concat(Input.Phone.Where(char.IsAsciiDigit));
        if (!RussianPhoneRegex().IsMatch(Input.Phone) || digits.Length != 11 || !digits.StartsWith("7"))
        {
            ModelState.AddModelError("Input.Phone", "Введите российский номер в формате +7 и 10 цифр после кода страны.");
            return Page();
        }

        var phone = "+" + digits;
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
        [RegularExpression(@"^\+7(?:[\s()-]*\d){10}$", ErrorMessage = "Введите российский номер в формате +7 и 10 цифр после кода страны.")]
        public string Phone { get; set; } = "";

        [Display(Name = "Пароль"), DataType(DataType.Password), Required(ErrorMessage = "Введите пароль.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Введите пароль от 6 до 100 символов.")]
        public string Password { get; set; } = "";
    }

    // Разрешаем привычную запись номера, но код страны +7 и десять цифр обязательны.
    [GeneratedRegex(@"^\+7(?:[\s()-]*\d){10}$")]
    private static partial Regex RussianPhoneRegex();
}
