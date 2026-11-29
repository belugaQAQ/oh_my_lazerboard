using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics.Textures;
using osu.Framework.IO.Stores;
using osu.Framework.Text;
using SixLabors.ImageSharp.PixelFormats;
using Whiteboard.App;
using Whiteboard.App.Theme;

namespace Whiteboard.Tests
{
    [TestFixture]
    public class TrueTypeGlyphStoreTests
    {
        [Test]
        public void TestChillRoundFEmbeddedFontsRenderChineseAndAsciiGlyphs()
        {
            var assembly = typeof(WhiteboardGame).Assembly;
            string regularResource = assembly.GetManifestResourceNames()
                .Single(n => n.EndsWith("ChillRoundFRegular.ttf", StringComparison.Ordinal));
            string boldResource = assembly.GetManifestResourceNames()
                .Single(n => n.EndsWith("ChillRoundFBold.ttf", StringComparison.Ordinal));

            using Stream regStream = assembly.GetManifestResourceStream(regularResource)!;
            using var regularStore = new TrueTypeGlyphStore("ChillRoundF-Regular", regStream, 36f);

            using Stream boldStream = assembly.GetManifestResourceStream(boldResource)!;
            using var boldStore = new TrueTypeGlyphStore("ChillRoundF-Bold", boldStream, 36f);

            foreach (char ch in new[] { '页', '画', '笔', '锋', '平', '滑', 'A', '1', '%' })
            {
                Assert.That(regularStore.HasGlyph(ch), Is.True, $"Regular font missing '{ch}'");
                Assert.That(boldStore.HasGlyph(ch), Is.True, $"Bold font missing '{ch}'");
            }

            CharacterGlyph? pageGlyph = regularStore.Get('页');
            Assert.That(pageGlyph, Is.Not.Null);
            Assert.That(pageGlyph!.XAdvance, Is.GreaterThan(0f));
            Assert.That(regularStore.Baseline, Is.GreaterThan(0f));

            using TextureUpload upload = ((IResourceStore<TextureUpload>)regularStore).Get("ChillRoundF-Regular/页");
            Assert.That(upload, Is.Not.Null);
            Assert.That(upload.Width, Is.GreaterThan(0));
            Assert.That(upload.Height, Is.GreaterThan(0));

            foreach (Rgba32 pixel in upload.Data)
            {
                Assert.That(pixel.R, Is.EqualTo(255));
                Assert.That(pixel.G, Is.EqualTo(255));
                Assert.That(pixel.B, Is.EqualTo(255));
            }
        }
    }
}
