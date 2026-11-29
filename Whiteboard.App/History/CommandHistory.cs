using System.Collections.Generic;
using osu.Framework.Bindables;
using osuTK;
using Whiteboard.App.Model;

namespace Whiteboard.App.History
{
    /// <summary>
    /// Incremental command-pattern undo/redo stack for whiteboard mutations,
    /// avoiding full-document serialization overhead during rapid sketching.
    /// </summary>
    public class CommandHistory
    {
        public const int MAX_HISTORY_SIZE = 200;

        private readonly List<IWhiteboardCommand> undoStack = new List<IWhiteboardCommand>();
        private readonly List<IWhiteboardCommand> redoStack = new List<IWhiteboardCommand>();

        public readonly BindableBool CanUndo = new BindableBool();
        public readonly BindableBool CanRedo = new BindableBool();

        public void Execute(IWhiteboardCommand command)
        {
            command.Execute();
            undoStack.Add(command);

            if (undoStack.Count > MAX_HISTORY_SIZE)
                undoStack.RemoveAt(0);

            redoStack.Clear();
            updateBindables();
        }

        public bool Undo()
        {
            if (undoStack.Count == 0)
                return false;

            IWhiteboardCommand command = undoStack[^1];
            undoStack.RemoveAt(undoStack.Count - 1);
            command.Undo();
            redoStack.Add(command);
            updateBindables();
            return true;
        }

        public bool Redo()
        {
            if (redoStack.Count == 0)
                return false;

            IWhiteboardCommand command = redoStack[^1];
            redoStack.RemoveAt(redoStack.Count - 1);
            command.Execute();
            undoStack.Add(command);
            updateBindables();
            return true;
        }

        public void Clear()
        {
            undoStack.Clear();
            redoStack.Clear();
            updateBindables();
        }

        private void updateBindables()
        {
            CanUndo.Value = undoStack.Count > 0;
            CanRedo.Value = redoStack.Count > 0;
        }
    }

    public class AddStrokeCommand : IWhiteboardCommand
    {
        private readonly SlideData slide;
        private readonly StrokeData stroke;

        public string Description => "Add stroke";

        public AddStrokeCommand(SlideData slide, StrokeData stroke)
        {
            this.slide = slide;
            this.stroke = stroke;
        }

        public void Execute()
        {
            if (!slide.Strokes.Contains(stroke))
                slide.Strokes.Add(stroke);
        }

        public void Undo()
        {
            slide.Strokes.Remove(stroke);
        }
    }

    public class RemoveStrokesCommand : IWhiteboardCommand
    {
        private readonly SlideData slide;
        private readonly List<(int index, StrokeData stroke)> removed = new List<(int, StrokeData)>();

        public string Description => "Remove strokes";

        public RemoveStrokesCommand(SlideData slide, IEnumerable<StrokeData> strokesToRemove)
        {
            this.slide = slide;

            var targetSet = new HashSet<StrokeData>(strokesToRemove);
            for (int i = 0; i < slide.Strokes.Count; i++)
            {
                if (targetSet.Contains(slide.Strokes[i]))
                    removed.Add((i, slide.Strokes[i]));
            }
        }

        public void Execute()
        {
            for (int i = removed.Count - 1; i >= 0; i--)
                slide.Strokes.Remove(removed[i].stroke);
        }

        public void Undo()
        {
            foreach ((int index, StrokeData stroke) in removed)
            {
                if (slide.Strokes.Contains(stroke))
                    continue;

                int clamped = index <= slide.Strokes.Count ? index : slide.Strokes.Count;
                slide.Strokes.Insert(clamped, stroke);
            }
        }
    }

    public class MoveStrokesCommand : IWhiteboardCommand
    {
        private readonly List<StrokeData> strokes;
        private readonly Vector2 delta;

        public string Description => "Move strokes";

        public MoveStrokesCommand(IEnumerable<StrokeData> strokes, Vector2 delta)
        {
            this.strokes = new List<StrokeData>(strokes);
            this.delta = delta;
        }

        public void Execute()
        {
            foreach (StrokeData stroke in strokes)
                stroke.Offset.Value += delta;
        }

        public void Undo()
        {
            foreach (StrokeData stroke in strokes)
                stroke.Offset.Value -= delta;
        }
    }

    public class ClearSlideCommand : IWhiteboardCommand
    {
        private readonly SlideData slide;
        private readonly List<StrokeData> snapshot;

        public string Description => "Clear slide";

        public ClearSlideCommand(SlideData slide)
        {
            this.slide = slide;
            snapshot = new List<StrokeData>(slide.Strokes);
        }

        public void Execute()
        {
            slide.Strokes.Clear();
        }

        public void Undo()
        {
            slide.Strokes.AddRange(snapshot);
        }
    }
}
