using System;
using osu.Framework.Bindables;

namespace Whiteboard.App.Model
{
    public class WhiteboardDocument
    {
        public BindableList<SlideData> Slides { get; } = new BindableList<SlideData>();

        public BindableInt CurrentSlideIndex { get; } = new BindableInt(0)
        {
            MinValue = 0,
            MaxValue = 0
        };

        public SlideData CurrentSlide => Slides[CurrentSlideIndex.Value];

        public event Action<SlideData>? ActiveSlideChanged;

        public WhiteboardDocument()
        {
            Slides.Add(new SlideData());
            CurrentSlideIndex.ValueChanged += _ => ActiveSlideChanged?.Invoke(CurrentSlide);
        }

        public SlideData AddSlide(bool switchToNew = true)
        {
            var slide = new SlideData();
            int insertIndex = CurrentSlideIndex.Value + 1;
            Slides.Insert(insertIndex, slide);
            CurrentSlideIndex.MaxValue = Slides.Count - 1;

            if (switchToNew)
                CurrentSlideIndex.Value = insertIndex;

            return slide;
        }

        public bool DeleteCurrentSlide()
        {
            if (Slides.Count <= 1)
                return false;

            int index = CurrentSlideIndex.Value;
            Slides.RemoveAt(index);

            int nextIndex = Math.Clamp(index, 0, Slides.Count - 1);
            CurrentSlideIndex.MaxValue = Slides.Count - 1;

            if (CurrentSlideIndex.Value != nextIndex)
                CurrentSlideIndex.Value = nextIndex;
            else
                ActiveSlideChanged?.Invoke(CurrentSlide);

            return true;
        }

        public bool NextSlide()
        {
            if (CurrentSlideIndex.Value >= Slides.Count - 1)
                return false;

            CurrentSlideIndex.Value++;
            return true;
        }

        public bool PreviousSlide()
        {
            if (CurrentSlideIndex.Value <= 0)
                return false;

            CurrentSlideIndex.Value--;
            return true;
        }

        public void GoToSlide(int index)
        {
            if (index < 0 || index >= Slides.Count)
                return;

            CurrentSlideIndex.Value = index;
        }
    }
}
