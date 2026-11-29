using System.Collections.Specialized;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;
using Whiteboard.App.Audio;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;

namespace Whiteboard.App.UI
{
    /// <summary>
    /// Flush left side overlay panel styled after osu!lazer's SettingsPanel / NotificationsOverlay,
    /// spanning between the top toolbar and bottom footer.
    /// </summary>
    public partial class SlideDrawer : VisibilityContainer
    {
        public const float DRAWER_WIDTH = 280f;

        [Resolved]
        private WhiteboardDocument document { get; set; } = null!;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private WhiteboardUISounds? uiSounds { get; set; }

        private readonly Box background;
        private readonly Box headerBg;
        private readonly Box headerAccent;
        private readonly Box rightBorder;
        private readonly FillFlowContainer<SlideCard> cardsFlow;

        private bool hasInitializedState;

        public SlideDrawer()
        {
            Width = DRAWER_WIDTH;
            RelativeSizeAxes = Axes.Y;
            Padding = new MarginPadding { Top = WhiteboardToolbar.HEIGHT, Bottom = WhiteboardFooter.HEIGHT };
            Alpha = 0;
            X = -DRAWER_WIDTH;

            InternalChild = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Colour = Colour4.Black.Opacity(0.5f),
                    Radius = 18f,
                    Offset = new Vector2(4, 0)
                },
                Children =
                [
                    background = new Box { RelativeSizeAxes = Axes.Both },
                    new TrianglesBackdrop { BaseOpacity = 0.55f },
                    rightBorder = new Box
                    {
                        Width = 2f,
                        RelativeSizeAxes = Axes.Y,
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children =
                        [
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 58f,
                                Children =
                                [
                                    headerBg = new Box { RelativeSizeAxes = Axes.Both },
                                    headerAccent = new Box
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Height = 3f,
                                        Anchor = Anchor.BottomLeft,
                                        Origin = Anchor.BottomLeft
                                    },
                                    new FillFlowContainer
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        AutoSizeAxes = Axes.Both,
                                        Direction = FillDirection.Horizontal,
                                        Margin = new MarginPadding { Left = 18 },
                                        Spacing = new Vector2(10, 0),
                                        Children =
                                        [
                                            new SpriteIcon
                                            {
                                                Icon = FontAwesome.Solid.LayerGroup,
                                                Size = new Vector2(18),
                                                Anchor = Anchor.CentreLeft,
                                                Origin = Anchor.CentreLeft,
                                                Colour = Colour4.White
                                            },
                                            new SpriteText
                                            {
                                                Text = "SLIDES",
                                                Font = WhiteboardFont.TorusAlternate(20, "Bold"),
                                                Anchor = Anchor.CentreLeft,
                                                Origin = Anchor.CentreLeft,
                                                Colour = Colour4.White
                                            }
                                        ]
                                    }
                                ]
                            },
                            new BasicScrollContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                Padding = new MarginPadding { Top = 68, Bottom = 12, Horizontal = 12 },
                                Child = cardsFlow = new FillFlowContainer<SlideCard>
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 8)
                                }
                            }
                        ]
                    }
                ]
            };
        }

        private osu.Framework.Bindables.IBindable<int> themeHue = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            themeHue = colours.Hue.GetBoundCopy();
            themeHue.BindValueChanged(_ =>
            {
                background.FadeColour(colours.Background5, 200, Easing.OutQuint);
                headerBg.FadeColour(colours.Background4, 200, Easing.OutQuint);
                headerAccent.FadeColour(colours.Highlight1, 200, Easing.OutQuint);
                rightBorder.FadeColour(colours.Background2, 200, Easing.OutQuint);
            }, true);

            document.Slides.BindCollectionChanged((_, _) => rebuildCards(), true);
            document.CurrentSlideIndex.BindValueChanged(_ => updateActiveCard(), true);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            hasInitializedState = true;
        }

        protected override void PopIn()
        {
            if (hasInitializedState)
                uiSounds?.PlayPopIn();

            this.FadeIn(250, Easing.OutQuint);
            this.MoveToX(0, 380, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            if (hasInitializedState)
                uiSounds?.PlayPopOut();

            this.FadeOut(200, Easing.OutQuint);
            this.MoveToX(-DRAWER_WIDTH, 320, Easing.OutQuint);
        }

        private void rebuildCards()
        {
            cardsFlow.Clear();

            for (int i = 0; i < document.Slides.Count; i++)
            {
                int slideIndex = i;
                SlideData slide = document.Slides[i];
                cardsFlow.Add(new SlideCard(slideIndex, slide, () => document.GoToSlide(slideIndex)));
            }

            updateActiveCard();
        }

        private void updateActiveCard()
        {
            int active = document.CurrentSlideIndex.Value;
            for (int i = 0; i < cardsFlow.Count; i++)
                cardsFlow[i].SetSelected(i == active);
        }

        private partial class SlideCard : ClickableContainer
        {
            private readonly SlideData slide;
            private readonly Box cardBg;
            private readonly Box accentBar;
            private readonly SpriteText titleText;
            private readonly SpriteText countText;

            [Resolved]
            private WhiteboardColourProvider colours { get; set; } = null!;

            [Resolved(canBeNull: true)]
            private WhiteboardUISounds? uiSounds { get; set; }

            private bool isSelected;

            public SlideCard(int index, SlideData slide, System.Action onSelect)
            {
                this.slide = slide;
                Action = onSelect;

                RelativeSizeAxes = Axes.X;
                Height = 64f;
                Masking = true;
                CornerRadius = 8f;

                InternalChildren =
                [
                    cardBg = new Box { RelativeSizeAxes = Axes.Both },
                    accentBar = new Box
                    {
                        Width = 6f,
                        RelativeSizeAxes = Axes.Y,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft
                    },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding { Left = 18, Right = 12 },
                        Spacing = new Vector2(0, 2),
                        Children =
                        [
                            titleText = new SpriteText
                            {
                                Text = $"Slide {index + 1}",
                                Font = WhiteboardFont.TorusAlternate(17, "SemiBold")
                            },
                            countText = new SpriteText
                            {
                                Font = WhiteboardFont.Torus(14)
                            }
                        ]
                    }
                ];
            }

            private osu.Framework.Bindables.IBindable<int> themeHue = null!;

            [BackgroundDependencyLoader]
            private void load()
            {
                themeHue = colours.Hue.GetBoundCopy();
                themeHue.BindValueChanged(_ => refreshColours());
                slide.Strokes.CollectionChanged += onStrokesChanged;
                updateStrokeCount();
                refreshColours();
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                slide.Strokes.CollectionChanged -= onStrokesChanged;
            }

            private void onStrokesChanged(object? sender, NotifyCollectionChangedEventArgs e) => updateStrokeCount();

            private void updateStrokeCount()
            {
                int count = slide.Strokes.Count;
                countText.Text = count == 1 ? "1 stroke" : $"{count} strokes";
            }

            public void SetSelected(bool selected)
            {
                isSelected = selected;
                refreshColours();
            }

            protected override bool OnHover(HoverEvent e)
            {
                uiSounds?.PlayHover();
                if (!isSelected && colours != null)
                    cardBg.FadeColour(colours.Background2, 120, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                refreshColours();
                base.OnHoverLost(e);
            }

            protected override bool OnClick(ClickEvent e)
            {
                uiSounds?.PlayClick();
                return base.OnClick(e);
            }

            private void refreshColours()
            {
                if (colours == null)
                    return;

                titleText.Colour = colours.Content1;
                countText.Colour = colours.Content2;
                accentBar.FadeColour(isSelected ? colours.Highlight1 : colours.Background2, 150, Easing.OutQuint);
                cardBg.FadeColour(isSelected ? colours.Background2 : colours.Background3, 150, Easing.OutQuint);
            }
        }
    }
}
