using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osuTK;
using Whiteboard.App.Audio;
using Whiteboard.App.History;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;

namespace Whiteboard.App.UI
{
    /// <summary>
    /// Full-width 50px flush bottom footer faithfully styled after osu!lazer's ScreenFooter,
    /// with protruding sheared tool tabs on the left, sheared swatches &amp; stroke sizes in the center,
    /// and sheared action buttons on the right.
    /// </summary>
    public partial class WhiteboardFooter : CompositeDrawable
    {
        public const float HEIGHT = 50f;

        // Allow 72px FooterToolButtons to protrude cleanly above the 50px footer bar.
        public override bool UpdateSubTreeMasking() => false;

        [Resolved]
        private WhiteboardToolState toolState { get; set; } = null!;

        [Resolved]
        private WhiteboardDocument document { get; set; } = null!;

        [Resolved]
        private CommandHistory history { get; set; } = null!;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        private readonly Box background;
        private readonly Box topSeparator;

        private FooterToolButton selectButton = null!;
        private FooterToolButton penButton = null!;
        private FooterToolButton highlighterButton = null!;
        private FooterToolButton eraserButton = null!;

        private readonly List<ShearedSwatchButton> swatchButtons = new List<ShearedSwatchButton>();
        private ShearedCustomColourButton customColourButton = null!;
        private readonly List<ShearedWidthButton> widthButtons = new List<ShearedWidthButton>();

        private LazerShearedButton nibButton = null!;
        private LazerShearedButton smoothButton = null!;
        private LazerShearedButton clearButton = null!;

        public WhiteboardFooter()
        {
            RelativeSizeAxes = Axes.X;
            Height = HEIGHT;
            Anchor = Anchor.BottomLeft;
            Origin = Anchor.BottomLeft;

            InternalChildren =
            [
                background = new Box { RelativeSizeAxes = Axes.Both },
                topSeparator = new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 2f,
                    Anchor = Anchor.TopLeft,
                    Origin = Anchor.TopLeft,
                    Alpha = 0.55f
                },
                new FillFlowContainer<FooterToolButton>
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Margin = new MarginPadding { Left = 16 },
                    Y = FooterToolButton.CORNER_RADIUS,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(7, 0),
                    Children =
                    [
                        selectButton = new FooterToolButton(FontAwesome.Solid.MousePointer, "Select", Colour4.FromHex("#FFAA22"))
                        {
                            Action = () => toolState.ActiveTool.Value = WhiteboardTool.Select
                        },
                        penButton = new FooterToolButton(FontAwesome.Solid.Pen, "Pen", Colour4.FromHex("#FF66AA"))
                        {
                            Action = () => toolState.ActiveTool.Value = WhiteboardTool.Pen
                        },
                        highlighterButton = new FooterToolButton(FontAwesome.Solid.Highlighter, "Marker", Colour4.FromHex("#88DA20"))
                        {
                            Action = () => toolState.ActiveTool.Value = WhiteboardTool.Highlighter
                        },
                        eraserButton = new FooterToolButton(FontAwesome.Solid.Eraser, "Eraser", Colour4.FromHex("#44AADD"))
                        {
                            Action = () => toolState.ActiveTool.Value = WhiteboardTool.Eraser
                        }
                    ]
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    X = 110f,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Children =
                    [
                        createSwatchesFlow(),
                        customColourButton = new ShearedCustomColourButton(),
                        createSpacer(),
                        createWidthsFlow()
                    ]
                },
                new FillFlowContainer<LazerShearedButton>
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Margin = new MarginPadding { Right = 16 },
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Children =
                    [
                        nibButton = new LazerShearedButton(FontAwesome.Solid.FeatherAlt, "Nib", width: 88f)
                        {
                            Action = () => toolState.NibEnabled.Toggle()
                        },
                        smoothButton = new LazerShearedButton(FontAwesome.Solid.WaveSquare, "Smooth", width: 112f)
                        {
                            Action = () => toolState.SmoothingEnabled.Toggle()
                        },
                        clearButton = new LazerShearedButton(FontAwesome.Solid.Broom, "Clear", width: 98f)
                        {
                            AccentDarkerColour = Colour4.FromHex("#8C2237"),
                            AccentLighterColour = Colour4.FromHex("#E5536B"),
                            Action = clearCurrentSlide
                        }
                    ]
                }
            ];
        }

        private Drawable createSpacer() => new Container
        {
            Size = new Vector2(8, 28)
        };

        private FillFlowContainer createSwatchesFlow()
        {
            var flow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(5, 0),
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft
            };

            Colour4[] quickSwatches =
            [
                WhiteboardToolState.PresetColours[0],
                WhiteboardToolState.PresetColours[1],
                WhiteboardToolState.PresetColours[2],
                WhiteboardToolState.PresetColours[6],
                WhiteboardToolState.PresetColours[5]
            ];

            foreach (Colour4 swatch in quickSwatches)
            {
                var btn = new ShearedSwatchButton(swatch, () => toolState.Colour.Value = swatch);
                swatchButtons.Add(btn);
                flow.Add(btn);
            }

            return flow;
        }

        private FillFlowContainer createWidthsFlow()
        {
            var flow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(5, 0),
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft
            };

            foreach (float width in WhiteboardToolState.PresetStrokeWidths)
            {
                var btn = new ShearedWidthButton(width, () => toolState.StrokeWidth.Value = width);
                widthButtons.Add(btn);
                flow.Add(btn);
            }

            return flow;
        }

        [Resolved(canBeNull: true)]
        private Whiteboard.App.Diagnostics.WhiteboardDiagnostics? diagnostics { get; set; }

        private IBindable<int> themeHue = null!;
        private IBindable<WhiteboardTool> activeTool = null!;
        private IBindable<Colour4> activeColour = null!;
        private IBindable<float> activeStrokeWidth = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            themeHue = colours.Hue.GetBoundCopy();
            themeHue.BindValueChanged(_ =>
            {
                background.FadeColour(colours.Background5, 200, Easing.OutQuint);
                topSeparator.FadeColour(colours.Background2, 200, Easing.OutQuint);
            }, true);

            activeTool = toolState.ActiveTool.GetBoundCopy();
            activeTool.BindValueChanged(e =>
            {
                selectButton.IsActive.Value = e.NewValue == WhiteboardTool.Select;
                penButton.IsActive.Value = e.NewValue == WhiteboardTool.Pen;
                highlighterButton.IsActive.Value = e.NewValue == WhiteboardTool.Highlighter;
                eraserButton.IsActive.Value = e.NewValue == WhiteboardTool.Eraser;

                if (e.OldValue != e.NewValue)
                    diagnostics?.LogEvent("Footer", $"Tool={e.NewValue}");
            }, true);

            activeColour = toolState.Colour.GetBoundCopy();
            activeColour.BindValueChanged(e =>
            {
                foreach (ShearedSwatchButton btn in swatchButtons)
                    btn.IsSelected.Value = btn.SwatchColour == e.NewValue;

                customColourButton.CurrentColour.Value = e.NewValue;

                if (e.OldValue != e.NewValue)
                    diagnostics?.LogEvent("Footer", $"Colour={e.NewValue.ToHex()}");
            }, true);

            activeStrokeWidth = toolState.StrokeWidth.GetBoundCopy();
            activeStrokeWidth.BindValueChanged(e =>
            {
                foreach (ShearedWidthButton btn in widthButtons)
                    btn.IsActive.Value = Math.Abs(btn.StrokeRadius - e.NewValue) < 0.1f;

                if (Math.Abs(e.OldValue - e.NewValue) > 0.01f)
                    diagnostics?.LogEvent("Footer", $"StrokeWidth={e.NewValue:F1}");
            }, true);

            nibButton.IsActive.BindTo(toolState.NibEnabled);
            smoothButton.IsActive.BindTo(toolState.SmoothingEnabled);
        }

        private void clearCurrentSlide()
        {
            SlideData slide = document.CurrentSlide;
            if (slide.Strokes.Count == 0)
                return;

            history.Execute(new ClearSlideCommand(slide));
        }

        private partial class ShearedSwatchButton : ClickableContainer
        {
            public Colour4 SwatchColour { get; }
            public readonly BindableBool IsSelected = new BindableBool();

            private readonly Container shearedBox;

            [Resolved(canBeNull: true)]
            private WhiteboardUISounds? uiSounds { get; set; }

            public ShearedSwatchButton(Colour4 colour, Action onSelect)
            {
                SwatchColour = colour;
                Action = onSelect;

                Size = new Vector2(36, 36);
                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;

                Child = shearedBox = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Shear = WhiteboardFont.SHEAR,
                    Masking = true,
                    CornerRadius = 7f,
                    BorderThickness = 2.5f,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colour
                    }
                };

                IsSelected.BindValueChanged(selected =>
                {
                    shearedBox.BorderColour = selected.NewValue ? Colour4.White : Colour4.White.Opacity(0.25f);
                    shearedBox.ScaleTo(selected.NewValue ? 1.12f : 0.94f, 150, Easing.OutQuint);
                }, true);
            }

            public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
                => shearedBox.ReceivePositionalInputAt(screenSpacePos);

            protected override bool OnHover(HoverEvent e)
            {
                uiSounds?.PlayHover();
                return base.OnHover(e);
            }

            protected override bool OnClick(ClickEvent e)
            {
                uiSounds?.PlayClick();
                return base.OnClick(e);
            }
        }

        private partial class ShearedCustomColourButton : ClickableContainer, IHasPopover
        {
            public readonly Bindable<Colour4> CurrentColour = new Bindable<Colour4>();

            private readonly Container shearedContent;
            private readonly Box previewBox;
            private readonly SpriteIcon paletteIcon;

            [Resolved]
            private WhiteboardToolState toolState { get; set; } = null!;

            [Resolved]
            private WhiteboardColourProvider colours { get; set; } = null!;

            [Resolved(canBeNull: true)]
            private WhiteboardUISounds? uiSounds { get; set; }

            public ShearedCustomColourButton()
            {
                Size = new Vector2(44, 36);
                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;
                Action = this.ShowPopover;

                Child = shearedContent = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Shear = WhiteboardFont.SHEAR,
                    Masking = true,
                    CornerRadius = 7f,
                    BorderThickness = 2f,
                    Children =
                    [
                        previewBox = new Box { RelativeSizeAxes = Axes.Both },
                        paletteIcon = new SpriteIcon
                        {
                            Icon = FontAwesome.Solid.Palette,
                            Size = new Vector2(14),
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Shear = -WhiteboardFont.SHEAR,
                            Colour = Colour4.White
                        }
                    ]
                };

                CurrentColour.BindValueChanged(c =>
                {
                    previewBox.Colour = c.NewValue;
                    float luma = 0.299f * c.NewValue.R + 0.587f * c.NewValue.G + 0.114f * c.NewValue.B;
                    paletteIcon.Colour = luma > 0.65f ? Colour4.FromHex("#1F2328") : Colour4.White;
                }, true);
            }

            private IBindable<int> themeHue = null!;

            [BackgroundDependencyLoader]
            private void load()
            {
                themeHue = colours.Hue.GetBoundCopy();
                themeHue.BindValueChanged(_ => shearedContent.BorderColour = colours.Highlight1, true);
            }

            public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
                => shearedContent.ReceivePositionalInputAt(screenSpacePos);

            protected override bool OnHover(HoverEvent e)
            {
                uiSounds?.PlayHover();
                return base.OnHover(e);
            }

            protected override bool OnClick(ClickEvent e)
            {
                uiSounds?.PlayClick();
                return base.OnClick(e);
            }

            public Popover GetPopover() => new ColourPickerPopover(toolState.Colour);
        }

        private partial class ShearedWidthButton : ClickableContainer
        {
            public float StrokeRadius { get; }
            public readonly BindableBool IsActive = new BindableBool();

            private readonly Container shearedBox;
            private readonly Box bg;
            private readonly Circle dot;

            [Resolved]
            private WhiteboardColourProvider colours { get; set; } = null!;

            [Resolved(canBeNull: true)]
            private WhiteboardUISounds? uiSounds { get; set; }

            public ShearedWidthButton(float radius, Action onSelect)
            {
                StrokeRadius = radius;
                Action = onSelect;

                Size = new Vector2(36, 36);
                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;

                float dotDiameter = Math.Clamp(radius * 0.9f + 4f, 5f, 22f);

                Child = shearedBox = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Shear = WhiteboardFont.SHEAR,
                    Masking = true,
                    CornerRadius = 7f,
                    BorderThickness = 2f,
                    Children =
                    [
                        bg = new Box { RelativeSizeAxes = Axes.Both },
                        dot = new Circle
                        {
                            Size = new Vector2(dotDiameter),
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Shear = -WhiteboardFont.SHEAR
                        }
                    ]
                };
            }

            public override bool ReceivePositionalInputAt(Vector2 screenSpacePos)
                => shearedBox.ReceivePositionalInputAt(screenSpacePos);

            private IBindable<int> themeHue = null!;

            [BackgroundDependencyLoader]
            private void load()
            {
                themeHue = colours.Hue.GetBoundCopy();
                themeHue.BindValueChanged(_ => updateVisuals());
                IsActive.BindValueChanged(_ => updateVisuals(), true);
            }

            protected override bool OnHover(HoverEvent e)
            {
                uiSounds?.PlayHover();
                return base.OnHover(e);
            }

            protected override bool OnClick(ClickEvent e)
            {
                uiSounds?.PlayClick();
                return base.OnClick(e);
            }

            private void updateVisuals()
            {
                if (colours == null)
                    return;

                shearedBox.BorderColour = IsActive.Value ? colours.Highlight1 : colours.Background2;
                bg.FadeColour(IsActive.Value ? colours.Highlight1 : colours.Background3, 140, Easing.OutQuint);
                dot.FadeColour(IsActive.Value ? colours.Background6 : colours.Content1, 140, Easing.OutQuint);
            }
        }
    }
}
