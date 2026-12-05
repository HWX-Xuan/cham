using System.Collections.Concurrent;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;

namespace Cham.App.Infrastructure;

/// <summary>Decodes flag PNGs once per size and hands the UI a frozen <see cref="ImageSource"/>.</summary>
public static class FlagImage
{
    private static readonly ConcurrentDictionary<string, ImageSource> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ImageSource? Load(string? relativePath, int decodeWidth)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        var full = Path.IsPathRooted(relativePath)
            ? relativePath
            : Path.Combine(AppContext.BaseDirectory, relativePath);

        return LoadFile(full, decodeWidth);
    }

    public static ImageSource? LoadFile(string? fullPath, int decodeWidth)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || !File.Exists(fullPath))
        {
            return null;
        }

        var key = $"{fullPath}|{decodeWidth}";
        return Cache.GetOrAdd(key, _ =>
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
            if (decodeWidth > 0)
            {
                bitmap.DecodePixelWidth = decodeWidth;
            }

            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        });
    }
}
