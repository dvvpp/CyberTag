using CyberTag.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Web.Pages;

public sealed class IndexModel(CyberTagDbContext db) : PageModel
{
    public IReadOnlyList<NewsCard> Items { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Items = await NewsCard.Latest(db).Take(3).ToListAsync();
    }
}
