namespace CyberTag.Data;

public static class BookingTariff
{
    public const int Weekday = 600;
    public const int Weekend = 750;
    public const int Holiday = 900;
    public const int BirthdayPercent = 20;

    // Календарь арены. Если праздник пришёлся на выходной, действует праздничная цена.
    public static int Rate(DateTime day)
    {
        if ((day.Month, day.Day) is (1, <= 8) or (2, 23) or (3, 8)
            or (5, 1 or 9) or (6, 12) or (11, 4))
            return Holiday;

        return day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? Weekend : Weekday;
    }

    public static string Name(DateTime day) => Rate(day) switch
    {
        Holiday => "Праздничный день",
        Weekend => "Выходной день",
        _ => "Будний день"
    };

    public static long Total(DateTime day, int players, int hours, bool birthday = false)
    {
        var amount = (long)Rate(day) * players * hours;
        return birthday ? amount * (100 - BirthdayPercent) / 100 : amount;
    }
}
