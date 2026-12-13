using CyberTag.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Web.Pages;

public sealed class IndexModel(CyberTagDbContext db) : PageModel
{
    public IReadOnlyList<News> Items { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Items = await db.News.AsNoTracking().OrderByDescending(item => item.Date)
            .ThenByDescending(item => item.Id).Take(3).ToListAsync();
    }
}
