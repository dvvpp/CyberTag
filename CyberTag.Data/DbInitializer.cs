using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Data;

public static class DbInitializer
{
    public static void Initialize()
    {
        var path = CyberTagDbContext.DatabasePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Один процесс создаёт и заполняет файл, пока второй ждёт окончания инициализации.
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())));
        using var mutex = new Mutex(false, $@"Local\CyberTag-{key}");
        try
        {
            mutex.WaitOne();
        }
        catch (AbandonedMutexException)
        {
            // После аварийного выхода предыдущего процесса мьютекс уже получен.
        }

        try
        {
            using var db = new CyberTagDbContext();
            db.Database.EnsureCreated();
            using var transaction = db.Database.BeginTransaction();
            var version = db.Database.SqlQueryRaw<long>("PRAGMA user_version").ToList().Single();
            if (version < 2)
                EnsureBookingPrices(db);
            if (version < 3 && !HasBookingColumn(db, "DurationHours"))
                db.Database.ExecuteSqlRaw("ALTER TABLE Bookings ADD COLUMN DurationHours INTEGER NOT NULL DEFAULT 1");
            if (version < 4)
                EnsureBookingDetails(db);
            if (version < 5 && !HasBookingColumn(db, "BirthdayDiscount"))
                db.Database.ExecuteSqlRaw("ALTER TABLE Bookings ADD COLUMN BirthdayDiscount INTEGER NOT NULL DEFAULT 0");
            if (version < 6 && !HasColumn(db, "News", "Photo"))
                db.Database.ExecuteSqlRaw("ALTER TABLE News ADD COLUMN Photo BLOB NULL");
            if (!db.Users.Any() && !db.Equipment.Any() && !db.Bookings.Any() && !db.News.Any()
                && !db.CompletedBookingRecords.Any())
            {
                var admin = new User
                {
                    Login = "admin", Password = Passwords.Hash("admin"), Role = Roles.Admin, FullName = "Админ"
                };
                var client = new User
                {
                    Login = "client", Password = Passwords.Hash("client"), Role = Roles.Client,
                    FullName = "Клиент Иван", Phone = "+79000000001"
                };
                db.Users.AddRange(admin, client);
                db.Equipment.AddRange(
                    new Equipment { Name = "Бластер CYBERTAG", Quantity = 10 },
                    new Equipment { Name = "Жилет арена", Quantity = 10 },
                    new Equipment { Name = "Зарядная станция", Quantity = 2, Status = EquipmentStatuses.Repair });
                var today = DateTime.Today;
                db.Bookings.AddRange(
                    new Booking { User = client, BookingDate = today.AddDays(2).AddHours(16), PlayersCount = 6,
                        TotalPriceRubles = BookingTariff.Total(today.AddDays(2), 6, 1) },
                    new Booking
                    {
                        User = client, BookingDate = today.AddDays(5).AddHours(18), PlayersCount = 10,
                        Status = BookingStatuses.Confirmed, TotalPriceRubles = BookingTariff.Total(today.AddDays(5), 10, 1)
                    },
                    new Booking
                    {
                        User = client, BookingDate = today.AddDays(-1).AddHours(16), DurationHours = 2,
                        PlayersCount = 8, Status = BookingStatuses.Completed,
                        CompletedAt = today.AddDays(-1).AddHours(18), TotalPriceRubles = BookingTariff.Total(today.AddDays(-1), 8, 2)
                    });
                db.News.AddRange(
                    new News
                    {
                        Title = "Новый сценарий на арене", Date = today.AddDays(-2),
                        Text = "Попробуйте «Захват базы». Координируйте действия с командой, защищайте свою точку и набирайте очки за контроль центра."
                    },
                    new News
                    {
                        Title = "Первая игра в лазертаг", Date = today.AddDays(-7),
                        Text = "Перед раундом инструктор объяснит правила, поможет настроить жилет и покажет, как обращаться с бластером."
                    },
                    new News
                    {
                        Title = "Командные игры по выходным", Date = today.AddDays(-14),
                        Text = "Соберите друзей и выберите удобное время в личном кабинете. На арене можно сыграть несколько раундов с разными сценариями."
                    });
                db.SaveChanges();
            }

            if (version < 1)
                ExpandStarterInventory(db);
            if (version < 6)
                db.Database.ExecuteSqlRaw("PRAGMA user_version = 6");
            transaction.Commit();
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static void EnsureBookingPrices(CyberTagDbContext db)
    {
        // EnsureCreated добавляет цену в новую базу. Для существующей добавляем колонку и рассчитываем суммы.
        if (!HasBookingColumn(db, "TotalPriceRubles"))
            db.Database.ExecuteSqlRaw("ALTER TABLE Bookings ADD COLUMN TotalPriceRubles INTEGER NOT NULL DEFAULT 0");

        db.Database.ExecuteSqlInterpolated(
            $"UPDATE Bookings SET TotalPriceRubles = PlayersCount * {BookingTariff.Weekday} WHERE TotalPriceRubles = 0");
    }

    private static void EnsureBookingDetails(CyberTagDbContext db)
    {
        if (!HasColumn(db, "Users", "Phone"))
            db.Database.ExecuteSqlRaw("ALTER TABLE Users ADD COLUMN Phone TEXT NOT NULL DEFAULT ''");
        if (!HasBookingColumn(db, "Comment"))
            db.Database.ExecuteSqlRaw("ALTER TABLE Bookings ADD COLUMN Comment TEXT NOT NULL DEFAULT ''");
        if (!HasBookingColumn(db, "CompletedAt"))
            db.Database.ExecuteSqlRaw("ALTER TABLE Bookings ADD COLUMN CompletedAt TEXT NULL");

        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS CompletedBookingRecords (
                Id INTEGER NOT NULL PRIMARY KEY,
                BookingDate TEXT NOT NULL,
                DurationHours INTEGER NOT NULL,
                PlayersCount INTEGER NOT NULL,
                TotalPriceRubles INTEGER NOT NULL
            )
            """);
    }

    private static bool HasBookingColumn(CyberTagDbContext db, string column) => HasColumn(db, "Bookings", column);

    private static bool HasColumn(CyberTagDbContext db, string table, string column) =>
        db.Database.SqlQuery<long>($"SELECT COUNT(*) FROM pragma_table_info({table}) WHERE name = {column}")
            .ToList().Single() != 0;

    private static void ExpandStarterInventory(CyberTagDbContext db)
    {
        var inventory = db.Equipment.ToList();
        foreach (var item in inventory.Where(item => item.Quantity == 10 &&
                     item.Status == EquipmentStatuses.Available && item.Name is "Бластер CYBERTAG" or "Жилет арена"))
            item.Quantity = 32;

        var additionalItems = new[]
        {
            new Equipment { Name = "Пульт инструктора", Quantity = 4 },
            new Equipment { Name = "База для игровых сценариев", Quantity = 6 },
            new Equipment { Name = "Переносной датчик попаданий", Quantity = 12 },
            new Equipment { Name = "Комплект аккумуляторов", Quantity = 40 },
            new Equipment { Name = "Зарядный модуль на 12 портов", Quantity = 5 },
            new Equipment { Name = "Световой маяк арены", Quantity = 8, Status = EquipmentStatuses.Service }
        };
        db.Equipment.AddRange(additionalItems.Where(item => !inventory.Any(existing => existing.Name == item.Name)));
        db.SaveChanges();
    }
}
