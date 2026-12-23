using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace HourBasket.App.Services;

/// <summary>Loads each app's own icon from its executable, once.</summary>
public static class IconCache
{
    private const uint Size = 48;

    private static readonly Dictionary<string, Task<BitmapImage?>> Icons = new(StringComparer.OrdinalIgnoreCase);

    public static Task<BitmapImage?> GetAsync(string path)
    {
        if (!Icons.TryGetValue(path, out var icon))
        {
            Icons[path] = icon = LoadAsync(path);
        }

        return icon;
    }

    private static async Task<BitmapImage?> LoadAsync(string path)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, Size);
            if (thumbnail is null)
            {
                return null;
            }

            var image = new BitmapImage();
            await image.SetSourceAsync(thumbnail);
            return image;
        }
        catch (Exception)
        {
            // The app was removed or its folder can't be read. A general icon is shown instead.
            return null;
        }
    }
}
