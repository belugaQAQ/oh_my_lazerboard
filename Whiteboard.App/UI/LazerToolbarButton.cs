using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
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
    /// Authentic osu!lazer ToolbarButton primitive: 40px tall flush top-bar button
    /// with 6px rounded inner pad, additive hover highlight, and additive click flash.
    /// </summary>
    public partial class LazerToolbarButton : ClickableContainer
    {
        public const float PADDING = 3f;

        public readonly BindableBool IsActive = new BindableBool();

        private readonly Box hoverBackground;
        private readonly Box flashBackground;
        private readonly Box activeUnderline;
        private readonly SpriteIcon? iconSprite;
        private readonly SpriteText? labelText;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private WhiteboardUISounds? uiSounds { get; set; }

        public LazerToolbarButton(IconUsage? icon = null, string? label = null, float width = 44f)
        {
            Size = new Vector2(width, WhiteboardToolbar.HEIGHT);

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
                    Size = new Vector2(16),
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft
                });
            }

            if (!string.IsNullOrEmpty(label))
            {
                flow.Add(labelText = new SpriteText
                {
                    Text = label,
                    Font = WhiteboardFont.TorusAlternate(15, "SemiBold"),
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft
                });
            }

            InternalChildren =
            [
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding(PADDING),
                    Children =
                    [
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 6f,
                            CornerExponent = 3f,
                            Children =
                            [
                                hoverBackground = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = WhiteboardColourProvider.Gray(80f / 255f).Opacity(0.7f),
                                    Blending = BlendingParameters.Additive,
                                    Alpha = 0
                                },
                                flashBackground = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = Colour4.White.Opacity(0.4f),
                                    Blending = BlendingParameters.Additive,
                                    Alpha = 0
                                }
                            ]
                        },
                        flow
                    ]
                },
                activeUnderline = new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 3f,
                    Anchor = Anchor.BottomCentre,
                    Origin = Anchor.BottomCentre,
                    Alpha = 0
                }
            ];
        }

        private IBindable<int> themeHue = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            themeHue = colours.Hue.GetBoundCopy();
            themeHue.BindValueChanged(_ => updateVisuals());
            IsActive.BindValueChanged(_ => updateVisuals());
            Enabled.BindValueChanged(_ => updateVisuals(), true);
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (Enabled.Value)
            {
                uiSounds?.PlayHover();
                hoverBackground.FadeIn(150, Easing.OutQuint);
            }

            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hoverBackground.FadeOut(150, Easing.OutQuint);
            base.OnHoverLost(e);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (Enabled.Value)
            {
                uiSounds?.PlayClick();
                flashBackground.FadeOutFromOne(800, Easing.OutQuint);
            }

            return base.OnClick(e);
        }

        private void updateVisuals()
        {
            if (colours == null)
                return;

            Colour4 fg = !Enabled.Value
                ? Colour4.White.Opacity(0.3f)
                : IsActive.Value
                    ? colours.Highlight1
                    : Colour4.White;

            iconSprite?.FadeColour(fg, 120, Easing.OutQuint);
            labelText?.FadeColour(fg, 120, Easing.OutQuint);
            activeUnderline.Colour = colours.Highlight1;
            activeUnderline.FadeTo(IsActive.Value ? 1f : 0f, 150, Easing.OutQuint);
        }
    }
}
