using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using CyberTag.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace CyberTag.Admin;

public partial class MonthlyReportWindow : Window
{
    private readonly CultureInfo russian = CultureInfo.GetCultureInfo("ru-RU");
    private List<ReportDay> days = [];
    private DateTime month;

    public MonthlyReportWindow()
    {
        InitializeComponent();
        using var db = new CyberTagDbContext();
        var today = DateTime.Today;
        var firstGame = db.Bookings.Where(booking => booking.Status == BookingStatuses.Completed)
            .Select(booking => (DateTime?)booking.BookingDate)
            .Concat(db.CompletedBookingRecords.Select(booking => (DateTime?)booking.BookingDate))
            .Min() ?? today;
        var firstYear = Math.Min(firstGame.Year, today.Year - 1);

        MonthBox.ItemsSource = Enumerable.Range(1, 12).Select(russian.DateTimeFormat.GetMonthName).ToArray();
        YearBox.ItemsSource = Enumerable.Range(firstYear, today.Year - firstYear + 1).Reverse().ToArray();
        MonthBox.SelectedIndex = today.Month - 1;
        YearBox.SelectedItem = today.Year;
    }

    private void Period_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (MonthBox?.SelectedIndex is not >= 0 || YearBox?.SelectedItem is not int year)
            return;

        month = new DateTime(year, MonthBox.SelectedIndex + 1, 1);
        try
        {
            using var db = new CyberTagDbContext();
            var nextMonth = month.AddMonths(1);
            // Один SQL-запрос видит либо текущую бронь, либо её запись в архиве.
            var games = db.Bookings.AsNoTracking()
                .Where(booking => booking.Status == BookingStatuses.Completed &&
                    booking.BookingDate >= month && booking.BookingDate < nextMonth)
                .Select(booking => new { booking.BookingDate, booking.DurationHours, booking.PlayersCount, booking.TotalPriceRubles })
                .Concat(db.CompletedBookingRecords.AsNoTracking()
                    .Where(booking => booking.BookingDate >= month && booking.BookingDate < nextMonth)
                    .Select(booking => new { booking.BookingDate, booking.DurationHours, booking.PlayersCount, booking.TotalPriceRubles }))
                .ToList();

            days = games.GroupBy(game => game.BookingDate.Date).OrderBy(group => group.Key)
                .Select(group => new ReportDay(group.Key, group.Count(), group.Sum(game => game.PlayersCount),
                    group.Sum(game => game.DurationHours), group.Sum(game => game.TotalPriceRubles)))
                .ToList();
            ReportGrid.ItemsSource = days;
            var total = Totals();
            SummaryText.Text = days.Count == 0
                ? "За этот месяц проведённых игр нет."
                : string.Format(russian, "Игры — {0}   ·   Игроки — {1}   ·   Часы — {2}   ·   Стоимость — {3:N0} ₽",
                    total.Games, total.Players, total.Hours, total.Total);
            ExportButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            ReportGrid.ItemsSource = null;
            SummaryText.Text = "Не удалось загрузить отчёт.";
            ExportButton.IsEnabled = false;
            MessageBox.Show(this, ex.Message, "Месячный отчёт", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Сохранить месячный отчёт",
            Filter = "Таблица CSV (*.csv)|*.csv",
            DefaultExt = ".csv",
            FileName = $"Игры-{month:yyyy-MM}.csv"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            File.WriteAllLines(dialog.FileName, CsvLines(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            MessageBox.Show(this, "Отчёт сохранён.", "Месячный отчёт", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (IOException ex)
        {
            MessageBox.Show(this, ex.Message, "Не удалось сохранить отчёт", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageBox.Show(this, ex.Message, "Не удалось сохранить отчёт", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private IEnumerable<string> CsvLines()
    {
        yield return "Дата;Проведено игр;Игроков;Часов;Стоимость в рублях";
        foreach (var day in days)
            yield return FormattableString.Invariant($"{day.Date:dd.MM.yyyy};{day.Games};{day.Players};{day.Hours};{day.Total}");

        var total = Totals();
        yield return FormattableString.Invariant($"Итого за {month:MM.yyyy};{total.Games};{total.Players};{total.Hours};{total.Total}");
    }

    private ReportDay Totals() =>
        new(month, days.Sum(day => day.Games), days.Sum(day => day.Players),
            days.Sum(day => day.Hours), days.Sum(day => day.Total));

    public sealed record ReportDay(DateTime Date, int Games, int Players, int Hours, long Total);
}
