using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.UserInterface;
using osuTK;
using Whiteboard.App.Audio;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;

namespace Whiteboard.App.UI
{
    /// <summary>
    /// Popover hosting a full HSV/Hex/Swatch colour picker faithfully styled after
    /// osu!lazer's OsuPopover + OsuColourPicker.
    /// </summary>
    public partial class ColourPickerPopover : Popover
    {
        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        private IBindable<int> themeHue = null!;

        [Resolved(canBeNull: true)]
        private WhiteboardUISounds? uiSounds { get; set; }

        private static int openCount;

        public static bool HasOpenPopover => openCount > 0;

        private bool wasOpened;
        private bool isCountedOpen;

        public ColourPickerPopover(Bindable<Colour4> targetColour)
        {
            Content.Padding = new MarginPadding(14);
            Body.Masking = true;
            Body.CornerRadius = 10f;
            Body.Margin = new MarginPadding(10);
            Body.EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Offset = new Vector2(0, 2),
                Radius = 8f,
                Colour = Colour4.Black.Opacity(0.35f)
            };

            Child = new WhiteboardColourPicker
            {
                Current = { BindTarget = targetColour }
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            themeHue = colours.Hue.GetBoundCopy();
            themeHue.BindValueChanged(_ =>
            {
                Background.Colour = Arrow.Colour = colours.Background4;
            }, true);
        }

        protected override Drawable CreateArrow() => Empty();

        protected override void PopIn()
        {
            this.ScaleTo(1f, 500, Easing.OutElasticHalf);
            this.FadeIn(250, Easing.OutQuint);

            uiSounds?.PlayPopIn();
            wasOpened = true;

            if (!isCountedOpen)
            {
                isCountedOpen = true;
                openCount++;
            }
        }

        protected override void PopOut()
        {
            this.ScaleTo(0.7f, 500, Easing.OutQuint);
            this.FadeOut(250, Easing.OutQuint);

            if (wasOpened)
                uiSounds?.PlayPopOut();

            if (isCountedOpen)
            {
                isCountedOpen = false;
                openCount = System.Math.Max(0, openCount - 1);
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            if (isCountedOpen)
            {
                isCountedOpen = false;
                openCount = System.Math.Max(0, openCount - 1);
            }

            base.Dispose(isDisposing);
        }

        private partial class WhiteboardColourPicker : ColourPicker
        {
            public WhiteboardColourPicker()
            {
                CornerRadius = 10f;
                Masking = true;
            }

            protected override HSVColourPicker CreateHSVColourPicker() => new WhiteboardHSVColourPicker();
            protected override SwatchColourPicker CreateSwatchColourPicker() => new WhiteboardSwatchColourPicker();
            protected override HexColourPicker CreateHexColourPicker() => new WhiteboardHexColourPicker();
        }

        private partial class WhiteboardHSVColourPicker : HSVColourPicker
        {
            protected override HueSelector CreateHueSelector() => new WhiteboardHueSelector();
            protected override SaturationValueSelector CreateSaturationValueSelector() => new WhiteboardSVSelector();

            private IBindable<int> themeHue = null!;

            [BackgroundDependencyLoader]
            private void load(WhiteboardColourProvider colours)
            {
                themeHue = colours.Hue.GetBoundCopy();
                themeHue.BindValueChanged(_ => Background.Colour = colours.Dark5, true);
                Content.Padding = new MarginPadding(10);
                Content.Spacing = new Vector2(0, 10);
            }

            private partial class WhiteboardHueSelector : HueSelector
            {
                public WhiteboardHueSelector()
                {
                    SliderBar.CornerRadius = 10f;
                    SliderBar.Masking = true;
                }

                protected override Drawable CreateSliderNub() => new HueNub(this);

                private partial class HueNub : CompositeDrawable
                {
                    private readonly Bindable<float> hue;
                    private readonly Box fill;

                    public HueNub(WhiteboardHueSelector selector)
                    {
                        hue = selector.Hue.GetBoundCopy();
                        InternalChild = new CircularContainer
                        {
                            Height = 35,
                            Width = 10,
                            Origin = Anchor.Centre,
                            Anchor = Anchor.Centre,
                            Masking = true,
                            BorderColour = Colour4.White,
                            BorderThickness = 3f,
                            Child = fill = new Box { RelativeSizeAxes = Axes.Both }
                        };
                    }

                    protected override void LoadComplete()
                    {
                        base.LoadComplete();
                        hue.BindValueChanged(h => fill.Colour = Colour4.FromHSV(h.NewValue, 1, 1), true);
                    }
                }
            }

            private partial class WhiteboardSVSelector : SaturationValueSelector
            {
                public WhiteboardSVSelector()
                {
                    SelectionArea.CornerRadius = 10f;
                    SelectionArea.Masking = true;
                }

                protected override Marker CreateMarker() => new SVMarker();

                private partial class SVMarker : Marker
                {
                    private readonly Box previewBox;

                    public SVMarker()
                    {
                        AutoSizeAxes = Axes.Both;
                        InternalChild = new CircularContainer
                        {
                            Size = new Vector2(20),
                            Masking = true,
                            BorderColour = Colour4.White,
                            BorderThickness = 3f,
                            Child = previewBox = new Box { RelativeSizeAxes = Axes.Both }
                        };
                    }

                    protected override void LoadComplete()
                    {
                        base.LoadComplete();
                        Current.BindValueChanged(c => previewBox.Colour = c.NewValue, true);
                    }
                }
            }
        }

        private partial class WhiteboardSwatchColourPicker : SwatchColourPicker
        {
            public WhiteboardSwatchColourPicker()
            {
                Content.Padding = new MarginPadding { Horizontal = 14, Vertical = 12 };
                Colours.AddRange(WhiteboardToolState.PresetColours);
            }

            private IBindable<int> themeHue = null!;

            [BackgroundDependencyLoader]
            private void load(WhiteboardColourProvider colours)
            {
                themeHue = colours.Hue.GetBoundCopy();
                themeHue.BindValueChanged(_ => Background.Colour = colours.Dark6, true);
            }

            protected override ClickableContainer CreateSwatch(Colour4 colour) => new SwatchCell(colour);

            private partial class SwatchCell : ClickableContainer
            {
                public SwatchCell(Colour4 colour)
                {
                    Size = new Vector2(28);
                    Masking = true;
                    CornerRadius = 5f;
                    BorderThickness = 1.5f;
                    BorderColour = Colour4.White.Opacity(0.25f);
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colour
                    };
                }
            }
        }

        private partial class WhiteboardHexColourPicker : HexColourPicker
        {
            public WhiteboardHexColourPicker()
            {
                Padding = new MarginPadding(14);
                Spacing = 14f;
            }

            private IBindable<int> themeHue = null!;

            [BackgroundDependencyLoader]
            private void load(WhiteboardColourProvider colours)
            {
                themeHue = colours.Hue.GetBoundCopy();
                themeHue.BindValueChanged(_ => Background.Colour = colours.Dark6, true);
            }

            protected override TextBox CreateHexCodeTextBox() => new BasicTextBox();

            protected override ColourPreview CreateColourPreview() => new CirclePreview();

            private partial class CirclePreview : ColourPreview
            {
                private readonly Box preview;

                public CirclePreview()
                {
                    InternalChild = new CircularContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        Child = preview = new Box { RelativeSizeAxes = Axes.Both }
                    };
                }

                protected override void LoadComplete()
                {
                    base.LoadComplete();
                    Current.BindValueChanged(c => preview.Colour = c.NewValue, true);
                }
            }
        }
    }
}
