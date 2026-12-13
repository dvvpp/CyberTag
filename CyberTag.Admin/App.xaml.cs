using System.Windows;
using CyberTag.Data;

namespace CyberTag.Admin;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // База готовится при запуске админки так же, как при запуске сайта.
        try
        {
            DbInitializer.Initialize();
            BookingArchive.RemoveExpired(DateTime.Now);
            new LoginWindow().Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Не удалось открыть базу данных.\n{ex.Message}",
                "CYBERTAG", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
