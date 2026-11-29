using NUnit.Framework;
using osu.Framework.Graphics;
using osuTK;
using Whiteboard.App.Model;

namespace Whiteboard.Tests
{
    [TestFixture]
    public class DocumentTests
    {
        [Test]
        public void TestInitialSlideAndNavigation()
        {
            var doc = new WhiteboardDocument();
            Assert.That(doc.Slides.Count, Is.EqualTo(1));
            Assert.That(doc.CurrentSlideIndex.Value, Is.EqualTo(0));
            Assert.That(doc.PreviousSlide(), Is.False);
            Assert.That(doc.NextSlide(), Is.False);

            SlideData second = doc.AddSlide();
            Assert.That(doc.Slides.Count, Is.EqualTo(2));
            Assert.That(doc.CurrentSlideIndex.Value, Is.EqualTo(1));
            Assert.That(doc.CurrentSlide, Is.SameAs(second));

            Assert.That(doc.PreviousSlide(), Is.True);
            Assert.That(doc.CurrentSlideIndex.Value, Is.EqualTo(0));
            Assert.That(doc.NextSlide(), Is.True);
            Assert.That(doc.CurrentSlideIndex.Value, Is.EqualTo(1));
        }

        [Test]
        public void TestCannotDeleteLastSlide()
        {
            var doc = new WhiteboardDocument();
            Assert.That(doc.DeleteCurrentSlide(), Is.False);
            Assert.That(doc.Slides.Count, Is.EqualTo(1));

            doc.AddSlide();
            Assert.That(doc.Slides.Count, Is.EqualTo(2));
            Assert.That(doc.DeleteCurrentSlide(), Is.True);
            Assert.That(doc.Slides.Count, Is.EqualTo(1));
            Assert.That(doc.CurrentSlideIndex.Value, Is.EqualTo(0));
        }

        [Test]
        public void TestPerSlideStrokeIsolation()
        {
            var doc = new WhiteboardDocument();
            SlideData first = doc.CurrentSlide;
            first.Strokes.Add(new StrokeData([Vector2.Zero, new Vector2(100, 100)], Colour4.Black, 4f));

            SlideData second = doc.AddSlide();
            Assert.That(second.Strokes.Count, Is.EqualTo(0));
            Assert.That(first.Strokes.Count, Is.EqualTo(1));

            doc.GoToSlide(0);
            Assert.That(doc.CurrentSlide.Strokes.Count, Is.EqualTo(1));
        }
    }
}
