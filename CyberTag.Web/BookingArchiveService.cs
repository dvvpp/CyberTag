using CyberTag.Data;

namespace CyberTag.Web;

public sealed class BookingArchiveService(ILogger<BookingArchiveService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        do
        {
            try
            {
                BookingArchive.RemoveExpired(DateTime.Now);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Не удалось обновить архив проведённых игр.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
