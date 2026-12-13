using System.ComponentModel.DataAnnotations;

namespace CyberTag.Data;

// Общие модели используют и сайт, и приложение склада.
public sealed class User
{
    public int Id { get; set; }
    [MaxLength(40)] public string Login { get; set; } = "";
    [MaxLength(120)] public string Password { get; set; } = "";
    [MaxLength(20)] public string Role { get; set; } = Roles.Client;
    [MaxLength(100)] public string FullName { get; set; } = "";
    [MaxLength(16)] public string Phone { get; set; } = "";
}

public sealed class Equipment
{
    public int Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    public int Quantity { get; set; }
    [MaxLength(30)] public string Status { get; set; } = EquipmentStatuses.Available;
}

public sealed class Booking
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime BookingDate { get; set; }
    public int DurationHours { get; set; } = 1;
    public DateTime EndTime => BookingDate.AddHours(DurationHours);
    public int PlayersCount { get; set; }
    public long TotalPriceRubles { get; set; }
    [MaxLength(500)] public string Comment { get; set; } = "";
    public DateTime? CompletedAt { get; set; }
    [MaxLength(30)] public string Status { get; set; } = BookingStatuses.Pending;
}

// История для отчётов хранит только показатели игры без данных клиента.
public sealed class CompletedBookingRecord
{
    public int Id { get; set; }
    public DateTime BookingDate { get; set; }
    public int DurationHours { get; set; }
    public int PlayersCount { get; set; }
    public long TotalPriceRubles { get; set; }
}

public sealed class News
{
    public int Id { get; set; }
    [MaxLength(160)] public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime Date { get; set; }
}

public static class Roles
{
    public const string Admin = "Админ";
    public const string Technician = "Техник";
    public const string Client = "Клиент";
}

public static class EquipmentStatuses
{
    public const string Available = "В наличии";
    public const string Repair = "В ремонте";
    public const string Service = "На обслуживании";
}

public static class BookingStatuses
{
    public const string Pending = "Ожидает подтверждения";
    public const string Confirmed = "Подтверждена";
    public const string Rejected = "Отклонена";
    public const string Cancelled = "Отменена";
    public const string Completed = "Проведена";
}

public static class BookingTariff
{
    public const int RublesPerPlayer = 600;

    public static long Total(int playersCount, int durationHours) =>
        (long)playersCount * durationHours * RublesPerPlayer;
}
