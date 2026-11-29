using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;
using Whiteboard.App.Audio;
using Whiteboard.App.Theme;

namespace Whiteboard.App.UI
{
    /// <summary>
    /// Authentic osu!lazer ScreenFooterButton primitive: sheared card protruding above the footer bar,
    /// vertical accent glow, bottom rounded accent pill bar, and inverted highlight when active.
    /// </summary>
    public partial class FooterToolButton : ClickableContainer
    {
        public const float CORNER_RADIUS = 10f;
        public const float BUTTON_WIDTH = 102f;
        public const float BUTTON_HEIGHT = 72f;

        public readonly BindableBool IsActive = new BindableBool();

        public Colour4 AccentColour { get; set; }

        private readonly Container shearedContent;
        private readonly Box backgroundBox;
        private readonly Box glowBox;
        private readonly SpriteIcon iconSprite;
        private readonly SpriteText labelText;
        private readonly Box bar;
        private readonly Box flashLayer;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private WhiteboardUISounds? uiSounds { get; set; }

        public FooterToolButton(IconUsage icon, string label, Colour4 accentColour)
        {
            AccentColour = accentColour;
            Size = new Vector2(BUTTON_WIDTH, BUTTON_HEIGHT);

            InternalChild = shearedContent = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                Shear = WhiteboardFont.SHEAR,
                Masking = true,
                CornerRadius = CORNER_RADIUS,
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Radius = 4f,
                    Colour = Colour4.Black.Opacity(0.25f),
                    Offset = new Vector2(0, 2)
                },
                Children =
                [
                    backgroundBox = new Box { RelativeSizeAxes = Axes.Both },
                    glowBox = new Box { RelativeSizeAxes = Axes.Both },
                    new Container
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Shear = -WhiteboardFont.SHEAR,
                        RelativeSizeAxes = Axes.Both,
                        Children =
                        [
                            iconSprite = new SpriteIcon
                            {
                                Icon = icon,
                                Y = 10f,
                                Size = new Vector2(16),
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre
                            },
                            labelText = new SpriteText
                            {
                                Text = label,
                                Font = WhiteboardFont.TorusAlternate(15, "SemiBold"),
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Y = 33f
                            }
                        ]
                    },
                    new Container
                    {
                        Shear = -WhiteboardFont.SHEAR,
                        Anchor = Anchor.BottomCentre,
                        Origin = Anchor.Centre,
                        Y = -CORNER_RADIUS,
                        Size = new Vector2(80, 5),
                        Masking = true,
                        CornerRadius = 3f,
                        Child = bar = new Box { RelativeSizeAxes = Axes.Both }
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
            themeHue.BindValueChanged(_ => updateDisplay());
            IsActive.BindValueChanged(_ => updateDisplay());
            Enabled.BindValueChanged(_ => updateDisplay(), true);
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (Enabled.Value)
                uiSounds?.PlayHover();

            updateDisplay();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateDisplay();
            base.OnHoverLost(e);
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (Enabled.Value)
                shearedContent.ScaleTo(0.94f, 400, Easing.OutQuint);
            return base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            shearedContent.ScaleTo(1f, 500, Easing.OutElastic);
            base.OnMouseUp(e);
        }

        protected override bool OnTouchDown(TouchDownEvent e)
        {
            if (Enabled.Value)
                shearedContent.ScaleTo(0.94f, 400, Easing.OutQuint);
            return base.OnTouchDown(e);
        }

        protected override void OnTouchUp(TouchUpEvent e)
        {
            shearedContent.ScaleTo(1f, 500, Easing.OutElastic);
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

        private void updateDisplay()
        {
            if (colours == null)
                return;

            Colour4 bg = IsActive.Value ? AccentColour : colours.Background3;
            Colour4 textCol = IsActive.Value ? colours.Background6 : colours.Content1;
            Colour4 accentCol = IsActive.Value ? colours.Background6 : AccentColour;

            if (!Enabled.Value)
            {
                bg = bg.Darken(1f);
                textCol = textCol.Opacity(0.6f);
            }
            else if (IsHovered)
            {
                bg = bg.Lighten(0.2f);
            }

            backgroundBox.FadeColour(bg, 150, Easing.OutQuint);
            labelText.FadeColour(textCol, 150, Easing.OutQuint);
            iconSprite.FadeColour(accentCol, 150, Easing.OutQuint);
            bar.FadeColour(accentCol, 150, Easing.OutQuint);
            glowBox.FadeColour(ColourInfo.GradientVertical(AccentColour.Opacity(0f), AccentColour.Opacity(0.22f)), 150, Easing.OutQuint);
        }
    }
}
