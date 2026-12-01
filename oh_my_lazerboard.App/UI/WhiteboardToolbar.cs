using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osuTK;
using Whiteboard.App.History;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;

namespace Whiteboard.App.UI
{
    /// <summary>
    /// Full-width 40px flush top toolbar faithfully styled after osu!lazer's Toolbar.
    /// </summary>
    public partial class WhiteboardToolbar : CompositeDrawable
    {
        public const float HEIGHT = 40f;

        [Resolved]
        private WhiteboardDocument document { get; set; } = null!;

        [Resolved]
        private CommandHistory history { get; set; } = null!;

        [Resolved]
        private WhiteboardToolState toolState { get; set; } = null!;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private Whiteboard.App.Diagnostics.WhiteboardDiagnostics? diagnostics { get; set; }

        private readonly BindableBool drawerOpen;

        private readonly Box bottomAccentLine;
        private readonly SpriteText pageLabel;
        private readonly SpriteText clockText;

        private readonly LazerToolbarButton drawerButton;
        private readonly LazerToolbarButton prevButton;
        private readonly LazerToolbarButton nextButton;
        private readonly LazerToolbarButton deleteButton;
        private readonly LazerToolbarButton undoButton;
        private readonly LazerToolbarButton redoButton;
        private readonly LazerToolbarButton multiTouchButton;
        private readonly LazerToolbarButton boardToggleButton;
        private IBindable<int> themeHue = null!;
        private int lastClockSecond = -1;

        public WhiteboardToolbar(BindableBool drawerOpen)
        {
            this.drawerOpen = new BindableBool { BindTarget = drawerOpen };

            RelativeSizeAxes = Axes.X;
            Height = HEIGHT;
            Anchor = Anchor.TopLeft;
            Origin = Anchor.TopLeft;

            InternalChildren =
            [
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = WhiteboardColourProvider.Gray(0.1f)
                },
                bottomAccentLine = new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 2f,
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    Alpha = 0.65f
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Padding = new MarginPadding { Left = 4 },
                    Children =
                    [
                        drawerButton = new LazerToolbarButton(FontAwesome.Solid.LayerGroup, "页面", width: 92f)
                        {
                            Action = () => drawerOpen.Toggle()
                        },
                        prevButton = new LazerToolbarButton(FontAwesome.Solid.ChevronLeft)
                        {
                            Action = () => document.PreviousSlide()
                        },
                        new Container
                        {
                            Size = new Vector2(72, HEIGHT),
                            Child = pageLabel = new SpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Font = WhiteboardFont.TorusAlternate(16, "Bold"),
                                Colour = Colour4.White
                            }
                        },
                        nextButton = new LazerToolbarButton(FontAwesome.Solid.ChevronRight)
                        {
                            Action = () => document.NextSlide()
                        },
                        new LazerToolbarButton(FontAwesome.Solid.Plus)
                        {
                            Action = () =>
                            {
                                diagnostics?.LogEvent("Toolbar", "AddSlide");
                                document.AddSlide();
                            }
                        },
                        deleteButton = new LazerToolbarButton(FontAwesome.Solid.TrashAlt)
                        {
                            Action = () =>
                            {
                                diagnostics?.LogEvent("Toolbar", "DeleteCurrentSlide");
                                document.DeleteCurrentSlide();
                            }
                        }
                    ]
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Padding = new MarginPadding { Right = 8 },
                    Children =
                    [
                        undoButton = new LazerToolbarButton(FontAwesome.Solid.Undo)
                        {
                            Action = () =>
                            {
                                diagnostics?.LogEvent("Toolbar", "Undo");
                                history.Undo();
                            }
                        },
                        redoButton = new LazerToolbarButton(FontAwesome.Solid.Redo)
                        {
                            Action = () =>
                            {
                                diagnostics?.LogEvent("Toolbar", "Redo");
                                history.Redo();
                            }
                        },
                        multiTouchButton = new LazerToolbarButton(FontAwesome.Solid.HandPaper, "多指书写", width: 104f)
                        {
                            Action = () =>
                            {
                                toolState.MultiTouchEnabled.Toggle();
                                diagnostics?.LogEvent("Toolbar", $"MultiTouch={toolState.MultiTouchEnabled.Value}");
                            }
                        },
                        boardToggleButton = new LazerToolbarButton(FontAwesome.Solid.Adjust)
                        {
                            Action = () =>
                            {
                                toolState.DarkBoardMode.Toggle();
                                diagnostics?.LogEvent("Toolbar", $"DarkBoard={toolState.DarkBoardMode.Value}");
                            }
                        },
                        new LazerToolbarButton(FontAwesome.Solid.Palette)
                        {
                            Action = () =>
                            {
                                colours.CycleColourScheme();
                                diagnostics?.LogEvent("Toolbar", $"ThemeHue={colours.Hue.Value}");
                            }
                        },
                        new Container
                        {
                            Size = new Vector2(86, HEIGHT),
                            Child = clockText = new SpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Font = WhiteboardFont.TorusAlternate(15, "Regular"),
                                Colour = Colour4.White.Opacity(0.85f)
                            }
                        }
                    ]
                }
            ];
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            themeHue = colours.Hue.GetBoundCopy();
            themeHue.BindValueChanged(_ =>
            {
                bottomAccentLine.FadeColour(colours.Highlight1, 200, Easing.OutQuint);
            }, true);

            drawerButton.IsActive.BindTo(drawerOpen);
            multiTouchButton.IsActive.BindTo(toolState.MultiTouchEnabled);
            boardToggleButton.IsActive.BindTo(toolState.DarkBoardMode);
            undoButton.Enabled.BindTo(history.CanUndo);
            redoButton.Enabled.BindTo(history.CanRedo);

            document.CurrentSlideIndex.BindValueChanged(_ => updateSlideState());
            document.Slides.BindCollectionChanged((_, _) => updateSlideState(), true);
        }

        protected override void Update()
        {
            base.Update();

            DateTime now = DateTime.Now;
            if (now.Second != lastClockSecond)
            {
                lastClockSecond = now.Second;
                clockText.Text = now.ToString("HH:mm:ss");
            }
        }

        private void updateSlideState()
        {
            int index = document.CurrentSlideIndex.Value;
            int total = document.Slides.Count;

            pageLabel.Text = $"{index + 1} / {total}";
            prevButton.Enabled.Value = index > 0;
            nextButton.Enabled.Value = index < total - 1;
            deleteButton.Enabled.Value = total > 1;
        }
    }
}
