using System.Text;
using Microsoft.Extensions.Caching.Memory;
using SkiaSharp;
using Svg.Skia;
using Svg.Skia.TypefaceProviders;

namespace Chalkboard.Web.Http;

/// <summary>
/// Rasterizes 1200x630 SVG share cards into PNG bytes using Svg.Skia + SkiaSharp,
/// explicitly loading DejaVu Sans / DejaVu Sans Mono TTFs so SkiaSharp.NativeAssets.Linux.NoDependencies
/// renders crisp sans-serif typography even without fontconfig.
/// </summary>
public sealed class ShareCardPngRasterizer(IMemoryCache cache)
{
    private static readonly MemoryCacheEntryOptions CacheOptions = new()
    {
        SlidingExpiration = TimeSpan.FromMinutes(10),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30)
    };

    private static readonly Lazy<IReadOnlyList<ITypefaceProvider>> FontProviders = new(LoadFontProviders);

    public byte[] GetOrRenderPng(string cacheKey, Func<string> svgFactory)
    {
        var versionedKey = $"v2:{cacheKey}";
        if (cache.TryGetValue<byte[]>(versionedKey, out var cached) && cached is not null)
            return cached;

        var svgXml = svgFactory();
        var pngBytes = RasterizeSvgToPng(svgXml, 1200, 630);
        cache.Set(versionedKey, pngBytes, CacheOptions);
        return pngBytes;
    }

    private static byte[] RasterizeSvgToPng(string svgXml, int width, int height)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(svgXml));
        using var svg = new SKSvg();

        if (svg.Settings.TypefaceProviders is not null && FontProviders.Value.Count > 0)
        {
            for (int i = FontProviders.Value.Count - 1; i >= 0; i--)
            {
                svg.Settings.TypefaceProviders.Insert(0, FontProviders.Value[i]);
            }
        }

        svg.Load(stream);

        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(0x0b, 0x11, 0x20));

        if (svg.Picture is { } picture)
        {
            var bounds = picture.CullRect;
            if (bounds.Width > 0 && bounds.Height > 0)
            {
                var scaleX = width / bounds.Width;
                var scaleY = height / bounds.Height;
                var scale = Math.Min(scaleX, scaleY);
                var dx = (width - bounds.Width * scale) / 2f;
                var dy = (height - bounds.Height * scale) / 2f;
                canvas.Translate(dx, dy);
                canvas.Scale(scale);
            }

            canvas.DrawPicture(picture);
        }

        canvas.Flush();
        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 95)
            ?? throw new InvalidOperationException("Failed to encode share card PNG.");
        return encoded.ToArray();
    }

    private static IReadOnlyList<ITypefaceProvider> LoadFontProviders()
    {
        var candidates = new[]
        {
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf",
            "/usr/share/fonts/TTF/DejaVuSans.ttf",
            "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf",
            "/usr/share/fonts/TTF/DejaVuSansMono.ttf",
            "/usr/share/fonts/TTF/DejaVuSansMono-Bold.ttf"
        };

        var providers = new List<ITypefaceProvider>();
        foreach (var path in candidates)
        {
            if (!File.Exists(path))
                continue;

            try
            {
                providers.Add(new CustomTypefaceProvider(path));
            }
            catch
            {
                // Ignore unreadable system font and fall back cleanly.
            }
        }

        return providers;
    }
}
