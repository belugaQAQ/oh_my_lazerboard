using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;
using Whiteboard.App.Audio;
using Whiteboard.App.Theme;

namespace Whiteboard.App.UI
{
    /// <summary>
    /// Authentic osu!lazer ShearedButton primitive (Shear = 0.2f, vertical gradient border,
    /// additive click flash, elastic press bounce, and TorusAlternate counter-sheared text).
    /// </summary>
    public partial class LazerShearedButton : ClickableContainer
    {
        public const float DEFAULT_HEIGHT = 40f;
        public const float CORNER_RADIUS = 7f;
        public const float BORDER_THICKNESS = 2f;

        public readonly BindableBool IsActive = new BindableBool();

        public Colour4? AccentDarkerColour { get; set; }
        public Colour4? AccentLighterColour { get; set; }

        private readonly Container shearedContent;
        private readonly Container backgroundLayer;
        private readonly Box background;
        private readonly Box flashLayer;
        private readonly Container buttonContent;
        private readonly SpriteIcon? iconSprite;
        private readonly SpriteText? labelText;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private WhiteboardUISounds? uiSounds { get; set; }

        public LazerShearedButton(IconUsage? icon = null, string? label = null, float width = 104f, float height = DEFAULT_HEIGHT)
        {
            Size = new Vector2(width, height);

            var flow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0)
            };

            if (icon.HasValue)
            {
                flow.Add(iconSprite = new SpriteIcon
                {
                    Icon = icon.Value,
                    Size = new Vector2(17f),
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft
                });
            }

            if (!string.IsNullOrEmpty(label))
            {
                flow.Add(labelText = new SpriteText
                {
                    Text = label,
                    Font = WhiteboardFont.TorusAlternate(14.5f, "SemiBold"),
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft
                });
            }

            InternalChild = shearedContent = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Shear = WhiteboardFont.SHEAR,
                CornerRadius = CORNER_RADIUS,
                Masking = true,
                Children =
                [
                    backgroundLayer = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        CornerRadius = CORNER_RADIUS,
                        Masking = true,
                        BorderThickness = BORDER_THICKNESS,
                        Child = background = new Box { RelativeSizeAxes = Axes.Both }
                    },
                    buttonContent = new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        AutoSizeAxes = Axes.Both,
                        Shear = -WhiteboardFont.SHEAR,
                        Child = flow
                    },
                    flashLayer = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Colour4.White.Opacity(0.9f),
                        Blending = BlendingParameters.Additive,
                        Alpha = 0
                    }
                ]
            };
        }

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
            => shearedContent.ReceivePositionalInputAt(screenSpacePos);

        private IBindable<int> themeHue = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            themeHue = colours.Hue.GetBoundCopy();
            themeHue.BindValueChanged(_ => updateState());
            IsActive.BindValueChanged(_ => updateState());
            Enabled.BindValueChanged(_ => updateState(), true);
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (Enabled.Value)
                uiSounds?.PlayHover();

            updateState();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateState();
            base.OnHoverLost(e);
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (Enabled.Value)
                shearedContent.ScaleTo(0.92f, 800, Easing.OutQuint);
            return base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            shearedContent.ScaleTo(1f, 600, Easing.OutElastic);
            base.OnMouseUp(e);
        }

        protected override bool OnTouchDown(TouchDownEvent e)
        {
            if (Enabled.Value)
                shearedContent.ScaleTo(0.92f, 800, Easing.OutQuint);
            return base.OnTouchDown(e);
        }

        protected override void OnTouchUp(TouchUpEvent e)
        {
            shearedContent.ScaleTo(1f, 600, Easing.OutElastic);
            base.OnTouchUp(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (Enabled.Value)
            {
                uiSounds?.PlayClick();
                flashLayer.FadeOutFromOne(800, Easing.OutQuint);
            }

            return base.OnClick(e);
        }

        private void updateState()
        {
            if (colours == null)
                return;

            Colour4 dark = IsActive.Value
                ? AccentDarkerColour ?? colours.Colour2
                : AccentDarkerColour ?? colours.Background3;

            Colour4 light = IsActive.Value
                ? AccentLighterColour ?? colours.Colour0
                : AccentLighterColour ?? colours.Background1;

            Colour4 fg = IsActive.Value ? colours.Background6 : colours.Content1;

            if (!Enabled.Value)
            {
                dark = dark.Darken(0.8f);
                light = light.Darken(0.8f);
                fg = fg.Opacity(0.45f);
            }
            else if (IsHovered)
            {
                dark = dark.Lighten(0.2f);
                light = light.Lighten(0.2f);
            }

            background.FadeColour(dark, 150, Easing.OutQuint);
            backgroundLayer.TransformTo(nameof(BorderColour), ColourInfo.GradientVertical(dark, light), 150, Easing.OutQuint);
            buttonContent.FadeColour(fg, 150, Easing.OutQuint);
        }
    }
}
