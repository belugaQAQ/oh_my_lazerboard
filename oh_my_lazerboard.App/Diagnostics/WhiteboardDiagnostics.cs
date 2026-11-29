using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Logging;
using osu.Framework.Platform;
using Whiteboard.App.Model;

namespace Whiteboard.App.Diagnostics
{
    /// <summary>
    /// Diagnostic event logger and background watchdog that detects update-thread hitches,
    /// UI freezes, memory growth, and unhandled exceptions, writing a persistent log to
    /// <c>%APPDATA%\oh_my_lazerboard\logs\oh_my_lazerboard-diag.log</c>.
    /// </summary>
    public partial class WhiteboardDiagnostics : Component
    {
        private const double hitch_threshold_ms = 150.0;
        private const double freeze_threshold_seconds = 2.0;
        private const int heartbeat_interval_seconds = 5;
        private const int snapshot_refresh_ms = 500;

        [Resolved(canBeNull: true)]
        private GameHost? host { get; set; }

        [Resolved(canBeNull: true)]
        private WhiteboardDocument? document { get; set; }

        public string LogFilePath { get; private set; } = string.Empty;

        private readonly object fileLock = new object();
        private readonly CancellationTokenSource watchdogCts = new CancellationTokenSource();

        private StreamWriter? writer;
        private GameHost? hookedHost;
        private Thread? watchdogThread;
        private Process? currentProcess;

        private bool initialized;
        private int disposed;

        private long lastHeartbeatTicks;
        private long prevUpdateTicks;
        private long lastSnapshotRefreshTicks;
        private long freezeStartTicks;
        private int freezeReported;

        private int cachedSlideIndex;
        private int cachedSlideCount;
        private int cachedStrokeCount;
        private int cachedPointCount;
        private double cachedFps;

        private string lastAction = "startup";

        /// <summary>
        /// Opens the diagnostic log file and starts the background watchdog thread.
        /// Safe to call multiple times; subsequent calls are no-ops.
        /// </summary>
        public void Initialize(GameHost? gameHost)
        {
            lock (fileLock)
            {
                if (initialized || Volatile.Read(ref disposed) != 0)
                    return;

                initialized = true;

                try
                {
                    string directory = gameHost != null
                        ? gameHost.Storage.GetFullPath("logs", true)
                        : Path.Combine(Path.GetTempPath(), "oh_my_lazerboard", "logs");

                    Directory.CreateDirectory(directory);
                    LogFilePath = Path.Combine(directory, "oh_my_lazerboard-diag.log");

                    var stream = new FileStream(LogFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
                    {
                        AutoFlush = true
                    };
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Failed to initialize oh_my_lazerboard-diag.log");
                }

                try
                {
                    currentProcess = Process.GetCurrentProcess();
                }
                catch
                {
                    currentProcess = null;
                }

                long now = Stopwatch.GetTimestamp();
                Interlocked.Exchange(ref lastHeartbeatTicks, now);
                lastSnapshotRefreshTicks = now;

                if (gameHost != null)
                {
                    hookedHost = gameHost;
                    hookedHost.ExceptionThrown += onHostException;
                }

                AppDomain.CurrentDomain.UnhandledException += onUnhandledException;
                TaskScheduler.UnobservedTaskException += onUnobservedTaskException;

                writeLineLocked("Session", $"=== oh_my_lazerboard diagnostics started (PID={Environment.ProcessId}, OS={Environment.OSVersion}) ===");

                watchdogThread = new Thread(watchdogLoop)
                {
                    IsBackground = true,
                    Name = "WhiteboardDiagnosticsWatchdog"
                };
                watchdogThread.Start();
            }
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Initialize(host);
        }

        /// <summary>
        /// Appends a timestamped diagnostic event to the log file and updates the last-action breadcrumb.
        /// </summary>
        public void LogEvent(string category, string message)
        {
            if (Volatile.Read(ref disposed) != 0)
                return;

            string summary = $"[{category}] {message}";
            Volatile.Write(ref lastAction, summary);

            lock (fileLock)
            {
                writeLineLocked(category, message);
            }
        }

        protected override void Update()
        {
            base.Update();

            if (!initialized || Volatile.Read(ref disposed) != 0)
                return;

            long now = Stopwatch.GetTimestamp();
            Interlocked.Exchange(ref lastHeartbeatTicks, now);

            if (prevUpdateTicks != 0)
            {
                double gapMs = (double)(now - prevUpdateTicks) * 1000.0 / Stopwatch.Frequency;
                if (gapMs >= hitch_threshold_ms)
                {
                    refreshSnapshot(now);
                    string msg = $"Update frame gap {gapMs.ToString("F1", CultureInfo.InvariantCulture)}ms | {formatSnapshot()} | last={Volatile.Read(ref lastAction)}";
                    writeUrgent("HITCH", msg);
                }
            }

            prevUpdateTicks = now;

            if (Interlocked.Exchange(ref freezeReported, 0) == 1)
            {
                long startTicks = Interlocked.Read(ref freezeStartTicks);
                double stalledSec = startTicks > 0 ? (double)(now - startTicks) / Stopwatch.Frequency : 0.0;
                string msg = $"Update thread resumed after {stalledSec.ToString("F2", CultureInfo.InvariantCulture)}s | {formatSnapshot()}";
                writeUrgent("RECOVERED", msg);
            }

            double sinceRefreshMs = (double)(now - lastSnapshotRefreshTicks) * 1000.0 / Stopwatch.Frequency;
            if (sinceRefreshMs >= snapshot_refresh_ms)
                refreshSnapshot(now);
        }

        private void refreshSnapshot(long nowTicks)
        {
            lastSnapshotRefreshTicks = nowTicks;

            if (Clock != null)
                cachedFps = Clock.FramesPerSecond;

            if (document == null)
                return;

            try
            {
                int slideIndex = document.CurrentSlideIndex.Value;
                int slideCount = document.Slides.Count;
                SlideData? slide = document.CurrentSlide;

                int strokes = 0;
                int points = 0;

                if (slide != null)
                {
                    strokes = slide.Strokes.Count;
                    for (int i = 0; i < slide.Strokes.Count; i++)
                        points += slide.Strokes[i].Points.Count;
                }

                Volatile.Write(ref cachedSlideIndex, slideIndex);
                Volatile.Write(ref cachedSlideCount, slideCount);
                Volatile.Write(ref cachedStrokeCount, strokes);
                Volatile.Write(ref cachedPointCount, points);
            }
            catch
            {
                // Ignore transient inspection errors during teardown.
            }
        }

        private void watchdogLoop()
        {
            int heartbeatCounter = 0;
            int freezeRepeatCounter = 0;

            while (!watchdogCts.IsCancellationRequested)
            {
                if (watchdogCts.Token.WaitHandle.WaitOne(1000))
                    break;

                if (Volatile.Read(ref disposed) != 0)
                    break;

                long now = Stopwatch.GetTimestamp();
                long lastTicks = Interlocked.Read(ref lastHeartbeatTicks);
                double stallSec = (double)(now - lastTicks) / Stopwatch.Frequency;

                if (stallSec >= freeze_threshold_seconds)
                {
                    bool firstNotice = Interlocked.CompareExchange(ref freezeReported, 1, 0) == 0;
                    if (firstNotice)
                    {
                        Interlocked.Exchange(ref freezeStartTicks, lastTicks);
                        freezeRepeatCounter = 0;
                    }
                    else
                    {
                        freezeRepeatCounter++;
                    }

                    if (firstNotice || freezeRepeatCounter >= heartbeat_interval_seconds)
                    {
                        freezeRepeatCounter = 0;
                        string msg = $"Update thread stalled for {stallSec.ToString("F1", CultureInfo.InvariantCulture)}s | {formatSnapshot()} | {formatMemory()} | last={Volatile.Read(ref lastAction)}";
                        writeUrgent("FREEZE", msg);
                    }

                    heartbeatCounter = 0;
                    continue;
                }

                heartbeatCounter++;
                if (heartbeatCounter >= heartbeat_interval_seconds)
                {
                    heartbeatCounter = 0;
                    string msg = $"fps={cachedFps.ToString("F1", CultureInfo.InvariantCulture)} {formatSnapshot()} {formatMemory()} last={Volatile.Read(ref lastAction)}";
                    lock (fileLock)
                    {
                        writeLineLocked("Heartbeat", msg);
                    }
                }
            }
        }

        private string formatSnapshot()
        {
            int idx = Volatile.Read(ref cachedSlideIndex) + 1;
            int count = Volatile.Read(ref cachedSlideCount);
            int strokes = Volatile.Read(ref cachedStrokeCount);
            int points = Volatile.Read(ref cachedPointCount);
            return $"slide={idx}/{count} strokes={strokes} points={points}";
        }

        private string formatMemory()
        {
            double managedMb = GC.GetTotalMemory(false) / (1024.0 * 1024.0);
            double workingMb = 0.0;

            try
            {
                if (currentProcess != null)
                {
                    currentProcess.Refresh();
                    workingMb = currentProcess.WorkingSet64 / (1024.0 * 1024.0);
                }
            }
            catch
            {
                // Best effort process memory read.
            }

            return $"managedMB={managedMb.ToString("F1", CultureInfo.InvariantCulture)} workingMB={workingMb.ToString("F1", CultureInfo.InvariantCulture)}";
        }

        private void writeUrgent(string category, string message)
        {
            lock (fileLock)
            {
                writeLineLocked(category, message);
            }

            Logger.Log($"[{category}] {message}", LoggingTarget.Runtime, LogLevel.Important);
        }

        private void writeLineLocked(string category, string message)
        {
            if (writer == null)
                return;

            try
            {
                string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
                writer.WriteLine($"{timestamp} [{category}] {message}");
            }
            catch
            {
                // Avoid throwing inside diagnostic logging.
            }
        }

        private bool onHostException(Exception ex)
        {
            writeUrgent("ERROR", $"Host.ExceptionThrown: {ex}");
            return false;
        }

        private void onUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            writeUrgent("FATAL", $"UnhandledException (terminating={e.IsTerminating}): {e.ExceptionObject}");
        }

        private void onUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            writeUrgent("ERROR", $"UnobservedTaskException: {e.Exception}");
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            if (hookedHost != null)
            {
                hookedHost.ExceptionThrown -= onHostException;
                hookedHost = null;
            }

            AppDomain.CurrentDomain.UnhandledException -= onUnhandledException;
            TaskScheduler.UnobservedTaskException -= onUnobservedTaskException;

            try
            {
                watchdogCts.Cancel();
                watchdogThread?.Join(500);
            }
            catch
            {
                // Ignore shutdown race.
            }

            lock (fileLock)
            {
                writeLineLocked("Session", "=== oh_my_lazerboard diagnostics ended ===");
                writer?.Dispose();
                writer = null;
            }

            currentProcess?.Dispose();
            currentProcess = null;
            watchdogCts.Dispose();
        }
    }
}
