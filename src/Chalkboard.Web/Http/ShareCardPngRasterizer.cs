using System.Text;
using Microsoft.Extensions.Caching.Memory;
using SkiaSharp;
using Svg.Skia;

namespace Chalkboard.Web.Http;

/// <summary>
/// Rasterizes 1200x630 SVG share cards into PNG bytes using Svg.Skia + SkiaSharp,
/// cached in memory so repeated Discord/Reddit/X social unfurls respond in sub-millisecond time.
/// </summary>
public sealed class ShareCardPngRasterizer(IMemoryCache cache)
{
    private static readonly MemoryCacheEntryOptions CacheOptions = new()
    {
        SlidingExpiration = TimeSpan.FromMinutes(10),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30)
    };

    public byte[] GetOrRenderPng(string cacheKey, Func<string> svgFactory)
    {
        if (cache.TryGetValue<byte[]>(cacheKey, out var cached) && cached is not null)
            return cached;

        var svgXml = svgFactory();
        var pngBytes = RasterizeSvgToPng(svgXml, 1200, 630);
        cache.Set(cacheKey, pngBytes, CacheOptions);
        return pngBytes;
    }

    private static byte[] RasterizeSvgToPng(string svgXml, int width, int height)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(svgXml));
        using var svg = new SKSvg();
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
}
