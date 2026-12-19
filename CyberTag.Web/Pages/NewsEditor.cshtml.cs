using System.ComponentModel.DataAnnotations;
using CyberTag.Data;
using SkiaSharp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CyberTag.Web.Pages;

// Проверка роли распространяется и на открытие редактора, и на все POST-запросы.
[Authorize(Roles = Roles.Admin)]
public sealed class NewsEditorModel(CyberTagDbContext db) : PageModel
{
    [BindProperty, Required(ErrorMessage = "Напишите заголовок.")]
    [StringLength(160, ErrorMessage = "Заголовок не должен превышать 160 символов.")]
    public string Title { get; set; } = "";

    [BindProperty, Required(ErrorMessage = "Добавьте текст новости.")]
    [StringLength(4000, ErrorMessage = "Текст не должен превышать 4000 символов.")]
    public string Body { get; set; } = "";

    [BindProperty(SupportsGet = true)] public int? Id { get; set; }
    [BindProperty] public IFormFile? Photo { get; set; }
    [BindProperty] public bool RemovePhoto { get; set; }
    public bool HasPhoto { get; private set; }
    public bool Deleting { get; private set; }

    public async Task<IActionResult> OnGetAsync(bool delete)
    {
        if (!ModelState.IsValid || (delete && Id == null)) return BadRequest();
        if (Id == null) return Page();
        var article = await db.News.FindAsync(Id.Value);
        if (article == null) return NotFound();
        Title = article.Title;
        Body = article.Text;
        HasPhoto = article.Photo != null;
        Deleting = delete;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var article = Id is int id ? await db.News.FindAsync(id) : new News { Date = DateTime.Now };
        if (article == null) return NotFound();
        HasPhoto = article.Photo != null;
        if (!ModelState.IsValid) return Page();

        if (Photo != null)
        {
            var bytes = await ReadPhotoAsync(Photo);
            if (bytes == null)
            {
                ModelState.AddModelError(nameof(Photo), "Выберите исправное фото JPG, PNG или WebP до 5 МБ и 25 мегапикселей.");
                return Page();
            }
            article.Photo = bytes;
        }
        else if (RemovePhoto)
        {
            article.Photo = null;
        }
        article.Title = Title.Trim();
        article.Text = Body.Trim();
        if (Id == null) db.News.Add(article);
        await db.SaveChangesAsync();
        TempData["NewsMessage"] = Id == null ? "Новость опубликована." : "Изменения сохранены.";
        return RedirectToPage("/News");
    }

    // Проверяем содержимое файла и сохраняем компактную копию без метаданных.
    private static async Task<byte[]?> ReadPhotoAsync(IFormFile file)
    {
        if (file.Length is <= 0 or > 5 * 1024 * 1024) return null;
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream);
        stream.Position = 0;
        using var codec = SKCodec.Create(stream);
        if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg
            or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)) return null;

        int width = codec.Info.Width, height = codec.Info.Height;
        if (width <= 0 || height <= 0 || (long)width * height > 25_000_000) return null;
        using var source = new SKBitmap(width, height);
        if (codec.GetPixels(source.Info, source.GetPixels()) != SKCodecResult.Success) return null;

        // Учитываем поворот камеры телефона до удаления метаданных.
        var origin = codec.EncodedOrigin;
        var angle = origin switch
        {
            SKEncodedOrigin.RightTop or SKEncodedOrigin.LeftTop => 90,
            SKEncodedOrigin.BottomRight or SKEncodedOrigin.BottomLeft => 180,
            SKEncodedOrigin.LeftBottom or SKEncodedOrigin.RightBottom => 270,
            _ => 0
        };
        var mirror = origin is SKEncodedOrigin.TopRight or SKEncodedOrigin.BottomLeft
            or SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightBottom;
        float scale = Math.Min(1f, 1600f / Math.Max(width, height));
        int w = Math.Max(1, (int)Math.Round(width * scale));
        int h = Math.Max(1, (int)Math.Round(height * scale));
        using var cover = angle is 90 or 270 ? new SKBitmap(h, w) : new SKBitmap(w, h);
        using var canvas = new SKCanvas(cover);
        canvas.Clear(SKColors.White);
        canvas.Translate(cover.Width / 2f, cover.Height / 2f);
        if (mirror) canvas.Scale(-1, 1);
        canvas.RotateDegrees(angle);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, SKRect.Create(-w / 2f, -h / 2f, w, h), new SKSamplingOptions(SKFilterMode.Linear));
        using var result = cover.Encode(SKEncodedImageFormat.Jpeg, 87);
        return result?.ToArray();
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        if (Id == null) return BadRequest();
        var article = await db.News.FindAsync(Id.Value);
        if (article == null) return NotFound();
        db.News.Remove(article);
        await db.SaveChangesAsync();
        TempData["NewsMessage"] = "Новость удалена.";
        return RedirectToPage("/News");
    }
}
