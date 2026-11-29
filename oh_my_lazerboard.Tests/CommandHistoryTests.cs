using NUnit.Framework;
using osu.Framework.Graphics;
using osuTK;
using Whiteboard.App.History;
using Whiteboard.App.Model;

namespace Whiteboard.Tests
{
    [TestFixture]
    public class CommandHistoryTests
    {
        [Test]
        public void TestAddAndRemoveStrokeUndoRedo()
        {
            var slide = new SlideData();
            var history = new CommandHistory();
            var stroke = new StrokeData([Vector2.Zero, new Vector2(50, 50)], Colour4.Red, 5f);

            history.Execute(new AddStrokeCommand(slide, stroke));
            Assert.That(slide.Strokes.Count, Is.EqualTo(1));
            Assert.That(history.CanUndo.Value, Is.True);
            Assert.That(history.CanRedo.Value, Is.False);

            Assert.That(history.Undo(), Is.True);
            Assert.That(slide.Strokes.Count, Is.EqualTo(0));
            Assert.That(history.CanUndo.Value, Is.False);
            Assert.That(history.CanRedo.Value, Is.True);

            Assert.That(history.Redo(), Is.True);
            Assert.That(slide.Strokes.Count, Is.EqualTo(1));

            history.Execute(new RemoveStrokesCommand(slide, [stroke]));
            Assert.That(slide.Strokes.Count, Is.EqualTo(0));

            Assert.That(history.Undo(), Is.True);
            Assert.That(slide.Strokes.Count, Is.EqualTo(1));
        }

        [Test]
        public void TestMoveAndClearSlideCommands()
        {
            var slide = new SlideData();
            var history = new CommandHistory();
            var s1 = new StrokeData([new Vector2(10, 10), new Vector2(30, 30)], Colour4.Blue, 4f);
            var s2 = new StrokeData([new Vector2(100, 100), new Vector2(140, 120)], Colour4.Green, 4f);

            history.Execute(new AddStrokeCommand(slide, s1));
            history.Execute(new AddStrokeCommand(slide, s2));

            history.Execute(new MoveStrokesCommand([s1, s2], new Vector2(25, -15)));
            Assert.That(s1.Offset.Value, Is.EqualTo(new Vector2(25, -15)));
            Assert.That(s2.Offset.Value, Is.EqualTo(new Vector2(25, -15)));

            history.Undo();
            Assert.That(s1.Offset.Value, Is.EqualTo(Vector2.Zero));

            history.Redo();
            Assert.That(s1.Offset.Value, Is.EqualTo(new Vector2(25, -15)));

            history.Execute(new ClearSlideCommand(slide));
            Assert.That(slide.Strokes.Count, Is.EqualTo(0));

            history.Undo();
            Assert.That(slide.Strokes.Count, Is.EqualTo(2));
        }

        [Test]
        public void TestRedoClearedOnNewCommand()
        {
            var slide = new SlideData();
            var history = new CommandHistory();
            var s1 = new StrokeData([Vector2.Zero, new Vector2(10, 10)], Colour4.Black, 4f);
            var s2 = new StrokeData([Vector2.Zero, new Vector2(20, 20)], Colour4.Black, 4f);

            history.Execute(new AddStrokeCommand(slide, s1));
            history.Undo();
            Assert.That(history.CanRedo.Value, Is.True);

            history.Execute(new AddStrokeCommand(slide, s2));
            Assert.That(history.CanRedo.Value, Is.False);
            Assert.That(slide.Strokes.Count, Is.EqualTo(1));
            Assert.That(slide.Strokes[0], Is.SameAs(s2));
        }
    }
}
