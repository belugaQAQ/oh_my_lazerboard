using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Sample;
using osu.Framework.Graphics;

namespace Whiteboard.App.Audio
{
    public partial class WhiteboardUISounds : Component
    {
        private Sample? hoverSample;
        private Sample? clickSample;
        private Sample? popInSample;
        private Sample? popOutSample;

        private double lastHoverTime;

        [BackgroundDependencyLoader(true)]
        private void load(AudioManager? audio)
        {
            if (audio == null)
                return;

            hoverSample = audio.Samples.Get(@"UI/default-hover");
            clickSample = audio.Samples.Get(@"UI/default-select");
            popInSample = audio.Samples.Get(@"UI/overlay-pop-in");
            popOutSample = audio.Samples.Get(@"UI/overlay-pop-out");
        }

        public void PlayHover()
        {
            if (hoverSample == null)
                return;

            double now = Time.Current;
            if (now - lastHoverTime < 25)
                return;

            lastHoverTime = now;
            hoverSample.Play();
        }

        public void PlayClick() => clickSample?.Play();

        public void PlayPopIn() => popInSample?.Play();

        public void PlayPopOut() => popOutSample?.Play();
    }
}
