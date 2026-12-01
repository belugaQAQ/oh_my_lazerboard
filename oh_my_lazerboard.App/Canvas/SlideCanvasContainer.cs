using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Input.StateChanges;
using osuTK;
using osuTK.Input;
using Whiteboard.App.Audio;
using Whiteboard.App.Diagnostics;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// Centers a fixed 16:9 slide paper frame inside the osu!lazer workspace
    /// with mouse wheel zoom, Space/Middle/Right-drag pan, two-finger pinch/pan,
    /// and a floating osu!lazer-styled zoom HUD pill.
    /// </summary>
    public partial class SlideCanvasContainer : Container
    {
        public SlideCanvas Canvas { get; }
        public CanvasViewportState Viewport { get; } = new CanvasViewportState();

        [Resolved]
        private WhiteboardDocument document { get; set; } = null!;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        [Resolved]
        private WhiteboardToolState toolState { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private WhiteboardDiagnostics? diagnostics { get; set; }

        public Func<Vector2, bool>? IsTouchBlockedByOverlay { get; set; }

        private readonly Container viewportStage;
        private readonly Container paperTransform;
        private readonly ZoomHudPill zoomHud;

        private IBindable<int> currentSlideIndex = null!;

        private MouseButton? activePanButton;
        private Vector2 lastPanScreenPos;
        private readonly Dictionary<TouchSource, Vector2> activeTouches = new Dictionary<TouchSource, Vector2>();
        private bool isPinching;
        private TouchSource? pinchTouchA;
        private TouchSource? pinchTouchB;

        public SlideCanvasContainer()
        {
            RelativeSizeAxes = Axes.Both;
            Masking = true;
            Padding = new MarginPadding
            {
                Top = 54,
                Bottom = 92,
                Horizontal = 28
            };

            InternalChildren =
            [
                viewportStage = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = paperTransform = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Child = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            FillMode = FillMode.Fit,
                            FillAspectRatio = 16f / 9f,
                            Masking = true,
                            CornerRadius = 10f,
                            EdgeEffect = new EdgeEffectParameters
                            {
                                Type = EdgeEffectType.Shadow,
                                Colour = Colour4.Black.Opacity(0.55f),
                                Radius = 24f,
                                Offset = new Vector2(0, 6)
                            },
                            Child = new DrawSizePreservingFillContainer
                            {
                                TargetDrawSize = SlideCanvas.SLIDE_SIZE,
                                Child = Canvas = new SlideCanvas()
                            }
                        }
                    }
                },
                zoomHud = new ZoomHudPill(ZoomOut, ResetView, ZoomIn)
                {
                    Anchor = Anchor.BottomRight,
                    Origin = Anchor.BottomRight,
                    Margin = new MarginPadding { Right = 8, Bottom = 4 }
                }
            ];

            Canvas.OnTouchDownIntercept = handleTouchDown;
            Canvas.OnTouchMoveIntercept = handleTouchMove;
            Canvas.OnTouchUpIntercept = handleTouchUp;
            Canvas.IsTouchBlockedByOverlay = isCanvasTouchBlocked;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Viewport.Zoom.BindValueChanged(e =>
            {
                paperTransform.Scale = new Vector2(e.NewValue);
                Canvas.UpdateViewportZoom(e.NewValue);
                zoomHud.SetZoom(e.NewValue);
            }, true);

            Viewport.Pan.BindValueChanged(e =>
            {
                paperTransform.Position = e.NewValue;
            }, true);

            currentSlideIndex = document.CurrentSlideIndex.GetBoundCopy();
            currentSlideIndex.BindValueChanged(_ => ResetView());

            toolState.MultiTouchEnabled.BindValueChanged(_ => resetTouchPinchState());
        }

        public void ZoomIn()
        {
            Viewport.ZoomAroundFocalPoint(1.25f, Vector2.Zero, viewportStage.DrawSize);
            diagnostics?.LogEvent("Viewport", $"Zoom={Viewport.Zoom.Value * 100f:F0}%");
        }

        public void ZoomOut()
        {
            Viewport.ZoomAroundFocalPoint(0.8f, Vector2.Zero, viewportStage.DrawSize);
            diagnostics?.LogEvent("Viewport", $"Zoom={Viewport.Zoom.Value * 100f:F0}%");
        }

        public void ResetView()
        {
            if (Viewport.IsDefault)
                return;

            Viewport.Reset();
            diagnostics?.LogEvent("Viewport", "ResetView");
        }

        protected override bool OnScroll(ScrollEvent e)
        {
            if (MathF.Abs(e.ScrollDelta.Y) < 0.001f)
                return false;

            float factor = MathF.Pow(1.15f, e.ScrollDelta.Y);
            Vector2 focalFromCentre = viewportStage.ToLocalSpace(e.ScreenSpaceMousePosition) - viewportStage.DrawSize * 0.5f;
            Viewport.ZoomAroundFocalPoint(factor, focalFromCentre, viewportStage.DrawSize);
            return true;
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (e.CurrentState.Mouse.LastSource is ISourcedFromTouch)
                return false;

            bool spacePan = e.Button == MouseButton.Left && e.CurrentState.Keyboard.Keys.IsPressed(Key.Space);
            if (e.Button == MouseButton.Middle || e.Button == MouseButton.Right || spacePan)
            {
                activePanButton = e.Button;
                lastPanScreenPos = e.ScreenSpaceMousePosition;
                return true;
            }

            return base.OnMouseDown(e);
        }

        protected override bool OnMouseMove(MouseMoveEvent e)
        {
            if (activePanButton is MouseButton btn && btn != MouseButton.Left)
            {
                if (!e.CurrentState.Mouse.IsPressed(btn))
                {
                    activePanButton = null;
                    return base.OnMouseMove(e);
                }

                Vector2 current = viewportStage.ToLocalSpace(e.ScreenSpaceMousePosition);
                Vector2 previous = viewportStage.ToLocalSpace(lastPanScreenPos);
                lastPanScreenPos = e.ScreenSpaceMousePosition;
                Viewport.PanBy(current - previous, viewportStage.DrawSize);
                return true;
            }

            return base.OnMouseMove(e);
        }

        protected override bool OnDragStart(DragStartEvent e)
        {
            if (e.CurrentState.Mouse.LastSource is ISourcedFromTouch)
                return false;

            return activePanButton == MouseButton.Left && e.Button == MouseButton.Left;
        }

        protected override void OnDrag(DragEvent e)
        {
            if (activePanButton != MouseButton.Left)
                return;

            Vector2 current = viewportStage.ToLocalSpace(e.ScreenSpaceMousePosition);
            Vector2 previous = viewportStage.ToLocalSpace(lastPanScreenPos);
            lastPanScreenPos = e.ScreenSpaceMousePosition;
            Viewport.PanBy(current - previous, viewportStage.DrawSize);
        }

        protected override void OnDragEnd(DragEndEvent e)
        {
            if (activePanButton == MouseButton.Left)
                activePanButton = null;

            base.OnDragEnd(e);
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            if (activePanButton == e.Button)
                activePanButton = null;

            base.OnMouseUp(e);
        }

        private bool isCanvasTouchBlocked(Vector2 screenSpacePos)
            => !viewportStage.ReceivePositionalInputAt(screenSpacePos)
               || zoomHud.ReceivePositionalInputAt(screenSpacePos)
               || IsTouchBlockedByOverlay?.Invoke(screenSpacePos) == true;

        private void resetTouchPinchState()
        {
            activeTouches.Clear();
            isPinching = false;
            pinchTouchA = null;
            pinchTouchB = null;
        }

        protected override bool OnTouchDown(TouchDownEvent e)
        {
            if (isCanvasTouchBlocked(e.ScreenSpaceTouchDownPosition) || toolState.MultiTouchEnabled.Value)
                return false;

            handleTouchDown(e);
            return true;
        }

        protected override void OnTouchMove(TouchMoveEvent e)
        {
            handleTouchMove(e);
        }

        protected override void OnTouchUp(TouchUpEvent e)
        {
            handleTouchUp(e);
        }

        private bool handleTouchDown(TouchDownEvent e)
        {
            if (toolState.MultiTouchEnabled.Value)
                return false;

            activeTouches[e.Touch.Source] = e.ScreenSpaceTouchDownPosition;

            if (activeTouches.Count >= 2)
            {
                if (!isPinching)
                {
                    isPinching = true;
                    Canvas.CancelActiveTouchSessions();
                }

                assignPinchPair();
                return true;
            }

            return isPinching;
        }

        private void handleTouchMove(TouchMoveEvent e)
        {
            if (!activeTouches.TryGetValue(e.Touch.Source, out Vector2 prevScreenPos))
                return;

            Vector2 nextScreenPos = e.ScreenSpaceTouch.Position;
            if (Vector2.DistanceSquared(prevScreenPos, nextScreenPos) < 1e-6f)
                return;

            if (isPinching &&
                pinchTouchA.HasValue &&
                pinchTouchB.HasValue &&
                activeTouches.TryGetValue(pinchTouchA.Value, out Vector2 oldA) &&
                activeTouches.TryGetValue(pinchTouchB.Value, out Vector2 oldB))
            {
                Vector2 newA = e.Touch.Source == pinchTouchA.Value ? nextScreenPos : oldA;
                Vector2 newB = e.Touch.Source == pinchTouchB.Value ? nextScreenPos : oldB;

                Vector2 localOldA = viewportStage.ToLocalSpace(oldA);
                Vector2 localOldB = viewportStage.ToLocalSpace(oldB);
                Vector2 localNewA = viewportStage.ToLocalSpace(newA);
                Vector2 localNewB = viewportStage.ToLocalSpace(newB);

                Vector2 halfSize = viewportStage.DrawSize * 0.5f;
                Vector2 oldMid = (localOldA + localOldB) * 0.5f - halfSize;
                Vector2 newMid = (localNewA + localNewB) * 0.5f - halfSize;

                float oldDist = Vector2.Distance(localOldA, localOldB);
                float newDist = Vector2.Distance(localNewA, localNewB);
                float scaleFactor = oldDist > 10f ? newDist / oldDist : 1f;

                Viewport.ApplyPinchAndPan(oldMid, newMid, scaleFactor, viewportStage.DrawSize);
            }

            activeTouches[e.Touch.Source] = nextScreenPos;
        }

        private void handleTouchUp(TouchUpEvent e)
        {
            activeTouches.Remove(e.Touch.Source);

            if (activeTouches.Count >= 2)
            {
                assignPinchPair();
            }
            else
            {
                pinchTouchA = null;
                pinchTouchB = null;
            }

            if (activeTouches.Count == 0)
                isPinching = false;
        }

        private void assignPinchPair()
        {
            pinchTouchA = null;
            pinchTouchB = null;

            foreach (TouchSource source in activeTouches.Keys)
            {
                if (!pinchTouchA.HasValue)
                    pinchTouchA = source;
                else if (!pinchTouchB.HasValue)
                {
                    pinchTouchB = source;
                    break;
                }
            }
        }

        private partial class ZoomHudPill : CompositeDrawable
        {
            private readonly Container shearedBg;
            private readonly Box background;
            private readonly SpriteText zoomText;

            [Resolved]
            private WhiteboardColourProvider colours { get; set; } = null!;

            private IBindable<int> themeHue = null!;

            public ZoomHudPill(Action onZoomOut, Action onReset, Action onZoomIn)
            {
                AutoSizeAxes = Axes.Both;

                InternalChild = shearedBg = new Container
                {
                    AutoSizeAxes = Axes.Both,
                    Shear = WhiteboardFont.SHEAR,
                    Masking = true,
                    CornerRadius = 7f,
                    BorderThickness = 1.5f,
                    EdgeEffect = new EdgeEffectParameters
                    {
                        Type = EdgeEffectType.Shadow,
                        Colour = Colour4.Black.Opacity(0.35f),
                        Radius = 8f,
                        Offset = new Vector2(0, 2)
                    },
                    Children =
                    [
                        background = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Alpha = 0.88f
                        },
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Padding = new MarginPadding { Horizontal = 4, Vertical = 3 },
                            Spacing = new Vector2(2, 0),
                            Children =
                            [
                                new ZoomHudIconButton(FontAwesome.Solid.Minus, onZoomOut),
                                new ZoomResetButton(onReset, out zoomText),
                                new ZoomHudIconButton(FontAwesome.Solid.Plus, onZoomIn)
                            ]
                        }
                    ]
                };
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                themeHue = colours.Hue.GetBoundCopy();
                themeHue.BindValueChanged(_ =>
                {
                    background.Colour = colours.Background4;
                    shearedBg.BorderColour = colours.Highlight1.Opacity(0.65f);
                }, true);
            }

            public void SetZoom(float zoom)
            {
                zoomText.Text = $"{MathF.Round(zoom * 100f):0}%";
            }

            private partial class ZoomHudIconButton : ClickableContainer
            {
                private readonly Box hoverBox;

                [Resolved(canBeNull: true)]
                private WhiteboardUISounds? uiSounds { get; set; }

                public ZoomHudIconButton(IconUsage icon, Action action)
                {
                    Size = new Vector2(26, 26);
                    Masking = true;
                    CornerRadius = 5f;
                    Action = action;

                    Children =
                    [
                        hoverBox = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Colour4.White,
                            Alpha = 0
                        },
                        new SpriteIcon
                        {
                            Icon = icon,
                            Size = new Vector2(11),
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Shear = -WhiteboardFont.SHEAR,
                            Colour = Colour4.White
                        }
                    ];
                }

                protected override bool OnHover(HoverEvent e)
                {
                    uiSounds?.PlayHover();
                    hoverBox.FadeTo(0.15f, 120, Easing.OutQuint);
                    return base.OnHover(e);
                }

                protected override void OnHoverLost(HoverLostEvent e)
                {
                    hoverBox.FadeOut(120, Easing.OutQuint);
                    base.OnHoverLost(e);
                }

                protected override bool OnClick(ClickEvent e)
                {
                    uiSounds?.PlayClick();
                    return base.OnClick(e);
                }
            }

            private partial class ZoomResetButton : ClickableContainer
            {
                private readonly Box hoverBox;

                [Resolved(canBeNull: true)]
                private WhiteboardUISounds? uiSounds { get; set; }

                public ZoomResetButton(Action onReset, out SpriteText label)
                {
                    Size = new Vector2(54, 26);
                    Masking = true;
                    CornerRadius = 5f;
                    Action = onReset;

                    Children =
                    [
                        hoverBox = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Colour4.White,
                            Alpha = 0
                        },
                        label = new SpriteText
                        {
                            Text = "100%",
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Shear = -WhiteboardFont.SHEAR,
                            Font = WhiteboardFont.TorusAlternate(13, "SemiBold"),
                            Colour = Colour4.White
                        }
                    ];
                }

                protected override bool OnHover(HoverEvent e)
                {
                    uiSounds?.PlayHover();
                    hoverBox.FadeTo(0.15f, 120, Easing.OutQuint);
                    return base.OnHover(e);
                }

                protected override void OnHoverLost(HoverLostEvent e)
                {
                    hoverBox.FadeOut(120, Easing.OutQuint);
                    base.OnHoverLost(e);
                }

                protected override bool OnClick(ClickEvent e)
                {
                    uiSounds?.PlayClick();
                    return base.OnClick(e);
                }
            }
        }
    }
}
