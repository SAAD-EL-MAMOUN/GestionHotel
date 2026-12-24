namespace GestionHotel.Models;

public interface IGallery
{
    string? ImageUrl { get; set; }
    List<string>? ExtraPhotos { get; set; }
}

public static class Gallery
{
    public static List<string> Photos(this IGallery item)
    {
        var photos = new List<string>();
        if (!string.IsNullOrEmpty(item.ImageUrl))
            photos.Add(item.ImageUrl);
        photos.AddRange(item.ExtraPhotos ?? []);
        return photos;
    }
}
