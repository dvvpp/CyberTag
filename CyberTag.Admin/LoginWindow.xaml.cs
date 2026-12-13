using System.Windows;
using CyberTag.Data;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Admin;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => LoginBox.Focus();
    }

    private void LogIn_Click(object sender, RoutedEventArgs e)
    {
        var login = Passwords.NormalizeLogin(LoginBox.Text);
        if (login.Length == 0 || PasswordInput.SecurePassword.Length == 0)
        {
            ShowError("Введите логин и пароль.");
            return;
        }

        try
        {
            using var db = new CyberTagDbContext();
            var user = db.Users.AsNoTracking().SingleOrDefault(item => item.Login == login);
            if (user is null || !Passwords.Verify(PasswordInput.Password, user.Password))
            {
                ShowError("Неверный логин или пароль.");
                return;
            }

            // Доступ к складу и броням получают две роли сотрудников.
            if (user.Role is not (Roles.Admin or Roles.Technician))
            {
                ShowError("Доступ разрешён администратору и технику.");
                return;
            }

            var main = new MainWindow(user);
            main.Show();
            Application.Current.MainWindow = main;
            Close();
        }
        catch (Exception ex)
        {
            ShowError($"Не удалось выполнить вход. {ex.Message}");
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
