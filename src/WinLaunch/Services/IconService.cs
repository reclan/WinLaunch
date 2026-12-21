using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace WinLaunch.Services;

public sealed class IconService(LauncherStore store) : IIconService
{
    private readonly Dictionary<string, ImageSource> cache = new(StringComparer.OrdinalIgnoreCase);
    public void Clear() => cache.Clear();
    public async Task<ImageSource?> LoadAsync(LauncherItem item)
    {
        try
        {
            var custom = store.ResolveIcon(item);
            var path = custom ?? store.ResolveApplication(item);
            if (item.IsFolder && custom == null) return null;
            if (cache.TryGetValue(path, out var cached)) return cached;
            if (custom != null && File.Exists(custom))
            {
                using var stream = await (await StorageFile.GetFileFromPathAsync(Path.GetFullPath(custom))).OpenReadAsync();
                var bitmap = new BitmapImage { DecodePixelWidth = 128 };
                await bitmap.SetSourceAsync(stream);
                return cache[path] = bitmap;
            }
            StorageItemThumbnail? thumbnail = null;
            if (File.Exists(path)) thumbnail = await (await StorageFile.GetFileFromPathAsync(path)).GetThumbnailAsync(ThumbnailMode.SingleItem, 128, ThumbnailOptions.UseCurrentScale);
            else if (Directory.Exists(path)) thumbnail = await (await StorageFolder.GetFolderFromPathAsync(path)).GetThumbnailAsync(ThumbnailMode.SingleItem, 128);
            if (thumbnail == null) return null;
            using (thumbnail)
            {
                var bitmap = new BitmapImage(); await bitmap.SetSourceAsync(thumbnail);
                return cache[path] = bitmap;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return null; }
    }
}
