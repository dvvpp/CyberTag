using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using CyberTag.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Web.Pages;

[Authorize]
public sealed class CabinetModel(CyberTagDbContext db) : PageModel
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 24;
    private const int FirstHour = 12;
    public const int MaxHours = 4;
    private const int ClosingHour = 22;
    private const int DaysPerWeek = 7;
    private const int BookingDays = 28;
    private const string SlotFormat = "yyyy-MM-dd'T'HH:mm";

    [BindProperty] public BookingInput Input { get; set; } = new();
    [BindProperty(SupportsGet = true)] public DateTime? Day { get; set; }
    [BindProperty(SupportsGet = true)] public int Week { get; set; }
    [BindProperty(SupportsGet = true)] public int Hours { get; set; } = 1;
    [BindProperty(SupportsGet = true)] public int? Players { get; set; }

    [BindProperty(SupportsGet = true)] public bool Birthday { get; set; }

    public string FullName { get; private set; } = "";
    public IReadOnlyList<Booking> Bookings { get; private set; } = [];
    public IReadOnlyList<CalendarDay> Calendar { get; private set; } = [];
    public CalendarDay SelectedDay { get; private set; } = null!;
    public DateTime Now { get; private set; }
    public bool HasNextWeek => Week < BookingDays / DaysPerWeek - 1;

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await FindCurrentUserAsync();
        if (user is null)
            return SignOutAndRedirect();

        if (Players is >= MinPlayers and <= MaxPlayers)
            Input.PlayersCount = Players;
        await LoadCabinetAsync(user, DateTime.Now);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await FindCurrentUserAsync();
        if (user is null)
            return SignOutAndRedirect();

        var now = DateTime.Now;
        if (Hours is < 1 or > MaxHours)
            ModelState.AddModelError(nameof(Hours), "Выберите длительность от 1 до 4 часов.");

        if (ModelState.IsValid)
        {
            if (!DateTime.TryParseExact(Input.Slot, SlotFormat, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var start) || !IsBookable(start, now, Hours))
            {
                ModelState.AddModelError("Input.Slot", "Выберите свободную дату и время в календаре.");
            }
            else if (await ReserveAsync(user.Id, start))
            {
                TempData["BookingMessage"] = "Заявка на игру отправлена.";
                return RedirectToPage(new { week = (start.Date - now.Date).Days / DaysPerWeek, day = DayKey(start), hours = Hours, players = Input.PlayersCount });
            }
            else
            {
                ModelState.AddModelError("Input.Slot", "Этот интервал уже занят. Выберите другое время.");
            }
        }

        await LoadCabinetAsync(user, now);
        return Page();
    }

    public async Task<IActionResult> OnPostCancelAsync(int bookingId)
    {
        var user = await FindCurrentUserAsync();
        if (user is null)
            return SignOutAndRedirect();

        // Проверяем владельца, время и статус в том же запросе, который отменяет бронь.
        var now = DateTime.Now;
        var changed = await db.Bookings.Where(item => item.Id == bookingId && item.UserId == user.Id &&
                item.BookingDate > now &&
                (item.Status == BookingStatuses.Pending || item.Status == BookingStatuses.Confirmed))
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.Status, BookingStatuses.Cancelled));

        if (changed == 1)
            TempData["BookingMessage"] = "Бронь отменена. Время снова доступно в календаре.";
        else
            TempData["BookingError"] = "Эту бронь уже нельзя отменить.";

        return RedirectToPage(new { week = Week, day = Day is DateTime day ? DayKey(day) : null, hours = Hours, players = Players });
    }

    public IActionResult OnPostLogout() => SignOutAndRedirect();

    public bool CanCancel(Booking booking) => booking.BookingDate > Now &&
        booking.Status is BookingStatuses.Pending or BookingStatuses.Confirmed;

    public long? PreviewPrice =>
        Input.PlayersCount is int players && players >= MinPlayers && players <= MaxPlayers &&
        (!ModelState.TryGetValue("Input.PlayersCount", out var field) || field.Errors.Count == 0)
            ? BookingTariff.Total(SelectedDay.Date, players, Hours, Birthday)
            : null;

    public static string FormatRubles(long price) => $"{price:N0} ₽";

    public static string DayKey(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static string SlotKey(DateTime slot) => slot.ToString(SlotFormat, CultureInfo.InvariantCulture);

    public static string HourLabel(int hours) => hours == 1 ? "1 час" : $"{hours} часа";

    private static bool IsBookable(DateTime start, DateTime now, int hours) =>
        start > now && start < now.Date.AddDays(BookingDays) &&
        start.TimeOfDay.Ticks % TimeSpan.TicksPerHour == 0 &&
        start.Hour >= FirstHour && start.Hour + hours <= ClosingHour;

    private async Task<bool> ReserveAsync(int userId, DateTime start)
    {
        // SQLite проверяет пересечение и записывает заявку одной операцией, даже при одновременных запросах.
        var pending = BookingStatuses.Pending;
        var confirmed = BookingStatuses.Confirmed;
        var players = Input.PlayersCount!.Value;
        var price = BookingTariff.Total(start, players, Hours, Birthday);
        var end = start.AddHours(Hours);
        var comment = Input.Comment?.Trim() ?? "";
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Bookings (UserId, BookingDate, PlayersCount, DurationHours, TotalPriceRubles, Status, Comment, BirthdayDiscount)
            SELECT {userId}, {start}, {players}, {Hours}, {price}, {pending}, {comment}, {Birthday}
            WHERE NOT EXISTS (
                SELECT 1 FROM Bookings
                WHERE Status IN ({pending}, {confirmed})
                    AND BookingDate < {end}
                    AND julianday(BookingDate, '+' || DurationHours || ' hours') > julianday({start})
            )
            """);
        return changed == 1;
    }

    private SignOutResult SignOutAndRedirect() =>
        SignOut(new AuthenticationProperties { RedirectUri = Url.Page("/Index") });

    private async Task<User?> FindCurrentUserAsync()
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return null;

        return await db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id);
    }

    private async Task LoadCabinetAsync(User user, DateTime now)
    {
        Now = now;
        FullName = user.FullName;
        Bookings = await db.Bookings.AsNoTracking().Where(item => item.UserId == user.Id)
            .OrderByDescending(item => item.BookingDate).ThenByDescending(item => item.Id).ToListAsync();

        Hours = Hours is >= 1 and <= MaxHours ? Hours : 1;
        Week = Math.Clamp(Week, 0, BookingDays / DaysPerWeek - 1);
        var firstDay = now.Date.AddDays(Week * DaysPerWeek);
        var lastDay = firstDay.AddDays(DaysPerWeek);
        var earliest = firstDay.AddHours(-MaxHours);

        // Свободное начало означает, что ни одна бронь не пересекает весь выбранный интервал.
        var reserved = await db.Bookings.AsNoTracking()
            .Where(item => (item.Status == BookingStatuses.Pending || item.Status == BookingStatuses.Confirmed)
                && item.BookingDate > earliest && item.BookingDate < lastDay)
            .Select(item => new { Start = item.BookingDate, item.DurationHours }).ToListAsync();

        Calendar = Enumerable.Range(0, DaysPerWeek).Select(offset =>
        {
            var date = firstDay.AddDays(offset);
            var slots = Enumerable.Range(FirstHour, ClosingHour - FirstHour).Select(hour => date.AddHours(hour))
                .Where(start => IsBookable(start, now, Hours) &&
                    !reserved.Any(other => other.Start < start.AddHours(Hours) &&
                        other.Start.AddHours(other.DurationHours) > start))
                .ToList();
            return new CalendarDay(date, slots);
        }).ToList();

        SelectedDay = Calendar.FirstOrDefault(item => item.Date == Day?.Date && item.Slots.Count > 0)
            ?? Calendar.FirstOrDefault(item => item.Slots.Count > 0)
            ?? Calendar[0];
    }

    public sealed record CalendarDay(DateTime Date, IReadOnlyList<DateTime> Slots);

    public sealed class BookingInput
    {
        [Required(ErrorMessage = "Выберите время игры.")]
        public string Slot { get; set; } = "";

        [Display(Name = "Количество игроков")]
        [Required(ErrorMessage = "Укажите количество игроков.")]
        [Range(MinPlayers, MaxPlayers, ErrorMessage = "Укажите целое число от {1} до {2}.")]
        public int? PlayersCount { get; set; } = 4;

        [Display(Name = "Комментарий к брони")]
        [StringLength(500, ErrorMessage = "Комментарий должен содержать не более 500 символов.")]
        public string? Comment { get; set; }
    }
}
