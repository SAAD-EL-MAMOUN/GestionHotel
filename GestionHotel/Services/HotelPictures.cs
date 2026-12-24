using GestionHotel.Data;
using GestionHotel.Models;
using SkiaSharp;

namespace GestionHotel;

public sealed class HotelPictures(IWebHostEnvironment environment, ITenantContext tenant)
{
    public async Task Update(IGallery item, IFormCollection form, HotelContext db)
    {
        var original = item.Photos();
        var updated = new List<string>();
        var created = new List<string>();
        var cover = form["cover"].ToString();
        async Task<string> Upload(IFormFile file)
        {
            var url = await Save(file);
            created.Add(url);
            return url;
        }
        try
        {
            for (int i = 0; i < original.Count; i++)
            {
                if (form["remove"].Contains(i.ToString()))
                    continue;
                var file = form.Files.GetFile($"replace{i}");
                var url = file == null ? original[i] : await Upload(file);
                if (cover == i.ToString())
                    updated.Insert(0, url);
                else
                    updated.Add(url);
            }
            foreach (var file in form.Files.GetFiles("photo"))
                updated.Add(await Upload(file));
            item.ImageUrl = updated.FirstOrDefault();
            item.ExtraPhotos = updated.Skip(1).ToList();
            await db.SaveChangesAsync();
        }
        catch
        {
            foreach (var path in created)
                Remove(path);
            throw;
        }
        foreach (var path in original.Except(updated))
            Remove(path);
    }

    private void Remove(string url)
    {
        var file = Path.GetFileName(url);
        if (
            url == $"/uploads/{tenant.TenantId}/{file}"
            && Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out _)
            && file.EndsWith(".jpg")
        )
            File.Delete(Path.Combine(environment.WebRootPath, url[1..]));
    }

    private async Task<string> Save(IFormFile file)
    {
        if (tenant.TenantId <= 0 || file.Length is <= 0 or > 5242880)
            throw new InvalidDataException();

        using var stream = file.OpenReadStream();
        using var codec = SKCodec.Create(stream);
        if (
            codec == null
            || codec.EncodedFormat
                is not (
                    SKEncodedImageFormat.Jpeg
                    or SKEncodedImageFormat.Png
                    or SKEncodedImageFormat.Webp
                )
            || (long)codec.Info.Width * codec.Info.Height > 24000000
        )
            throw new InvalidDataException();

        using var image = new SKBitmap(codec.Info.Width, codec.Info.Height);
        if (codec.GetPixels(image.Info, image.GetPixels()) != SKCodecResult.Success)
            throw new InvalidDataException();

        var folder = $"uploads/{tenant.TenantId}";
        var path = Path.Combine(environment.WebRootPath, folder);
        Directory.CreateDirectory(path);
        var name = $"{Guid.NewGuid():N}.jpg";
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 88);
        await File.WriteAllBytesAsync(Path.Combine(path, name), data.ToArray());
        return $"/{folder}/{name}";
    }
}
