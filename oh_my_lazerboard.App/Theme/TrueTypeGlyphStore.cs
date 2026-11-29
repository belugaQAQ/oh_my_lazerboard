using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Text;
using SixLabors.Fonts;
using SixLabors.Fonts.Unicode;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Whiteboard.App.Theme
{
    /// <summary>
    /// On-demand TrueType glyph rasterizer implementing osu.Framework's <see cref="IGlyphStore"/>
    /// and <see cref="IResourceStore{TextureUpload}"/> for CJK + Latin fonts such as ChillRoundF.
    /// </summary>
    public sealed class TrueTypeGlyphStore : IGlyphStore, IResourceStore<TextureUpload>
    {
        private const int glyph_padding = 2;

        public string FontName { get; }
        public float? Baseline { get; }

        private readonly FontCollection collection = new FontCollection();
        private readonly Font font;
        private readonly RichTextOptions measureOptions;
        private readonly Dictionary<char, CharacterGlyph> glyphCache = new Dictionary<char, CharacterGlyph>();
        private readonly Dictionary<char, FontRectangle> boundsCache = new Dictionary<char, FontRectangle>();
        private readonly object renderLock = new object();

        public TrueTypeGlyphStore(string fontName, Stream ttfStream, float renderEmSize = 36f)
        {
            FontName = fontName;

            FontFamily family = collection.Add(ttfStream);
            font = family.CreateFont(renderEmSize, FontStyle.Regular);
            measureOptions = new RichTextOptions(font);

            float scale = renderEmSize / Math.Max((int)font.FontMetrics.UnitsPerEm, 1);
            Baseline = font.FontMetrics.HorizontalMetrics.Ascender * scale;
        }

        public Task LoadFontAsync() => Task.CompletedTask;

        public bool HasGlyph(char c)
        {
            if (char.IsWhiteSpace(c))
                return true;

            lock (renderLock)
            {
                return font.TryGetGlyphs(new CodePoint(c), out IReadOnlyList<Glyph>? glyphs)
                       && glyphs.Count > 0
                       && glyphs[0].GlyphMetrics.GlyphId != 0;
            }
        }

        public CharacterGlyph? Get(char character)
        {
            lock (renderLock)
            {
                if (glyphCache.TryGetValue(character, out CharacterGlyph? cached))
                    return cached;

                string text = character.ToString();
                FontRectangle advance = TextMeasurer.MeasureAdvance(text, measureOptions);

                float xOffset = 0f;
                float yOffset = 0f;

                if (!char.IsWhiteSpace(character))
                {
                    FontRectangle bounds = getBoundsLocked(character);
                    if (bounds.Width > 0 && bounds.Height > 0)
                    {
                        xOffset = bounds.Left - glyph_padding;
                        yOffset = bounds.Top - glyph_padding;
                    }
                }

                var glyph = new CharacterGlyph(character, xOffset, yOffset, advance.Width, Baseline ?? 0f, this);
                glyphCache[character] = glyph;
                return glyph;
            }
        }

        public int GetKerning(char left, char right) => 0;

        CharacterGlyph IResourceStore<CharacterGlyph>.Get(string name)
            => parseCharacter(name, out char ch) ? Get(ch)! : null!;

        Task<CharacterGlyph> IResourceStore<CharacterGlyph>.GetAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(((IResourceStore<CharacterGlyph>)this).Get(name));

        TextureUpload IResourceStore<TextureUpload>.Get(string name)
        {
            if (!parseCharacter(name, out char character))
                return null!;

            lock (renderLock)
            {
                if (char.IsWhiteSpace(character))
                    return new TextureUpload(new Image<Rgba32>(1, 1, new Rgba32(255, 255, 255, 0)));

                FontRectangle bounds = getBoundsLocked(character);
                if (bounds.Width <= 0 || bounds.Height <= 0)
                    return new TextureUpload(new Image<Rgba32>(1, 1, new Rgba32(255, 255, 255, 0)));

                int width = Math.Max(1, (int)MathF.Ceiling(bounds.Width) + glyph_padding * 2);
                int height = Math.Max(1, (int)MathF.Ceiling(bounds.Height) + glyph_padding * 2);

                var image = new Image<Rgba32>(width, height);
                var drawOptions = new RichTextOptions(font)
                {
                    Origin = new PointF(-bounds.Left + glyph_padding, -bounds.Top + glyph_padding)
                };

                string text = character.ToString();
                image.Mutate(ctx => ctx.DrawText(drawOptions, text, Color.White));

                // Fill RGB with pure white everywhere so GPU bilinear filtering between covered
                // pixels and transparent neighbors never introduces dark gray halos.
                image.ProcessPixelRows(accessor =>
                {
                    for (int y = 0; y < accessor.Height; y++)
                    {
                        Span<Rgba32> row = accessor.GetRowSpan(y);
                        for (int x = 0; x < row.Length; x++)
                            row[x] = new Rgba32(255, 255, 255, row[x].A);
                    }
                });

                return new TextureUpload(image);
            }
        }

        Task<TextureUpload> IResourceStore<TextureUpload>.GetAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(((IResourceStore<TextureUpload>)this).Get(name));

        public Stream GetStream(string name) => null!;

        public IEnumerable<string> GetAvailableResources() => Enumerable.Empty<string>();

        private FontRectangle getBoundsLocked(char character)
        {
            if (boundsCache.TryGetValue(character, out FontRectangle cached))
                return cached;

            FontRectangle bounds = TextMeasurer.MeasureBounds(character.ToString(), measureOptions);
            boundsCache[character] = bounds;
            return bounds;
        }

        private bool parseCharacter(string name, out char character)
        {
            character = '\0';
            if (string.IsNullOrEmpty(name))
                return false;

            string prefix = FontName + "/";
            if (name.StartsWith(prefix, StringComparison.Ordinal) && name.Length == prefix.Length + 1)
            {
                character = name[prefix.Length];
                return true;
            }

            if (name.Length == 1)
            {
                character = name[0];
                return true;
            }

            return false;
        }

        public void Dispose()
        {
            lock (renderLock)
            {
                glyphCache.Clear();
                boundsCache.Clear();
            }
        }
    }
}
