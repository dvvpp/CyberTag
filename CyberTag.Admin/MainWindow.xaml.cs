using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using CyberTag.Data;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Admin;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer archiveTimer = new() { Interval = TimeSpan.FromMinutes(5) };

    public MainWindow(User employee)
    {
        InitializeComponent();
        EmployeeText.Text = $"{employee.FullName} · {employee.Role}";
        LoadEquipment();
        StatusText.Text = "Склад загружен.";
        archiveTimer.Tick += BookingArchive_Tick;
        archiveTimer.Start();
        Closed += (_, _) => archiveTimer.Stop();
    }

    // Короткий контекст для каждой операции считывает свежие данные общей базы.
    private void LoadEquipment()
    {
        using var db = new CyberTagDbContext();
        EquipmentGrid.ItemsSource = db.Equipment.AsNoTracking().OrderBy(item => item.Id).ToList();
    }

    private void LoadBookings()
    {
        using var db = new CyberTagDbContext();
        var selectedId = (BookingsGrid.SelectedItem as Booking)?.Id;
        var query = db.Bookings.AsNoTracking().Include(booking => booking.User);
        var sorted = BookingSort.SelectedIndex switch
        {
            1 => query.OrderByDescending(booking => booking.BookingDate),
            2 => query.OrderBy(booking => booking.Status).ThenBy(booking => booking.BookingDate),
            _ => query.OrderBy(booking => booking.BookingDate)
        };
        var bookings = sorted.ThenBy(booking => booking.Id).ToList();
        BookingsGrid.ItemsSource = bookings;
        BookingsGrid.SelectedItem = bookings.FirstOrDefault(booking => booking.Id == selectedId);
    }

    private void AddEquipment_Click(object sender, RoutedEventArgs e) => EditEquipment(null);

    private void UpdateEquipment_Click(object sender, RoutedEventArgs e)
    {
        if (EquipmentGrid.SelectedItem is Equipment item)
            EditEquipment(item);
    }

    private void Equipment_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Двойной щелчок редактирует только строку, по которой щёлкнули.
        for (var element = e.OriginalSource as DependencyObject; element is Visual; element = VisualTreeHelper.GetParent(element))
        {
            if (element is DataGridRow { Item: Equipment item })
            {
                EditEquipment(item);
                break;
            }
        }
    }

    private void RefreshEquipment_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            LoadEquipment();
            StatusText.Text = "Список оборудования обновлён.";
        }
        catch (Exception ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private void EditEquipment(Equipment? item)
    {
        var dialog = new EquipmentWindow(item) { Owner = this };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            using var db = new CyberTagDbContext();
            var edited = item is null ? new Equipment() : db.Equipment.Find(item.Id);
            if (edited is null)
            {
                LoadEquipment();
                StatusText.Text = "Позиция уже удалена.";
                return;
            }

            edited.Name = dialog.EquipmentName;
            edited.Quantity = dialog.Quantity;
            edited.Status = dialog.EquipmentStatus;
            if (item is null)
                db.Equipment.Add(edited);

            db.SaveChanges();
            LoadEquipment();
            StatusText.Text = item is null ? "Оборудование добавлено." : "Оборудование обновлено.";
        }
        catch (Exception ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private void DeleteEquipment_Click(object sender, RoutedEventArgs e)
    {
        if (EquipmentGrid.SelectedItem is not Equipment item)
            return;
        if (MessageBox.Show(this, $"Удалить «{item.Name}» со склада?", "Удаление оборудования",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        try
        {
            using var db = new CyberTagDbContext();
            db.Equipment.Where(row => row.Id == item.Id).ExecuteDelete();
            LoadEquipment();
            StatusText.Text = "Оборудование удалено.";
        }
        catch (Exception ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private void ConfirmBooking_Click(object sender, RoutedEventArgs e) =>
        ChangeBookingStatus(BookingStatuses.Confirmed, "Бронь подтверждена.");

    private void RejectBooking_Click(object sender, RoutedEventArgs e) =>
        ChangeBookingStatus(BookingStatuses.Rejected, "Бронь отклонена. Время снова доступно на сайте.");

    private void CompleteBooking_Click(object sender, RoutedEventArgs e) =>
        FinishGame();

    private void FinishGame()
    {
        if (BookingsGrid.SelectedItem is not Booking { BirthdayDiscount: true })
        {
            ChangeBookingStatus(BookingStatuses.Completed, "Игра отмечена как проведённая.");
            return;
        }

        // При отсутствии документа возвращаем полную сумму по тарифу на момент записи.
        var answer = MessageBox.Show(this,
            "Документ подтверждает день рождения игрока в день игры?\nДа — сохранить скидку. Нет — провести игру по полной цене.",
            "Проверка скидки", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
        if (answer != MessageBoxResult.Cancel)
            ChangeBookingStatus(BookingStatuses.Completed, "Игра проведена.", answer == MessageBoxResult.No);
    }

    private void DeleteBooking_Click(object sender, RoutedEventArgs e)
    {
        if (BookingsGrid.SelectedItem is not Booking { Status: BookingStatuses.Cancelled or BookingStatuses.Rejected } item ||
            MessageBox.Show(this, "Удалить заявку из истории клиента и списка заявок?",
                "Удаление брони", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        try
        {
            using var db = new CyberTagDbContext();
            var deleted = db.Bookings.Where(booking => booking.Id == item.Id &&
                    (booking.Status == BookingStatuses.Cancelled || booking.Status == BookingStatuses.Rejected))
                .ExecuteDelete();
            LoadBookings();
            StatusText.Text = deleted == 1 ? "Заявка удалена." : "Бронь уже удалена.";
        }
        catch (Exception ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private void ChangeBookingStatus(string status, string message, bool removeDiscount = false)
    {
        if (BookingsGrid.SelectedItem is not Booking item)
            return;

        try
        {
            using var db = new CyberTagDbContext();
            // Условия проверяются при записи, чтобы устаревшее окно не могло перезаписать решение.
            var now = DateTime.Now;
            var amount = removeDiscount
                ? item.TotalPriceRubles * 100 / (100 - BookingTariff.BirthdayPercent)
                : item.TotalPriceRubles;
            var changed = status == BookingStatuses.Completed
                ? db.Database.ExecuteSqlInterpolated($"""
                    UPDATE Bookings SET Status = {status}, CompletedAt = {now},
                        TotalPriceRubles = {amount}, BirthdayDiscount = {item.BirthdayDiscount && !removeDiscount}
                    WHERE Id = {item.Id} AND Status = {BookingStatuses.Confirmed}
                        AND julianday(BookingDate, '+' || DurationHours || ' hours') <= julianday({now})
                    """)
                : db.Bookings.Where(booking => booking.Id == item.Id && booking.Status == BookingStatuses.Pending)
                    .ExecuteUpdate(change => change.SetProperty(booking => booking.Status, status));
            LoadBookings();
            StatusText.Text = changed == 1 ? message : "Статус брони уже изменился.";
        }
        catch (Exception ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source == Tabs && Tabs.SelectedItem == BookingsTab && BookingsGrid is not null)
            RefreshBookings_Click(sender, e);
    }

    private void RefreshBookings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            BookingArchive.RemoveExpired(DateTime.Now);
            LoadBookings();
            StatusText.Text = "Список броней обновлён.";
        }
        catch (Exception ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private void BookingSort_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (BookingsGrid is not null)
            RefreshBookings_Click(sender, e);
    }

    private void BookingArchive_Tick(object? sender, EventArgs e)
    {
        try
        {
            BookingArchive.RemoveExpired(DateTime.Now);
            if (Tabs.SelectedItem == BookingsTab)
                LoadBookings();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Не удалось обновить список броней. {ex.Message}";
        }
    }

    private void MonthlyReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            new MonthlyReportWindow { Owner = this }.ShowDialog();
        }
        catch (Exception ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private void Equipment_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = EquipmentGrid.SelectedItem is Equipment;
        UpdateButton.IsEnabled = selected;
        DeleteButton.IsEnabled = selected;
    }

    private void Bookings_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = BookingsGrid.SelectedItem as Booking;
        ConfirmButton.IsEnabled = RejectButton.IsEnabled = selected?.Status == BookingStatuses.Pending;
        CompleteButton.IsEnabled = selected is { Status: BookingStatuses.Confirmed } && selected.EndTime <= DateTime.Now;
        DeleteBookingButton.IsEnabled = selected?.Status is BookingStatuses.Cancelled or BookingStatuses.Rejected;
        BookingComment.Text = selected is null ? "Выберите бронь" :
            string.IsNullOrEmpty(selected.Comment) ? "Комментария нет" : selected.Comment;
        if (selected?.BirthdayDiscount == true)
            BookingComment.Text = $"День рождения · −{BookingTariff.BirthdayPercent}%. Проверьте документ с датой рождения.\n" + BookingComment.Text;
    }

    private void LogOut_Click(object sender, RoutedEventArgs e)
    {
        var login = new LoginWindow();
        login.Show();
        Application.Current.MainWindow = login;
        Close();
    }

    private void ShowDatabaseError(Exception ex) =>
        MessageBox.Show(this, $"Ошибка базы данных.\n{ex.Message}",
            "CYBERTAG", MessageBoxButton.OK, MessageBoxImage.Error);
}
