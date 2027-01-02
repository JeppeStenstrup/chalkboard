using System.Text;
using Chalkboard.Core.Dna;
using Microsoft.Extensions.Caching.Memory;
using SkiaSharp;
using Svg.Skia;
using Svg.Skia.TypefaceProviders;

namespace Chalkboard.Web.Http;

/// <summary>
/// Rasterizes 1200x630 SVG share cards into PNG bytes using Svg.Skia + SkiaSharp,
/// explicitly mapping DejaVu Sans / DejaVu Sans Mono TTFs (regular + bold) so
/// SkiaSharp.NativeAssets.Linux.NoDependencies renders crisp sans-serif typography
/// even without fontconfig.
/// </summary>
public sealed class ShareCardPngRasterizer(IMemoryCache cache)
{
    private static readonly MemoryCacheEntryOptions CacheOptions = new()
    {
        SlidingExpiration = TimeSpan.FromMinutes(10),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30)
    };

    private static readonly Lazy<LoadedFontTypefaceProvider?> FontProvider = new(LoadedFontTypefaceProvider.TryCreate);
    private static readonly SemaphoreSlim RenderGate = new(2, 2);

    public byte[] GetOrRenderPng(string cacheKey, Func<string> svgFactory)
    {
        var versionedKey = $"v{ShareCardSvgRenderer.RenderVersion}:{cacheKey}";
        if (cache.TryGetValue<byte[]>(versionedKey, out var cached) && cached is not null)
            return cached;

        var svgXml = svgFactory();
        RenderGate.Wait();
        byte[] pngBytes;
        try
        {
            if (cache.TryGetValue<byte[]>(versionedKey, out cached) && cached is not null)
                return cached;

            pngBytes = RasterizeSvgToPng(svgXml, 1200, 630);
            cache.Set(versionedKey, pngBytes, CacheOptions);
        }
        finally
        {
            RenderGate.Release();
        }
        return pngBytes;
    }

    private static byte[] RasterizeSvgToPng(string svgXml, int width, int height)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(svgXml));
        using var svg = new SKSvg();

        if (svg.Settings.TypefaceProviders is not null && FontProvider.Value is { } provider)
        {
            svg.Settings.TypefaceProviders.Insert(0, provider);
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

    private sealed class LoadedFontTypefaceProvider(
        SKTypeface? sansRegular,
        SKTypeface? sansBold,
        SKTypeface? monoRegular,
        SKTypeface? monoBold) : ITypefaceProvider
    {
        public static LoadedFontTypefaceProvider? TryCreate()
        {
            var sansReg = LoadFirst(
                "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
                "/usr/share/fonts/TTF/DejaVuSans.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf");
            var sansBld = LoadFirst(
                "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
                "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf");
            var monoReg = LoadFirst(
                "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf",
                "/usr/share/fonts/TTF/DejaVuSansMono.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationMono-Regular.ttf");
            var monoBld = LoadFirst(
                "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf",
                "/usr/share/fonts/TTF/DejaVuSansMono-Bold.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationMono-Bold.ttf");

            if (sansReg is null && sansBld is null && monoReg is null && monoBld is null)
                return null;

            return new LoadedFontTypefaceProvider(sansReg, sansBld, monoReg, monoBld);
        }

        public SKTypeface? FromFamilyName(
            string fontFamily,
            SKFontStyleWeight fontWeight,
            SKFontStyleWidth fontWidth,
            SKFontStyleSlant fontSlant)
        {
            var isBold = (int)fontWeight >= (int)SKFontStyleWeight.SemiBold;
            var isMono = !string.IsNullOrWhiteSpace(fontFamily)
                && fontFamily.Contains("mono", StringComparison.OrdinalIgnoreCase);

            if (isMono)
            {
                return isBold
                    ? (monoBold ?? monoRegular ?? sansBold ?? sansRegular)
                    : (monoRegular ?? sansRegular);
            }

            return isBold
                ? (sansBold ?? sansRegular)
                : (sansRegular ?? sansBold);
        }

        private static SKTypeface? LoadFirst(params string[] paths)
        {
            foreach (var path in paths)
            {
                if (!File.Exists(path))
                    continue;
                try
                {
                    var tf = SKTypeface.FromFile(path);
                    if (tf is not null)
                        return tf;
                }
                catch
                {
                    // Try next candidate path.
                }
            }
            return null;
        }
    }
}
