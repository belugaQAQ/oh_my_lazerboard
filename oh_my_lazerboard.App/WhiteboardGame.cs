using System.Collections.Generic;
using System.Drawing;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.IO.Stores;
using osu.Game.Resources;
using osuTK.Input;
using Whiteboard.App.Audio;
using Whiteboard.App.Canvas;
using Whiteboard.App.History;
using Whiteboard.App.Input;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;
using Whiteboard.App.UI;

namespace Whiteboard.App
{
    public partial class WhiteboardGame : osu.Framework.Game
    {
        private DependencyContainer dependencies = null!;

        private readonly WhiteboardColourProvider colourProvider = new WhiteboardColourProvider();
        private readonly WhiteboardDocument document = new WhiteboardDocument();
        private readonly CommandHistory history = new CommandHistory();
        private readonly WhiteboardToolState toolState = new WhiteboardToolState();
        private readonly TouchStateTracker touchTracker = new TouchStateTracker();
        private readonly WhiteboardUISounds uiSounds = new WhiteboardUISounds();
        private readonly StrokeTextureCache strokeTextureCache = new StrokeTextureCache();
        private readonly BindableBool slideDrawerOpen = new BindableBool(false);

        private SlideCanvasContainer canvasContainer = null!;
        private SlideDrawer slideDrawer = null!;

        protected override UserInputManager CreateUserInputManager() => new WhiteboardUserInputManager();

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
            => dependencies = new DependencyContainer(base.CreateChildDependencies(parent));

        protected override IDictionary<FrameworkSetting, object> GetFrameworkConfigDefaults()
        {
            return new Dictionary<FrameworkSetting, object>
            {
                { FrameworkSetting.WindowMode, WindowMode.Windowed },
                { FrameworkSetting.WindowedSize, new Size(1280, 720) },
                { FrameworkSetting.FrameSync, FrameSync.VSync }
            };
        }

        private readonly Whiteboard.App.Diagnostics.WhiteboardDiagnostics diagnostics = new Whiteboard.App.Diagnostics.WhiteboardDiagnostics();

        [BackgroundDependencyLoader]
        private void load()
        {
            if (Host.Window != null)
                Host.Window.Title = "oh_my_lazerboard";

            diagnostics.Initialize(Host);

            Resources.AddStore(new DllResourceStore(OsuResources.ResourceAssembly));
            initialiseFonts();

            dependencies.CacheAs(colourProvider);
            dependencies.CacheAs(document);
            dependencies.CacheAs(history);
            dependencies.CacheAs(toolState);
            dependencies.CacheAs(touchTracker);
            dependencies.CacheAs(uiSounds);
            dependencies.CacheAs(strokeTextureCache);
            dependencies.CacheAs(diagnostics);

            slideDrawerOpen.BindValueChanged(open =>
            {
                if (slideDrawer != null)
                    slideDrawer.State.Value = open.NewValue ? Visibility.Visible : Visibility.Hidden;

                canvasContainer?.MoveToX(open.NewValue ? 24f : 0f, 380, Easing.OutQuint);
                diagnostics.LogEvent("UI", $"SlideDrawer={(open.NewValue ? "Open" : "Closed")}");
            });

            Children =
            [
                diagnostics,
                touchTracker,
                uiSounds,
                new SafeAreaContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = new PopoverContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children =
                        [
                            new TrianglesBackdrop(),
                            canvasContainer = new SlideCanvasContainer(),
                            slideDrawer = new SlideDrawer(),
                            new WhiteboardToolbar(slideDrawerOpen),
                            new WhiteboardFooter()
                        ]
                    }
                }
            ];

            canvasContainer.IsTouchBlockedByOverlay = screenSpacePos =>
                ColourPickerPopover.HasOpenPopover ||
                (slideDrawer.State.Value == Visibility.Visible && slideDrawer.ReceivePositionalInputAt(screenSpacePos));

            diagnostics.LogEvent("Lifecycle", $"Startup complete; log={diagnostics.LogFilePath}");
        }

        private void initialiseFonts()
        {
            var chillFontStore = new FontStore(
                Host.Renderer,
                scaleAdjust: 30f,
                minFilterMode: osu.Framework.Graphics.Textures.TextureFilteringMode.Linear);

            addEmbeddedFont(chillFontStore, "ChillRoundF-Regular", "ChillRoundFRegular.ttf");
            addEmbeddedFont(chillFontStore, "ChillRoundF-Bold", "ChillRoundFBold.ttf");
            Fonts.AddStore(chillFontStore);

            AddFont(Resources, @"Fonts/Noto/Noto-Basic");
            AddFont(Resources, @"Fonts/Noto/Noto-CJK-Basic");
        }

        private static void addEmbeddedFont(FontStore targetStore, string fontName, string fileName)
        {
            System.Reflection.Assembly assembly = typeof(WhiteboardGame).Assembly;
            string? resourceName = null;

            foreach (string candidate in assembly.GetManifestResourceNames())
            {
                if (candidate.EndsWith(fileName, System.StringComparison.Ordinal))
                {
                    resourceName = candidate;
                    break;
                }
            }

            if (resourceName == null)
                return;

            using System.IO.Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream != null)
                targetStore.AddTextureSource(new TrueTypeGlyphStore(fontName, stream, renderEmSize: 36f));
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Repeat)
                return false;

            if (e.ControlPressed)
            {
                switch (e.Key)
                {
                    case Key.Z:
                        diagnostics.LogEvent("Shortcut", e.ShiftPressed ? "Ctrl+Shift+Z Redo" : "Ctrl+Z Undo");
                        return e.ShiftPressed ? history.Redo() : history.Undo();

                    case Key.Y:
                        diagnostics.LogEvent("Shortcut", "Ctrl+Y Redo");
                        return history.Redo();

                    case Key.N:
                        diagnostics.LogEvent("Shortcut", "Ctrl+N AddSlide");
                        document.AddSlide();
                        return true;

                    case Key.Number0:
                    case Key.Keypad0:
                        canvasContainer.ResetView();
                        diagnostics.LogEvent("Shortcut", "Ctrl+0 ResetView");
                        return true;

                    case Key.Plus:
                    case Key.KeypadPlus:
                        canvasContainer.ZoomIn();
                        diagnostics.LogEvent("Shortcut", "Ctrl++ ZoomIn");
                        return true;

                    case Key.Minus:
                    case Key.KeypadMinus:
                        canvasContainer.ZoomOut();
                        diagnostics.LogEvent("Shortcut", "Ctrl+- ZoomOut");
                        return true;
                }
            }

            switch (e.Key)
            {
                case Key.Number1:
                    diagnostics.LogEvent("Shortcut", "Tool=Select");
                    toolState.ActiveTool.Value = WhiteboardTool.Select;
                    return true;

                case Key.Number2:
                    diagnostics.LogEvent("Shortcut", "Tool=Pen");
                    toolState.ActiveTool.Value = WhiteboardTool.Pen;
                    return true;

                case Key.Number3:
                    diagnostics.LogEvent("Shortcut", "Tool=Highlighter");
                    toolState.ActiveTool.Value = WhiteboardTool.Highlighter;
                    return true;

                case Key.Number4:
                    diagnostics.LogEvent("Shortcut", "Tool=Eraser");
                    toolState.ActiveTool.Value = WhiteboardTool.Eraser;
                    return true;

                case Key.Left:
                case Key.PageUp:
                    diagnostics.LogEvent("Shortcut", "PreviousSlide");
                    return document.PreviousSlide();

                case Key.Right:
                case Key.PageDown:
                    diagnostics.LogEvent("Shortcut", "NextSlide");
                    return document.NextSlide();

                case Key.Delete:
                case Key.BackSpace:
                    diagnostics.LogEvent("Shortcut", "DeleteSelection");
                    canvasContainer.Canvas.DeleteSelection();
                    return true;
            }

            return base.OnKeyDown(e);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            strokeTextureCache.Dispose();
        }
    }
}
