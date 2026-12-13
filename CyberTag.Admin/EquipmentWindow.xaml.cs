using System.Windows;
using CyberTag.Data;

namespace CyberTag.Admin;

public partial class EquipmentWindow : Window
{
    public string EquipmentName { get; private set; } = "";
    public int Quantity { get; private set; }
    public string EquipmentStatus { get; private set; } = EquipmentStatuses.Available;

    public EquipmentWindow(Equipment? equipment)
    {
        InitializeComponent();
        Title = equipment is null ? "Добавить оборудование" : "Редактировать оборудование";
        NameBox.Text = equipment?.Name ?? "";
        QuantityBox.Text = equipment?.Quantity.ToString() ?? "0";
        var statuses = new List<string> { EquipmentStatuses.Available, EquipmentStatuses.Repair, EquipmentStatuses.Service };
        if (equipment is not null && !statuses.Contains(equipment.Status))
            statuses.Add(equipment.Status);
        StatusBox.ItemsSource = statuses;
        StatusBox.SelectedItem = equipment?.Status ?? EquipmentStatuses.Available;
        Loaded += (_, _) => NameBox.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (name.Length == 0 || !int.TryParse(QuantityBox.Text, out var quantity) || quantity < 0 ||
            StatusBox.SelectedItem is not string status)
        {
            ErrorText.Text = "Укажите название, целое неотрицательное количество и статус.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        // Главное окно сохраняет проверенные значения после подтверждения диалога.
        EquipmentName = name;
        Quantity = quantity;
        EquipmentStatus = status;
        DialogResult = true;
    }
}
