using CyberTag.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CyberTag.Web.Pages;

public sealed class EquipmentModel(CyberTagDbContext db) : PageModel
{
    public IReadOnlyList<Equipment> Items { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Items = await db.Equipment.AsNoTracking().OrderBy(item => item.Id).ToListAsync();
    }
}
