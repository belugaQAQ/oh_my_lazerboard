using System;
using osu.Framework.Bindables;

namespace Whiteboard.App.Model
{
    public class SlideData
    {
        public Guid Id { get; } = Guid.NewGuid();

        public BindableList<StrokeData> Strokes { get; } = new BindableList<StrokeData>();
    }
}
