using Microsoft.EntityFrameworkCore;

namespace CyberTag.Data;

public static class BookingArchive
{
    public static int RemoveExpired(DateTime now)
    {
        using var db = new CyberTagDbContext();
        using var transaction = db.Database.BeginTransaction();
        var earliestPossibleExpiry = now.AddDays(-28);
        var expired = db.Bookings
            .Where(booking => booking.Status == BookingStatuses.Completed &&
                (booking.CompletedAt ?? booking.BookingDate) <= earliestPossibleExpiry)
            .AsEnumerable()
            .Where(booking => (booking.CompletedAt ?? booking.EndTime).AddMonths(1) <= now)
            .ToList();

        // Переносим показатели и удаляем бронь в одной транзакции SQLite.
        db.CompletedBookingRecords.AddRange(expired.Select(booking => new CompletedBookingRecord
        {
            Id = booking.Id,
            BookingDate = booking.BookingDate,
            DurationHours = booking.DurationHours,
            PlayersCount = booking.PlayersCount,
            TotalPriceRubles = booking.TotalPriceRubles
        }));
        db.Bookings.RemoveRange(expired);
        db.SaveChanges();
        transaction.Commit();
        return expired.Count;
    }
}
