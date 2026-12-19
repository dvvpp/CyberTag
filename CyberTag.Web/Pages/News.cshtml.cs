using CyberTag.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Web.Pages;

// В списке загружаем только сведения о наличии фото. Сам снимок браузер запросит отдельно.
public sealed record NewsCard(int Id, string Title, string Text, DateTime Date, bool HasPhoto)
{
    public static IQueryable<NewsCard> Latest(CyberTagDbContext db) =>
        db.News.AsNoTracking().OrderByDescending(item => item.Date).ThenByDescending(item => item.Id)
            .Select(item => new NewsCard(item.Id, item.Title, item.Text, item.Date, item.Photo != null));
}

public sealed class NewsModel(CyberTagDbContext db) : PageModel
{
    public IReadOnlyList<NewsCard> Items { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Items = await NewsCard.Latest(db).ToListAsync();
    }

    public async Task<IActionResult> OnGetPhotoAsync(int id)
    {
        var data = await db.News.Where(item => item.Id == id).Select(item => item.Photo).SingleOrDefaultAsync();
        Response.Headers.CacheControl = "no-cache";
        return data == null ? NotFound() : File(data, "image/jpeg");
    }
}
