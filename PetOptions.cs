using System;
using System.Drawing;
using System.IO;
using System.Media;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MaodieDesktop
{
    internal static class StartupRegistration
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "MaodieDesktop";
        private static string Command { get { return "\"" + Application.ExecutablePath + "\""; } }

        internal static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                return key != null && string.Equals(key.GetValue(ValueName) as string, Command,
                    StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static void Set(bool enabled)
        {
            if (enabled)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                    key.SetValue(ValueName, Command, RegistryValueKind.String);
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (key != null) key.DeleteValue(ValueName, false);
            }
        }
    }

    internal sealed class HissAudio : IDisposable
    {
        private readonly Stream stream;
        private readonly SoundPlayer player;

        internal HissAudio()
        {
            stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Maodie.Hiss.wav");
            player = new SoundPlayer(stream);
        }

        internal void Play()
        {
            try { player.Play(); }
            catch (InvalidOperationException) { }
            catch (TimeoutException) { }
            catch (FileNotFoundException) { }
        }

        internal void Stop()
        {
            player.Stop();
        }

        public void Dispose()
        {
            player.Stop();
            player.Dispose();
            stream.Dispose();
        }
    }

    internal sealed class PreferencesDialog : Form
    {
        internal static readonly string[] IntervalNames = {
            "关闭", "偶尔（35–85 秒）", "少一点（75–150 秒）", "很少（150–300 秒）"
        };

        private readonly ComboBox scale = new ComboBox();
        private readonly ComboBox interval = new ComboBox();
        private readonly CheckBox follow = new CheckBox { Text = "让耄耋追踪附近的光标" };
        private readonly CheckBox top = new CheckBox { Text = "让耄耋浮在其他窗口前面" };
        private readonly CheckBox sound = new CheckBox { Text = "播放哈气音效" };
        private readonly CheckBox startup = new CheckBox { Text = "登录 Windows 时启动耄耋" };
        private readonly bool startupWasEnabled;

        internal int ScaleChoice { get { return PetWindow.Scales[scale.SelectedIndex]; } }
        internal int IntervalChoice { get { return interval.SelectedIndex; } }
        internal bool FollowChoice { get { return follow.Checked; } }
        internal bool TopChoice { get { return top.Checked; } }
        internal bool SoundChoice { get { return sound.Checked; } }

        internal PreferencesDialog(Preferences preferences, Action sampleSound)
        {
            Text = "耄耋设置";
            ShowIcon = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(425, 292);

            TableLayoutPanel layout = new TableLayoutPanel {
                Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 10),
                ColumnCount = 2, RowCount = 8
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49));
            for (int i = 0; i < 7; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, i == 0 ? 34 : 30));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Label title = new Label {
                AutoSize = true, Text = "耄耋桌宠", Font = new Font(Font, FontStyle.Bold),
                Anchor = AnchorStyles.Left
            };
            layout.Controls.Add(title, 0, 0);
            layout.SetColumnSpan(title, 2);

            scale.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (int size in PetWindow.Scales) scale.Items.Add(size + "%");
            scale.SelectedIndex = Array.IndexOf(PetWindow.Scales, preferences.Scale);
            interval.DropDownStyle = ComboBoxStyle.DropDownList;
            interval.Items.AddRange(IntervalNames);
            interval.SelectedIndex = preferences.Interval;
            AddField(layout, "宠物大小", scale, 1);
            AddField(layout, "自己哈气的频率", interval, 2);

            follow.Checked = preferences.FollowPointer;
            top.Checked = preferences.AlwaysOnTop;
            sound.Checked = preferences.Sound;
            try { startupWasEnabled = StartupRegistration.IsEnabled(); }
            catch (Exception error)
            {
                if (!(error is IOException) && !(error is UnauthorizedAccessException) &&
                    !(error is System.Security.SecurityException)) throw;
                startup.Enabled = false;
                startup.Text = "当前无法读取登录启动设置";
            }
            startup.Checked = startupWasEnabled;

            AddOption(layout, follow, 3, true);
            AddOption(layout, top, 4, true);
            AddOption(layout, sound, 5, false);
            AddOption(layout, startup, 6, true);

            Button sample = new Button { Text = "试听", AutoSize = true, Anchor = AnchorStyles.Right };
            sample.Click += delegate { sampleSound(); };
            layout.Controls.Add(sample, 1, 5);

            FlowLayoutPanel buttons = new FlowLayoutPanel {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
                Padding = new Padding(0, 6, 0, 0)
            };
            Button accept = new Button { Text = "保存", AutoSize = true };
            accept.Click += delegate { SaveAndClose(); };
            Button cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
            buttons.Controls.Add(accept);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons, 0, 7);
            layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);
            AcceptButton = accept;
            CancelButton = cancel;
        }

        private void SaveAndClose()
        {
            try
            {
                if (startup.Enabled && startup.Checked != startupWasEnabled)
                    StartupRegistration.Set(startup.Checked);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception error)
            {
                if (!(error is IOException) && !(error is UnauthorizedAccessException) &&
                    !(error is System.Security.SecurityException)) throw;
                MessageBox.Show(this, "Windows 未能保存登录启动设置。你可以取消勾选后保存其他设置。",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void AddField(TableLayoutPanel layout, string text, Control field, int row)
        {
            Label label = new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };
            field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(field, 1, row);
        }

        private static void AddOption(TableLayoutPanel layout, CheckBox option, int row, bool fullWidth)
        {
            option.AutoSize = true;
            option.Anchor = AnchorStyles.Left;
            layout.Controls.Add(option, 0, row);
            if (fullWidth) layout.SetColumnSpan(option, 2);
        }
    }
}
