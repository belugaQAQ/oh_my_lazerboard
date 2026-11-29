using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osuTK;
using Whiteboard.App.Audio;
using Whiteboard.App.Canvas;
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
                                RelativeSizeAxes = Axes.Both,
                                Padding = new MarginPadding { Top = 58f },
                                Child = new LazerScrollContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Right = 2 },
                                    Child = cardsFlow = new FillFlowContainer<SlideCard>
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Padding = new MarginPadding { Top = 10, Bottom = 12, Left = 12, Right = 16 },
                                        Direction = FillDirection.Vertical,
                                        Spacing = new Vector2(0, 8)
                                    }
                                }
                            },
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
                                                Text = "页面列表",
                                                Font = WhiteboardFont.TorusAlternate(20, "Bold"),
                                                Anchor = Anchor.CentreLeft,
                                                Origin = Anchor.CentreLeft,
                                                Colour = Colour4.White
                                            }
                                        ]
                                    }
                                ]
                            }
                        ]
                    }
                ]
            };
        }

        private readonly Dictionary<SlideData, SlideCard> cardsBySlide = new Dictionary<SlideData, SlideCard>();

        private IBindable<int> themeHue = null!;
        private IBindable<int> currentSlideIndex = null!;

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

            document.Slides.BindCollectionChanged(onSlidesChanged, true);

            currentSlideIndex = document.CurrentSlideIndex.GetBoundCopy();
            currentSlideIndex.BindValueChanged(_ => updateActiveCard(), true);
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

            foreach (SlideCard card in cardsFlow)
                card.RefreshThumbnailIfDirty();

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

        private void onSlidesChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add when e.NewItems != null:
                    foreach (SlideData slide in e.NewItems)
                        addCard(slide);
                    break;

                case NotifyCollectionChangedAction.Remove when e.OldItems != null:
                    foreach (SlideData slide in e.OldItems)
                    {
                        if (cardsBySlide.Remove(slide, out SlideCard? card))
                            cardsFlow.Remove(card, true);
                    }
                    break;

                default:
                    rebuildCards();
                    return;
            }

            syncCardIndices();
            updateActiveCard();
        }

        private void rebuildCards()
        {
            cardsFlow.Clear();
            cardsBySlide.Clear();

            foreach (SlideData slide in document.Slides)
                addCard(slide);

            syncCardIndices();
            updateActiveCard();
        }

        private void addCard(SlideData slide)
        {
            if (cardsBySlide.ContainsKey(slide))
                return;

            var card = new SlideCard(slide);
            cardsBySlide[slide] = card;
            cardsFlow.Add(card);
        }

        private void syncCardIndices()
        {
            for (int i = 0; i < document.Slides.Count; i++)
            {
                int slideIndex = i;
                SlideData slide = document.Slides[i];
                if (cardsBySlide.TryGetValue(slide, out SlideCard? card))
                {
                    card.UpdateIndex(slideIndex, () => document.GoToSlide(slideIndex));
                    cardsFlow.SetLayoutPosition(card, slideIndex);
                }
            }
        }

        private void updateActiveCard()
        {
            SlideData? activeSlide = document.CurrentSlideIndex.Value >= 0 && document.CurrentSlideIndex.Value < document.Slides.Count
                ? document.CurrentSlide
                : null;

            foreach ((SlideData slide, SlideCard card) in cardsBySlide)
                card.SetSelected(slide == activeSlide);
        }

        private partial class SlideCard : ClickableContainer
        {
            private readonly SlideData slide;
            private readonly Box cardBg;
            private readonly Box accentBar;
            private readonly Container thumbnailFrame;
            private readonly SlideThumbnail thumbnail;
            private readonly SpriteText titleText;
            private readonly SpriteText countText;

            [Resolved]
            private WhiteboardColourProvider colours { get; set; } = null!;

            [Resolved(canBeNull: true)]
            private WhiteboardUISounds? uiSounds { get; set; }

            private bool isSelected;

            public SlideCard(SlideData slide)
            {
                this.slide = slide;

                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;
                Masking = true;
                CornerRadius = 8f;

                InternalChildren =
                [
                    cardBg = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Colour4.Transparent
                    },
                    accentBar = new Box
                    {
                        Width = 6f,
                        RelativeSizeAxes = Axes.Y,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Colour = Colour4.Transparent
                    },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding { Left = 14, Right = 10, Top = 8, Bottom = 8 },
                        Spacing = new Vector2(0, 6),
                        Children =
                        [
                            thumbnailFrame = new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 128f,
                                Masking = true,
                                CornerRadius = 6f,
                                BorderThickness = 1.5f,
                                Child = thumbnail = new SlideThumbnail(slide)
                            },
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 20f,
                                Children =
                                [
                                    titleText = new SpriteText
                                    {
                                        Font = WhiteboardFont.TorusAlternate(15, "SemiBold"),
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft
                                    },
                                    countText = new SpriteText
                                    {
                                        Font = WhiteboardFont.Torus(13),
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight
                                    }
                                ]
                            }
                        ]
                    }
                ];
            }

            public void UpdateIndex(int index, Action onSelect)
            {
                Action = onSelect;
                titleText.Text = $"第 {index + 1} 页";
            }

            public void RefreshThumbnailIfDirty() => thumbnail.RefreshIfDirty();

            private IBindable<int> themeHue = null!;

            [BackgroundDependencyLoader]
            private void load()
            {
                themeHue = colours.Hue.GetBoundCopy();
                themeHue.BindValueChanged(_ => refreshColours());
                slide.Strokes.CollectionChanged += onStrokesChanged;
                updateStrokeCount();
                refreshColours(immediate: true);
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                slide.Strokes.CollectionChanged -= onStrokesChanged;
            }

            private void onStrokesChanged(object? sender, NotifyCollectionChangedEventArgs e) => updateStrokeCount();

            private void updateStrokeCount()
            {
                countText.Text = $"{slide.Strokes.Count} 笔";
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

            private void refreshColours(bool immediate = false)
            {
                if (colours == null)
                    return;

                titleText.Colour = colours.Content1;
                countText.Colour = colours.Content2;
                thumbnailFrame.BorderColour = isSelected ? colours.Highlight1 : colours.Background1;

                Colour4 accentTarget = isSelected ? colours.Highlight1 : colours.Background2;
                Colour4 bgTarget = isSelected ? colours.Background2 : colours.Background3;

                if (immediate)
                {
                    accentBar.Colour = accentTarget;
                    cardBg.Colour = bgTarget;
                }
                else
                {
                    accentBar.FadeColour(accentTarget, 150, Easing.OutQuint);
                    cardBg.FadeColour(bgTarget, 150, Easing.OutQuint);
                }
            }
        }

        private partial class LazerScrollContainer : BasicScrollContainer
        {
            protected override ScrollbarContainer CreateScrollbar(Direction direction) => new LazerScrollbar(direction);

            private partial class LazerScrollbar : ScrollbarContainer
            {
                private const float scrollbar_width = 6f;

                private readonly Box box;

                [Resolved]
                private WhiteboardColourProvider colours { get; set; } = null!;

                private IBindable<int> themeHue = null!;
                private Colour4 defaultColour;
                private Colour4 hoverColour;
                private Colour4 highlightColour;
                private bool isHovered;
                private bool isDragged;

                protected override float MinimumDimSize => scrollbar_width * 3;

                public LazerScrollbar(Direction direction)
                    : base(direction)
                {
                    CornerRadius = 3f;
                    Size = new Vector2(scrollbar_width);
                    Margin = new MarginPadding { Horizontal = 3, Vertical = 4 };
                    Masking = true;

                    Child = box = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Colour4.Transparent
                    };
                }

                [BackgroundDependencyLoader]
                private void load()
                {
                    themeHue = colours.Hue.GetBoundCopy();
                    themeHue.BindValueChanged(_ =>
                    {
                        defaultColour = colours.Highlight1.Opacity(0.45f);
                        hoverColour = colours.Highlight1.Opacity(0.8f);
                        highlightColour = colours.Highlight1;
                        box.Colour = isDragged ? highlightColour : isHovered ? hoverColour : defaultColour;
                    }, true);
                }

                public override void ResizeTo(float val, int duration = 0, Easing easing = Easing.None)
                {
                    this.ResizeTo(new Vector2(scrollbar_width)
                    {
                        [(int)ScrollDirection] = val
                    }, duration, easing);
                }

                protected override bool OnHover(HoverEvent e)
                {
                    isHovered = true;
                    if (!isDragged)
                        box.FadeColour(hoverColour, 100);
                    return true;
                }

                protected override void OnHoverLost(HoverLostEvent e)
                {
                    isHovered = false;
                    if (!isDragged)
                        box.FadeColour(defaultColour, 100);
                }

                protected override bool OnMouseDown(MouseDownEvent e)
                {
                    if (!base.OnMouseDown(e))
                        return false;

                    isDragged = true;
                    box.FadeColour(highlightColour, 100);
                    return true;
                }

                protected override void OnMouseUp(MouseUpEvent e)
                {
                    if (e.Button == osuTK.Input.MouseButton.Left)
                    {
                        isDragged = false;
                        box.FadeColour(isHovered ? hoverColour : defaultColour, 100);
                    }

                    base.OnMouseUp(e);
                }
            }
        }
    }
}
