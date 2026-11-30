using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MaodieDesktop
{
    internal enum ActionId
    {
        Idle, RunRight, RunLeft, Wave, Jump, Hiss, Wait, Work, Review
    }

    internal sealed class Clip
    {
        internal const int Columns = 8;
        internal static readonly Clip[] All = {
            new Clip(0, 280, 110, 110, 140, 140, 320),
            new Clip(1, 120, 120, 120, 120, 120, 120, 120, 220),
            new Clip(2, 120, 120, 120, 120, 120, 120, 120, 220),
            new Clip(3, 140, 140, 140, 280),
            new Clip(4, 140, 140, 140, 140, 280),
            new Clip(5, 140, 140, 140, 140, 140, 140, 140, 240),
            new Clip(6, 150, 150, 150, 150, 150, 260),
            new Clip(7, 120, 120, 120, 120, 120, 220),
            new Clip(8, 150, 150, 150, 150, 150, 280)
        };

        internal static readonly Clip ClickHiss = new Clip(5, 2, new[] { 45, 140, 75, 75, 95, 130 });

        internal readonly int Row;
        private readonly int firstColumn;
        internal readonly int[] Durations;
        internal readonly int Duration;

        private Clip(int row, params int[] durations) : this(row, 0, durations) { }

        private Clip(int row, int firstColumn, int[] durations)
        {
            Row = row;
            this.firstColumn = firstColumn;
            Durations = durations;
            foreach (int milliseconds in durations)
                Duration += milliseconds;
        }

        internal int FrameAt(long elapsed)
        {
            long offset = Math.Max(0, elapsed) % Duration;
            for (int i = 0; i < Durations.Length; i++)
            {
                if (offset < Durations[i])
                    return Row * Columns + firstColumn + i;
                offset -= Durations[i];
            }
            throw new InvalidOperationException("Animation timeline is inconsistent.");
        }
    }

    internal sealed class Behavior
    {
        private readonly Random random;
        private Clip action;
        private long actionStarted;
        private long idleStarted;
        internal long NextHiss { get; private set; }

        internal Behavior(Random random, long now, int intervalMinimum, int intervalMaximum)
        {
            this.random = random;
            idleStarted = now;
            ResetHiss(now, intervalMinimum, intervalMaximum);
        }

        internal void ResetHiss(long now, int minimum, int maximum)
        {
            NextHiss = now + random.Next(minimum * 1000, maximum * 1000 + 1);
        }

        internal void Play(ActionId next, long now, int minimum, int maximum, bool fromClick = false)
        {
            action = next == ActionId.Idle ? null :
                next == ActionId.Hiss && fromClick ? Clip.ClickHiss : Clip.All[(int)next];
            actionStarted = now;
            idleStarted = now;
            ResetHiss(now, minimum, maximum);
        }

        internal int FrameAt(long now, bool allowRandom, int minimum, int maximum,
            ActionId? drag, long dragStarted, int? look)
        {
            if (drag.HasValue)
                return Clip.All[(int)drag.Value].FrameAt(now - dragStarted);

            if (action != null)
            {
                if (now - actionStarted < action.Duration)
                    return action.FrameAt(now - actionStarted);
                action = null;
                idleStarted = now;
            }

            if (allowRandom && now >= NextHiss)
            {
                Play(ActionId.Hiss, now, minimum, maximum);
                return Clip.All[(int)ActionId.Hiss].FrameAt(0);
            }

            if (look.HasValue)
                return 9 * Clip.Columns + look.Value;

            return Clip.All[(int)ActionId.Idle].FrameAt(now - idleStarted);
        }

        internal static int? LookDirection(Point point, Point origin, int deadZone, int range)
        {
            int x = point.X - origin.X;
            int y = point.Y - origin.Y;
            double distance = (double)x * x + (double)y * y;
            if (distance < (double)deadZone * deadZone || distance > (double)range * range)
                return null;

            double sector = Math.Atan2(x, -y) * 8 / Math.PI;
            return ((int)Math.Floor(sector + 0.5) + 16) % 16;
        }
    }

    internal sealed class Preferences
    {
        internal int Scale = 75;
        internal bool AlwaysOnTop = true;
        internal bool FollowPointer = true;
        internal bool Sound;
        internal int Interval = 1;
        internal Point? Position;

        internal static readonly int[] Minimums = { 0, 35, 75, 150 };
        internal static readonly int[] Maximums = { 0, 85, 150, 300 };
        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MaodieDesktop", "settings.ini");
        private static readonly string LegacySettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MaodieDesktopDemo", "settings.ini");

        internal static Preferences Read()
        {
            Preferences result = new Preferences();
            try
            {
                string path = File.Exists(SettingsPath) ? SettingsPath : LegacySettingsPath;
                if (!File.Exists(path))
                    return result;

                Dictionary<string, int> values = new Dictionary<string, int>();
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] parts = line.Split(new[] { '=' }, 2);
                    int value;
                    if (parts.Length == 2 && int.TryParse(parts[1], NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out value))
                        values[parts[0]] = value;
                }

                int scale, valueX, valueY, interval, top, follow, sound;
                if (values.TryGetValue("Scale", out scale) && Array.IndexOf(PetWindow.Scales, scale) >= 0)
                    result.Scale = scale;
                if (values.TryGetValue("Interval", out interval) && interval >= 0 &&
                    interval < Minimums.Length)
                    result.Interval = interval;
                if (values.TryGetValue("Top", out top))
                    result.AlwaysOnTop = top != 0;
                if (values.TryGetValue("Follow", out follow))
                    result.FollowPointer = follow != 0;
                if (values.TryGetValue("Sound", out sound))
                    result.Sound = sound != 0;
                if (values.TryGetValue("X", out valueX) && values.TryGetValue("Y", out valueY))
                    result.Position = new Point(valueX, valueY);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return result;
        }

        internal void Save()
        {
            string temporary = SettingsPath + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
                List<string> lines = new List<string> {
                    "Scale=" + Scale,
                    "Interval=" + Interval,
                    "Top=" + (AlwaysOnTop ? 1 : 0),
                    "Follow=" + (FollowPointer ? 1 : 0),
                    "Sound=" + (Sound ? 1 : 0)
                };
                if (Position.HasValue)
                {
                    lines.Add("X=" + Position.Value.X.ToString(CultureInfo.InvariantCulture));
                    lines.Add("Y=" + Position.Value.Y.ToString(CultureInfo.InvariantCulture));
                }
                File.WriteAllLines(temporary, lines);
                if (File.Exists(SettingsPath))
                    File.Replace(temporary, SettingsPath, null);
                else
                    File.Move(temporary, SettingsPath);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal sealed class PetWindow : Form
    {
        internal const int CellWidth = 192;
        internal const int CellHeight = 208;
        internal static readonly int[] Scales = { 50, 75, 100, 125, 150 };
        private const int Rows = 11;
        private const int DragThreshold = 4;

        private readonly Preferences settings;
        private readonly Bitmap atlas;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly System.Windows.Forms.Timer ticker;
        private readonly Behavior behavior;
        private readonly HissAudio audio;
        private readonly ContextMenuStrip menu;
        private readonly NotifyIcon tray;
        private readonly Icon trayIcon;
        private readonly ToolStripMenuItem showItem;
        private readonly ToolStripMenuItem followItem;
        private readonly ToolStripMenuItem topItem;
        private readonly ToolStripMenuItem[] scaleItems = new ToolStripMenuItem[Scales.Length];
        private readonly ToolStripMenuItem[] intervalItems = new ToolStripMenuItem[Preferences.Minimums.Length];

        private LayeredSurface surface;
        private int shownFrame = -1;
        private bool pressed;
        private bool dragged;
        private Point downAt;
        private Point windowAtDown;
        private int previousX;
        private ActionId? dragAction;
        private long dragStarted;
        private bool closing;
        private bool settingsOpen;
        private int lastAudioFrame = -1;

        internal PetWindow(Preferences settings)
        {
            this.settings = settings;
            audio = new HissAudio();
            using (Stream image = Assembly.GetExecutingAssembly().GetManifestResourceStream("Maodie.Atlas.png"))
            using (Bitmap loaded = new Bitmap(image))
                atlas = new Bitmap(loaded);
            if (atlas.Size != new Size(CellWidth * Clip.Columns, CellHeight * Rows))
                throw new InvalidDataException("The embedded pet atlas has unexpected dimensions.");

            Text = "耄耋桌宠";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            TopMost = settings.AlwaysOnTop;
            DoubleBuffered = false;
            SetPetSize(settings.Scale);
            Location = FitToScreen(settings.Position ?? DefaultPosition(), Size);

            behavior = new Behavior(new Random(), clock.ElapsedMilliseconds, Minimum, Maximum);
            menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            showItem = new ToolStripMenuItem("隐藏耄耋", null, delegate { ToggleVisibility(); });
            menu.Items.Add(showItem);
            menu.Items.Add("现在哈一下", null, delegate { Preview(ActionId.Hiss); });
            ToolStripMenuItem actions = new ToolStripMenuItem("试动作");
            AddAction(actions, "待机", ActionId.Idle);
            AddAction(actions, "向右跑", ActionId.RunRight);
            AddAction(actions, "向左跑", ActionId.RunLeft);
            AddAction(actions, "挥爪", ActionId.Wave);
            AddAction(actions, "跳跃", ActionId.Jump);
            AddAction(actions, "哈气", ActionId.Hiss);
            AddAction(actions, "等待", ActionId.Wait);
            AddAction(actions, "工作", ActionId.Work);
            AddAction(actions, "检查", ActionId.Review);
            menu.Items.Add(actions);

            ToolStripMenuItem intervals = new ToolStripMenuItem("自己哈气的频率");
            for (int i = 0; i < intervalItems.Length; i++)
            {
                int choice = i;
                intervalItems[i] = new ToolStripMenuItem(PreferencesDialog.IntervalNames[i], null, delegate {
                    settings.Interval = choice;
                    behavior.ResetHiss(clock.ElapsedMilliseconds, Minimum, Maximum);
                    settings.Save();
                });
                intervals.DropDownItems.Add(intervalItems[i]);
            }
            menu.Items.Add(intervals);

            ToolStripMenuItem sizes = new ToolStripMenuItem("大小");
            for (int i = 0; i < Scales.Length; i++)
            {
                int scale = Scales[i];
                scaleItems[i] = new ToolStripMenuItem(scale + "%", null, delegate { ResizePet(scale); });
                sizes.DropDownItems.Add(scaleItems[i]);
            }
            menu.Items.Add(sizes);
            followItem = new ToolStripMenuItem("追踪光标", null, delegate {
                settings.FollowPointer = !settings.FollowPointer;
                settings.Save();
                RenderCurrentFrame();
            });
            topItem = new ToolStripMenuItem("总在最前", null, delegate {
                settings.AlwaysOnTop = !settings.AlwaysOnTop;
                TopMost = settings.AlwaysOnTop;
                settings.Save();
            });
            menu.Items.Add(followItem);
            menu.Items.Add(topItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("设置…", null, delegate { OpenSettings(); });
            menu.Items.Add("移回屏幕右下角", null, delegate { ResetPosition(); });
            menu.Items.Add("退出耄耋", null, delegate { Close(); });
            menu.Opening += delegate { UpdateMenu(); };

            using (Bitmap iconImage = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (Graphics graphics = Graphics.FromImage(iconImage))
                {
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(atlas, new Rectangle(1, 0, 30, 32),
                        new Rectangle(0, 0, CellWidth, CellHeight), GraphicsUnit.Pixel);
                }
                IntPtr handle = iconImage.GetHicon();
                try
                {
                    using (Icon transient = Icon.FromHandle(handle))
                        trayIcon = (Icon)transient.Clone();
                }
                finally { Native.DestroyIcon(handle); }
            }
            tray = new NotifyIcon { Icon = trayIcon, Text = "耄耋桌宠",
                ContextMenuStrip = menu, Visible = true };
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs eventArgs) {
                if (eventArgs.Button == MouseButtons.Left)
                    ToggleVisibility();
            };

            ticker = new System.Windows.Forms.Timer { Interval = 16 };
            ticker.Tick += delegate { RenderCurrentFrame(); };
            Cursor = Cursors.Hand;
        }

        private int Minimum { get { return Preferences.Minimums[settings.Interval]; } }
        private int Maximum { get { return Preferences.Maximums[settings.Interval]; } }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= Native.Layered | Native.ToolWindow | Native.NoActivate;
                return parameters;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RenderCurrentFrame();
            ticker.Start();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { }

        private void AddAction(ToolStripMenuItem parent, string name, ActionId action)
        {
            parent.DropDownItems.Add(name, null, delegate { Preview(action); });
        }

        private void UpdateMenu()
        {
            showItem.Text = Visible ? "隐藏耄耋" : "显示耄耋";
            followItem.Checked = settings.FollowPointer;
            topItem.Checked = settings.AlwaysOnTop;
            for (int i = 0; i < scaleItems.Length; i++)
                scaleItems[i].Checked = settings.Scale == Scales[i];
            for (int i = 0; i < intervalItems.Length; i++)
                intervalItems[i].Checked = settings.Interval == i;
        }

        private void Preview(ActionId action, bool fromClick = false)
        {
            if (!Visible)
                ToggleVisibility();
            behavior.Play(action, clock.ElapsedMilliseconds, Minimum, Maximum, fromClick);
            shownFrame = -1;
            RenderCurrentFrame();
        }

        private void OpenSettings()
        {
            if (settingsOpen)
                return;
            settingsOpen = true;
            try
            {
                using (PreferencesDialog dialog = new PreferencesDialog(settings, audio.Play))
                {
                    if (dialog.ShowDialog() != DialogResult.OK)
                        return;

                    bool resized = settings.Scale != dialog.ScaleChoice;
                    settings.Interval = dialog.IntervalChoice;
                    settings.FollowPointer = dialog.FollowChoice;
                    settings.AlwaysOnTop = dialog.TopChoice;
                    settings.Sound = dialog.SoundChoice;
                    TopMost = settings.AlwaysOnTop;
                    if (!settings.Sound)
                        audio.Stop();
                    if (resized)
                        ResizePet(dialog.ScaleChoice);
                    behavior.ResetHiss(clock.ElapsedMilliseconds, Minimum, Maximum);
                    settings.Save();
                }
            }
            finally
            {
                settingsOpen = false;
                RenderCurrentFrame();
            }
        }

        private Point DefaultPosition()
        {
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            return new Point(screen.Right - Width - 44, screen.Bottom - Height - 28);
        }

        private void ResetPosition()
        {
            Location = FitToScreen(DefaultPosition(), Size);
            SavePosition();
        }

        private void ToggleVisibility()
        {
            if (Visible)
            {
                ticker.Stop();
                audio.Stop();
                Hide();
                return;
            }
            behavior.Play(ActionId.Idle, clock.ElapsedMilliseconds, Minimum, Maximum);
            Show();
            shownFrame = -1;
            lastAudioFrame = -1;
            RenderCurrentFrame();
            ticker.Start();
        }

        private void SetPetSize(int scale)
        {
            Size = new Size(CellWidth * scale / 100, CellHeight * scale / 100);
        }

        private void ResizePet(int scale)
        {
            Point anchor = new Point(Right, Bottom);
            settings.Scale = scale;
            SetPetSize(scale);
            Location = FitToScreen(new Point(anchor.X - Width, anchor.Y - Height), Size);
            SavePosition();
            shownFrame = -1;
            RenderCurrentFrame();
        }

        internal static Point FitToScreen(Point point, Size size)
        {
            Rectangle proposed = new Rectangle(point, size);
            Rectangle area = Screen.FromRectangle(proposed).WorkingArea;
            int x = Math.Max(area.Left, Math.Min(point.X, area.Right - size.Width));
            int y = Math.Max(area.Top, Math.Min(point.Y, area.Bottom - size.Height));
            return new Point(x, y);
        }

        private void SavePosition()
        {
            settings.Position = Location;
            settings.Save();
        }

        private void RenderCurrentFrame()
        {
            if (closing || !Visible)
                return;

            if (surface == null || surface.Size != Size)
            {
                if (surface != null)
                    surface.Dispose();
                surface = new LayeredSurface(Size);
                shownFrame = -1;
            }

            long now = clock.ElapsedMilliseconds;
            Point faceCenter = new Point(Left + Width / 2, Top + Height * 36 / 100);
            int? look = settings.FollowPointer && !pressed && !menu.Visible && !settingsOpen
                ? Behavior.LookDirection(Cursor.Position, faceCenter, Math.Max(10, Width / 12), Width * 2)
                : (int?)null;
            bool allowRandom = settings.Interval != 0 && !pressed && !menu.Visible && !settingsOpen;
            int frame = behavior.FrameAt(now, allowRandom, Minimum, Maximum, dragAction, dragStarted, look);
            const int hissPeak = 5 * Clip.Columns + 3;
            if (settings.Sound && frame == hissPeak && lastAudioFrame != hissPeak)
                audio.Play();
            lastAudioFrame = frame;
            if (shownFrame == frame)
                return;

            Rectangle source = new Rectangle(frame % Clip.Columns * CellWidth,
                frame / Clip.Columns * CellHeight, CellWidth, CellHeight);
            surface.Draw(Handle, atlas, source, Location);
            shownFrame = frame;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;
            pressed = true;
            dragged = false;
            downAt = Cursor.Position;
            windowAtDown = Location;
            previousX = downAt.X;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressed)
                return;
            Point cursor = Cursor.Position;
            int x = cursor.X - downAt.X;
            int y = cursor.Y - downAt.Y;
            if (!dragged && Math.Abs(x) < DragThreshold && Math.Abs(y) < DragThreshold)
                return;

            bool firstMove = !dragged;
            dragged = true;
            Location = new Point(windowAtDown.X + x, windowAtDown.Y + y);
            int stepX = cursor.X - previousX;
            if (firstMove || Math.Abs(stepX) >= 3)
            {
                ActionId next = (firstMove ? x : stepX) >= 0 ? ActionId.RunRight : ActionId.RunLeft;
                if (dragAction != next)
                {
                    dragAction = next;
                    dragStarted = clock.ElapsedMilliseconds;
                }
            }
            previousX = cursor.X;
            RenderCurrentFrame();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right)
            {
                menu.Show(Cursor.Position);
                return;
            }
            if (e.Button != MouseButtons.Left || !pressed)
                return;

            bool moved = dragged;
            pressed = false;
            dragged = false;
            dragAction = null;
            Capture = false;
            if (moved)
            {
                Location = FitToScreen(Location, Size);
                SavePosition();
                Preview(ActionId.Idle);
            }
            else
            {
                Preview(ActionId.Hiss, fromClick: true);
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!pressed || Capture)
                return;
            pressed = false;
            dragged = false;
            dragAction = null;
            Location = FitToScreen(Location, Size);
            SavePosition();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel)
                return;
            closing = true;
            ticker.Stop();
            SavePosition();
            tray.Visible = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (ticker != null) ticker.Dispose();
                if (tray != null) tray.Dispose();
                if (trayIcon != null) trayIcon.Dispose();
                if (menu != null) menu.Dispose();
                if (surface != null) surface.Dispose();
                if (atlas != null) atlas.Dispose();
                if (audio != null) audio.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class LayeredSurface : IDisposable
    {
        internal readonly Size Size;
        private readonly IntPtr memoryDc;
        private readonly IntPtr bitmap;
        private readonly IntPtr bits;
        private readonly IntPtr oldObject;
        private readonly Bitmap buffer;
        private readonly byte[] pixels;

        internal LayeredSurface(Size size)
        {
            Size = size;
            buffer = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            pixels = new byte[size.Width * size.Height * 4];

            memoryDc = Native.CreateCompatibleDC(IntPtr.Zero);
            if (memoryDc == IntPtr.Zero)
            {
                Dispose();
                throw new System.ComponentModel.Win32Exception();
            }
            Native.BitmapInfo info = new Native.BitmapInfo {
                HeaderSize = 40, Width = size.Width, Height = -size.Height, Planes = 1, BitCount = 32
            };
            bitmap = Native.CreateDIBSection(memoryDc, ref info, 0, out bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero)
            {
                Dispose();
                throw new System.ComponentModel.Win32Exception();
            }
            oldObject = Native.SelectObject(memoryDc, bitmap);
        }

        internal void Draw(IntPtr window, Bitmap atlas, Rectangle source, Point location)
        {
            Rectangle destination = new Rectangle(Point.Empty, Size);
            using (Graphics graphics = Graphics.FromImage(buffer))
            {
                graphics.Clear(Color.Transparent);
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
                graphics.DrawImage(atlas, destination, source, GraphicsUnit.Pixel);
            }

            BitmapData data = buffer.LockBits(destination, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                if (data.Stride != Size.Width * 4)
                    throw new InvalidOperationException("Unexpected sprite buffer stride.");
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            }
            finally { buffer.UnlockBits(data); }

            Marshal.Copy(pixels, 0, bits, pixels.Length);
            Native.Coordinates target = new Native.Coordinates { X = location.X, Y = location.Y };
            Native.Coordinates origin = new Native.Coordinates();
            Native.Coordinates dimensions = new Native.Coordinates { X = Size.Width, Y = Size.Height };
            Native.Blend blend = new Native.Blend { Opacity = 255, AlphaFormat = 1 };
            if (!Native.UpdateLayeredWindow(window, IntPtr.Zero, ref target, ref dimensions,
                memoryDc, ref origin, 0, ref blend, 2))
                throw new System.ComponentModel.Win32Exception();
        }

        public void Dispose()
        {
            if (oldObject != IntPtr.Zero) Native.SelectObject(memoryDc, oldObject);
            if (bitmap != IntPtr.Zero) Native.DeleteObject(bitmap);
            if (memoryDc != IntPtr.Zero) Native.DeleteDC(memoryDc);
            buffer.Dispose();
        }
    }

    internal static class Native
    {
        internal const int Layered = 0x80000;
        internal const int ToolWindow = 0x80;
        internal const int NoActivate = 0x8000000;

        [StructLayout(LayoutKind.Sequential)]
        internal struct Coordinates { internal int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Blend { internal byte Operation, Flags, Opacity, AlphaFormat; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BitmapInfo
        {
            internal uint HeaderSize;
            internal int Width, Height;
            internal ushort Planes, BitCount;
            internal uint Compression, ImageSize;
            internal int XResolution, YResolution;
            internal uint PaletteColors, ImportantColors, ColorTable;
        }

        [DllImport("user32.dll")]
        internal static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        internal static extern bool DestroyIcon(IntPtr icon);

        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateCompatibleDC(IntPtr dc);

        [DllImport("gdi32.dll", SetLastError = true)]
        internal static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info,
            uint usage, out IntPtr bits, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr SelectObject(IntPtr dc, IntPtr item);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteObject(IntPtr item);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteDC(IntPtr dc);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destinationDc,
            ref Coordinates destination, ref Coordinates size, IntPtr sourceDc,
            ref Coordinates source, uint colorKey, ref Blend blend, uint flags);
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (Mutex instance = new Mutex(true, @"Local\MaodieDesktop", out first))
            {
                if (!first)
                {
                    MessageBox.Show("耄耋已经在运行。可以在任务栏托盘找到它。", "耄耋桌宠",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e) {
                    MessageBox.Show(e.Exception.Message, "耄耋桌宠", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Application.Exit();
                };
                try
                {
                    using (PetWindow window = new PetWindow(Preferences.Read()))
                        Application.Run(window);
                }
                catch (Exception error)
                {
                    MessageBox.Show(error.Message, "耄耋桌宠", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
