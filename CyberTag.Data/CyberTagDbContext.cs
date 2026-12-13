using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Data;

public sealed class CyberTagDbContext : DbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<CompletedBookingRecord> CompletedBookingRecords => Set<CompletedBookingRecord>();
    public DbSet<News> News => Set<News>();

    // Абсолютный путь одинаков для обоих приложений при запуске от одного пользователя Windows.
    public static string DatabasePath { get; } = ResolveDatabasePath();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            ForeignKeys = true
        };
        options.UseSqlite(connection.ToString());
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(user => user.Login).IsUnique();
        model.Entity<CompletedBookingRecord>().Property(record => record.Id).ValueGeneratedNever();
        model.Entity<Booking>().HasOne(booking => booking.User)
            .WithMany().HasForeignKey(booking => booking.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static string ResolveDatabasePath()
    {
        var configured = Environment.GetEnvironmentVariable("CYBERTAG_DB_PATH");
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.GetFullPath(configured);

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CyberTag", "cybertag.db");
    }
}
