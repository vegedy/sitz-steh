using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Sitz & Steh")]
[assembly: AssemblyDescription("Dein stündlicher Wechsel zwischen Sitzen und Stehen")]
[assembly: AssemblyProduct("Sitz & Steh")]
[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]

namespace SitzSteh
{
    internal static class Program
    {
        internal static readonly string DataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SitzSteh");
        internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        internal const string RunName = "SitzSteh";

        [STAThread]
        private static void Main(string[] args)
        {
            bool diagnostic = Array.IndexOf(args, "--diagnostic") >= 0;
            bool hidden = Array.IndexOf(args, "--background") >= 0;
            string identity = WindowsIdentity.GetCurrent().User.Value;
            string suffix = diagnostic ? "-diagnostic" : "";
            bool first;
            using (Mutex mutex = new Mutex(true, @"Local\SitzSteh-" + identity + suffix, out first))
            {
                if (!first)
                {
                    try
                    {
                        using (EventWaitHandle signal = EventWaitHandle.OpenExisting(@"Local\SitzSteh-Show-" + identity + suffix))
                            signal.Set();
                    }
                    catch (WaitHandleCannotBeOpenedException) { }
                    return;
                }
                using (EventWaitHandle signal = new EventWaitHandle(false, EventResetMode.AutoReset,
                    @"Local\SitzSteh-Show-" + identity + suffix))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                    {
                        Log(e.Exception);
                        MessageBox.Show("Die Aktion konnte nicht abgeschlossen werden. Bitte starte Sitz & Steh neu.\n\n" +
                            e.Exception.Message, "Sitz & Steh", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    };
                    try
                    {
                        using (MainForm form = new MainForm(hidden, diagnostic, signal)) Application.Run(form);
                    }
                    catch (Exception ex)
                    {
                        Log(ex);
                        MessageBox.Show("Sitz & Steh konnte nicht starten.\n\n" + ex.Message,
                            "Sitz & Steh", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                mutex.ReleaseMutex();
            }
        }

        internal static void Log(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(DataFolder);
                string path = Path.Combine(DataFolder, "Fehler.log");
                if (File.Exists(path) && new FileInfo(path).Length > 262144) File.Delete(path);
                File.AppendAllText(path, DateTime.Now.ToString("s") + " " + ex.ToString() + Environment.NewLine);
            }
            catch { }
        }

        internal static bool AutostartEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                string command = key == null ? null : key.GetValue(RunName) as string;
                return String.Equals(command, AutostartCommand, StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static string AutostartCommand
        {
            get { return "\"" + Application.ExecutablePath + "\" --background"; }
        }

        internal static void SetAutostart(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) key.SetValue(RunName, AutostartCommand, RegistryValueKind.String);
                else key.DeleteValue(RunName, false);
            }
        }
    }

    [DataContract]
    internal sealed class Preferences
    {
        [DataMember] public bool Sound = true;
        [DataMember] public bool Standing;
        [DataMember] public bool WindowsNotifications;
        internal static Preferences Load()
        {
            string path = Path.Combine(Program.DataFolder, "Einstellungen.json");
            try
            {
                if (File.Exists(path)) using (FileStream stream = File.OpenRead(path))
                    return (Preferences)new DataContractJsonSerializer(typeof(Preferences)).ReadObject(stream);
            }
            catch (Exception ex) { Program.Log(ex); }
            return new Preferences();
        }

        internal void Save()
        {
            Directory.CreateDirectory(Program.DataFolder);
            string path = Path.Combine(Program.DataFolder, "Einstellungen.json");
            string temporary = path + ".tmp";
            using (FileStream stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                new DataContractJsonSerializer(typeof(Preferences)).WriteObject(stream, this);
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
    }

    internal static class Theme
    {
        internal static readonly Color Ink = Color.FromArgb(27, 47, 45);
        internal static readonly Color Muted = Color.FromArgb(93, 110, 102);
        internal static readonly Color Paper = Color.FromArgb(246, 247, 241);
        internal static readonly Color Mint = Color.FromArgb(211, 241, 161);
        internal static readonly Color Line = Color.FromArgb(216, 223, 212);

        internal static GraphicsPath Round(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void DrawDesk(Graphics g, Rectangle rect, bool standing, Color color)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(rect.X, rect.Y);
            g.ScaleTransform(rect.Width / 64f, rect.Height / 64f);
            using (Pen pen = new Pen(color, 3.4f))
            using (Brush brush = new SolidBrush(color))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                float top = standing ? 29 : 38;
                g.DrawLine(pen, 31, top, 59, top);
                g.DrawLine(pen, 54, top, 54, 59);
                g.DrawLine(pen, 40, top, 40, 59);
                g.FillEllipse(brush, 12, standing ? 3 : 13, 10, 10);
                if (standing)
                {
                    g.DrawLines(pen, new PointF[] { new PointF(17, 18), new PointF(17, 37), new PointF(12, 59) });
                    g.DrawLine(pen, 17, 37, 24, 59);
                    g.DrawLines(pen, new PointF[] { new PointF(18, 22), new PointF(26, 29), new PointF(35, 29) });
                }
                else
                {
                    g.DrawLines(pen, new PointF[] { new PointF(17, 28), new PointF(17, 44), new PointF(29, 44), new PointF(29, 59) });
                    g.DrawLines(pen, new PointF[] { new PointF(18, 31), new PointF(25, 38), new PointF(35, 38) });
                    g.DrawLines(pen, new PointF[] { new PointF(8, 33), new PointF(8, 48), new PointF(22, 48) });
                    g.DrawLine(pen, 12, 49, 12, 59);
                }
            }
            g.Restore(state);
        }

        internal static Icon CreateIcon(bool standing)
        {
            using (Bitmap bitmap = new Bitmap(64, 64))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Round(new RectangleF(1, 1, 62, 62), 14))
                using (Brush brush = new SolidBrush(Ink)) g.FillPath(brush, path);
                DrawDesk(g, new Rectangle(8, 7, 48, 48), standing, Mint);
                IntPtr handle = bitmap.GetHicon();
                try { using (Icon icon = Icon.FromHandle(handle)) return (Icon)icon.Clone(); }
                finally { DestroyIcon(handle); }
            }
        }

        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);
    }

    internal sealed class SoftButton : Button
    {
        internal bool Primary;
        private bool hover;
        internal SoftButton(string text, bool primary)
        {
            Text = text;
            Primary = primary;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Segoe UI", 10, FontStyle.Bold);
            ForeColor = Theme.Ink;
            BackColor = Theme.Paper;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            UseVisualStyleBackColor = false;
            AccessibleRole = AccessibleRole.PushButton;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(BackColor);
            Color fill = Primary ? Theme.Mint : Color.White;
            if (hover) fill = Primary ? Color.FromArgb(197, 230, 143) : Color.FromArgb(235, 240, 230);
            using (GraphicsPath path = Theme.Round(new RectangleF(1, 1, Width - 3, Height - 3), 10))
            using (Brush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(Primary ? fill : Theme.Line))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (Focused) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -5, -5), ForeColor, fill);
        }
    }

    internal sealed class RhythmCard : Control
    {
        internal Posture Posture;
        internal double Remaining = Rhythm.Hour;
        internal bool Paused;
        internal string PauseText = "PAUSIERT";
        internal RhythmCard()
        {
            DoubleBuffered = true;
            BackColor = Theme.Paper;
            AccessibleRole = AccessibleRole.StaticText;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = Width / 456f;
            g.ScaleTransform(scale, scale);
            using (GraphicsPath path = Theme.Round(new RectangleF(0, 0, 455, 233), 18))
            using (Brush brush = new SolidBrush(Theme.Ink)) g.FillPath(brush, path);
            string mode = Posture == Posture.Sitting ? "SITZEN" : "STEHEN";
            using (Font small = new Font("Segoe UI", 9, FontStyle.Bold))
            using (Font body = new Font("Segoe UI", 11))
            using (Font big = new Font("Segoe UI", 41, FontStyle.Bold))
            using (Brush mint = new SolidBrush(Theme.Mint))
            using (Brush light = new SolidBrush(Color.FromArgb(207, 220, 210)))
            using (Brush white = new SolidBrush(Color.White))
            {
                g.DrawString(Paused ? PauseText : "AKTUELLER TAKT  /  " + mode, small, mint, 23, 21);
                Theme.DrawDesk(g, new Rectangle(365, 40, 62, 62), Posture == Posture.Standing, Theme.Mint);
                g.DrawString(Paused ? "Deine Pause. Dein Tempo." : "Zeit zum " + (Posture == Posture.Sitting ? "Stehen" : "Sitzen") + " in", body, light, 23, 56);
                int seconds = Math.Max(0, (int)Math.Ceiling(Remaining));
                string countdown = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
                g.DrawString(countdown, big, white, 17, 78);
                g.DrawString(Paused ? "Die verbleibende Zeit bleibt erhalten." : "Nächster Wechsel um " + DateTime.Now.AddSeconds(Remaining).ToString("HH:mm"),
                    body, light, 23, 155);
                using (GraphicsPath track = Theme.Round(new RectangleF(24, 202, 407, 5), 2))
                using (Brush trackBrush = new SolidBrush(Color.FromArgb(64, 83, 73))) g.FillPath(trackBrush, track);
                float progress = (float)Math.Max(0.01, Math.Min(1, (Rhythm.Hour - Remaining) / Rhythm.Hour));
                using (GraphicsPath bar = Theme.Round(new RectangleF(24, 202, Math.Max(5, 407 * progress), 5), 2))
                    g.FillPath(mint, bar);
                AccessibleName = mode + ", " + countdown + " bis zum Wechsel" + (Paused ? ", pausiert" : "");
            }
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly bool startHidden;
        private readonly bool diagnostic;
        private readonly EventWaitHandle showSignal;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Rhythm rhythm;
        private readonly Preferences preferences;
        private readonly NotifyIcon tray;
        private readonly System.Windows.Forms.Timer timer;
        private readonly RhythmCard card;
        private readonly SoftButton pause;
        private readonly CheckBox sound;
        private readonly CheckBox autostart;
        private readonly Label feedback;
        private readonly ToolStripMenuItem trayPause;
        private Icon sittingIcon;
        private Icon standingIcon;
        private bool manualPause;
        private bool locked;
        private bool suspended;
        private bool exiting;
        private bool updating;
        private DateTime feedbackUntil = DateTime.MinValue;
        private SoundPlayer player;
        private Stream soundStream;
        private ReminderForm reminder;
        private double previousTick;
        private int diagnosticTicks;

        internal MainForm(bool hidden, bool diagnostics, EventWaitHandle signal)
        {
            startHidden = hidden;
            diagnostic = diagnostics;
            showSignal = signal;
            preferences = diagnostic ? new Preferences() : Preferences.Load();
            rhythm = new Rhythm(preferences.Standing ? Posture.Standing : Posture.Sitting, Now, Rhythm.Hour);
            sittingIcon = Theme.CreateIcon(false);
            standingIcon = Theme.CreateIcon(true);
            Icon = sittingIcon;
            Text = "Sitz & Steh" + (diagnostic ? " · Funktionstest" : "");
            Font = new Font("Segoe UI", 10);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(520, 666);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Paper;
            DoubleBuffered = true;

            Label title = LabelAt("Sitz & Steh", 28, 22, 390, 43, 25, true, Theme.Ink);
            LabelAt("Ein kleiner Wechsel. Ein guter Rhythmus.", 31, 72, 460, 28, 11, false, Theme.Muted);
            card = new RhythmCard { Bounds = new Rectangle(32, 117, 456, 234) };
            Controls.Add(card);
            LabelAt("Schon gewechselt?", 32, 372, 450, 25, 12, true, Theme.Ink);
            LabelAt("Deine Auswahl startet eine neue volle Stunde.", 32, 403, 456, 23, 10, false, Theme.Muted);
            SoftButton sit = new SoftButton("Ich sitze jetzt", true) { Bounds = new Rectangle(32, 440, 220, 48) };
            SoftButton stand = new SoftButton("Ich stehe jetzt", true) { Bounds = new Rectangle(268, 440, 220, 48) };
            sit.Click += delegate { SetPosture(Posture.Sitting); };
            stand.Click += delegate { SetPosture(Posture.Standing); };
            Controls.Add(sit);
            Controls.Add(stand);
            pause = new SoftButton("Pause", false) { Bounds = new Rectangle(32, 500, 140, 38) };
            pause.Click += delegate { TogglePause(); };
            Controls.Add(pause);
            SoftButton test = new SoftButton("Erinnerung testen", false) { Bounds = new Rectangle(186, 500, 190, 38) };
            test.Click += delegate { Notify(true); };
            Controls.Add(test);
            sound = new CheckBox { Text = "Ton", Checked = preferences.Sound, Bounds = new Rectangle(395, 507, 100, 25),
                ForeColor = Theme.Ink, AutoSize = false, AccessibleName = "Ton bei Erinnerungen" };
            sound.CheckedChanged += delegate { preferences.Sound = sound.Checked; Save(); };
            Controls.Add(sound);
            autostart = new CheckBox { Text = "Bei Windows-Anmeldung starten", Bounds = new Rectangle(34, 557, 452, 27),
                ForeColor = Theme.Ink, Enabled = !diagnostic };
            updating = true;
            try { autostart.Checked = Program.AutostartEnabled(); }
            catch (Exception ex) { Program.Log(ex); }
            updating = false;
            autostart.CheckedChanged += delegate
            {
                if (updating || diagnostic) return;
                try { Program.SetAutostart(autostart.Checked); SetFeedback(autostart.Checked ? "Autostart ist eingeschaltet." : "Autostart ist ausgeschaltet."); }
                catch (Exception ex)
                {
                    Program.Log(ex);
                    updating = true;
                    autostart.Checked = !autostart.Checked;
                    updating = false;
                    MessageBox.Show(this, "Autostart konnte nicht geändert werden.\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            Controls.Add(autostart);
            CheckBox windowsNotifications = new CheckBox { Text = "Windows-Benachrichtigungen verwenden",
                Checked = preferences.WindowsNotifications, Bounds = new Rectangle(34, 587, 452, 27), ForeColor = Theme.Ink };
            windowsNotifications.CheckedChanged += delegate
            {
                preferences.WindowsNotifications = windowsNotifications.Checked;
                if (reminder != null) reminder.Close();
                SetFeedback(windowsNotifications.Checked ? "Erinnerungen erscheinen als Windows-Meldung." : "Erinnerungen erscheinen als App-Karte.");
                Save();
            };
            Controls.Add(windowsNotifications);
            feedback = LabelAt("Schließen blendet die App neben der Uhr aus.", 32, 627, 456, 33, 9, false, Theme.Muted);

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Sitz && Steh öffnen", null, delegate { ShowMain(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Ich sitze jetzt – neue Stunde", null, delegate { SetPosture(Posture.Sitting); });
            menu.Items.Add("Ich stehe jetzt – neue Stunde", null, delegate { SetPosture(Posture.Standing); });
            trayPause = new ToolStripMenuItem("Pause", null, delegate { TogglePause(); });
            menu.Items.Add(trayPause);
            menu.Items.Add("Erinnerung testen", null, delegate { Notify(true); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Beenden", null, delegate { ExitApp(); });
            tray = new NotifyIcon { Icon = sittingIcon, Text = "Sitz & Steh", ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowMain(); };
            tray.BalloonTipClicked += delegate { ShowMain(); };

            try
            {
                soundStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SitzSteh.Chime.wav");
                player = new SoundPlayer(soundStream);
                player.Load();
            }
            catch (Exception ex) { Program.Log(ex); }

            SystemEvents.SessionSwitch += OnSessionSwitch;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            // A manually restarted process can already be in a locked session.
            locked = !IsInputDesktopAvailable();
            ApplyPause();
            timer = new System.Windows.Forms.Timer { Interval = 500 };
            timer.Tick += OnTick;
            timer.Start();
            UpdateDisplay();
            Shown += delegate
            {
                if (diagnostic) SetFeedback("Funktionstest: keine Einstellungen werden gespeichert.");
            };
        }

        private double Now { get { return clock.Elapsed.TotalSeconds; } }

        private Label LabelAt(string text, int x, int y, int w, int h, float size, bool bold, Color color)
        {
            Label label = new Label { Text = text, Bounds = new Rectangle(x, y, w, h),
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = color, UseMnemonic = false };
            Controls.Add(label);
            return label;
        }

        private void SetPosture(Posture posture)
        {
            if (reminder != null) reminder.Close();
            rhythm.SetNow(posture, Now);
            manualPause = false;
            ApplyPause();
            preferences.Standing = posture == Posture.Standing;
            Save();
            SetFeedback(posture == Posture.Sitting ? "Sitzen bestätigt. Neue Stunde gestartet." : "Stehen bestätigt. Neue Stunde gestartet.");
            UpdateDisplay();
        }

        private void Save()
        {
            if (diagnostic) return;
            try { preferences.Save(); }
            catch (Exception ex) { Program.Log(ex); SetFeedback("Einstellung gilt jetzt, konnte aber nicht gespeichert werden."); }
        }

        private void TogglePause()
        {
            manualPause = !manualPause;
            ApplyPause();
            SetFeedback(manualPause ? "Pause. Die Restzeit bleibt für später erhalten." : "Weiter geht’s mit deiner verbleibenden Zeit.");
            UpdateDisplay();
        }

        private void ApplyPause() { rhythm.SetPaused(manualPause || locked || suspended, Now); }

        private void OnTick(object sender, EventArgs e)
        {
            double now = Now;
            // Fallback when Windows did not deliver a power/session event in time.
            // A long gap starts a fresh hour, so a returning user gets no stale reminder.
            if (previousTick > 0 && now - previousTick > 30 && !rhythm.Paused)
                rhythm.SetNow(rhythm.Current, now);
            previousTick = now;
            if (showSignal.WaitOne(0)) ShowMain();
            if (rhythm.Tick(now))
            {
                preferences.Standing = rhythm.Current == Posture.Standing;
                Save();
                Notify(false);
            }
            UpdateDisplay();
            if (diagnostic)
            {
                diagnosticTicks++;
                if (diagnosticTicks == 4) WriteDiagnostic("ready");
            }
        }

        private void UpdateDisplay()
        {
            card.Posture = rhythm.Current;
            card.Remaining = rhythm.Remaining(Now);
            card.Paused = rhythm.Paused;
            card.PauseText = locked ? "PAUSE · BILDSCHIRM GESPERRT" : suspended ? "PAUSE · STANDBY" : "PAUSIERT";
            card.Invalidate();
            pause.Text = manualPause ? "Fortsetzen" : "Pause";
            trayPause.Text = manualPause ? "Fortsetzen" : "Pause";
            Icon currentIcon = rhythm.Current == Posture.Standing ? standingIcon : sittingIcon;
            if (tray.Icon != currentIcon) { tray.Icon = currentIcon; Icon = currentIcon; }
            int minutes = (int)Math.Ceiling(card.Remaining / 60);
            tray.Text = "Sitz & Steh · " + (rhythm.Paused ? "Pausiert" : (rhythm.Current == Posture.Sitting ? "Stehen" : "Sitzen") + " in " + minutes + " Min.");
            if (feedbackUntil != DateTime.MinValue && DateTime.UtcNow > feedbackUntil)
            {
                feedback.Text = "Schließen blendet die App neben der Uhr aus.";
                feedbackUntil = DateTime.MinValue;
            }
        }

        private void Notify(bool test)
        {
            Posture target = test ? (rhythm.Current == Posture.Sitting ? Posture.Standing : Posture.Sitting) : rhythm.Current;
            if (reminder != null) reminder.Close();
            if (preferences.WindowsNotifications)
            {
                tray.BalloonTipTitle = (test ? "Test: " : "") + "Zeit zum " + (target == Posture.Standing ? "Stehen" : "Sitzen");
                tray.BalloonTipText = test ? "Das ist eine Test-Erinnerung. Dein Takt läuft unverändert weiter."
                    : "Eine Stunde ist um. Dein nächster Wechsel ist in einer Stunde.";
                tray.BalloonTipIcon = ToolTipIcon.Info;
                tray.ShowBalloonTip(10000);
            }
            else
            {
                reminder = new ReminderForm(target, test, SetPosture);
                reminder.FormClosed += delegate { reminder = null; };
                reminder.Show();
            }
            if (preferences.Sound)
            {
                try { if (player != null) player.Play(); else SystemSounds.Asterisk.Play(); }
                catch (Exception ex) { Program.Log(ex); }
            }
            if (test) SetFeedback("Test gesendet. Der aktuelle Takt bleibt erhalten.");
        }

        private void SetFeedback(string text)
        {
            if (feedback == null) return;
            feedback.Text = text;
            feedbackUntil = DateTime.UtcNow.AddSeconds(12);
        }

        private void ShowMain()
        {
            ShowInTaskbar = true;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void HideToTray() { Hide(); ShowInTaskbar = false; }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !IsHandleCreated)
            {
                value = false;
                CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        private void ExitApp() { exiting = true; Close(); }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason != SessionSwitchReason.SessionLock && e.Reason != SessionSwitchReason.SessionUnlock &&
                e.Reason != SessionSwitchReason.RemoteDisconnect && e.Reason != SessionSwitchReason.RemoteConnect &&
                e.Reason != SessionSwitchReason.ConsoleDisconnect && e.Reason != SessionSwitchReason.ConsoleConnect) return;
            bool isLocked = e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.RemoteDisconnect ||
                e.Reason == SessionSwitchReason.ConsoleDisconnect;
            double eventTime = Now;
            Queue(delegate { locked = isLocked; rhythm.SetPaused(manualPause || locked || suspended, eventTime); UpdateDisplay(); });
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Suspend && e.Mode != PowerModes.Resume) return;
            bool isSuspended = e.Mode == PowerModes.Suspend;
            double eventTime = Now;
            Queue(delegate { suspended = isSuspended; rhythm.SetPaused(manualPause || locked || suspended, eventTime); previousTick = Now; UpdateDisplay(); });
        }

        private void Queue(Action action)
        {
            if (IsDisposed || Disposing) return;
            try { BeginInvoke(action); }
            catch (InvalidOperationException) { }
        }

        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
        private static bool IsInputDesktopAvailable()
        {
            IntPtr desktop = OpenInputDesktop(0, false, 0x0100);
            if (desktop == IntPtr.Zero) return false;
            CloseDesktop(desktop);
            return true;
        }

        private void WriteDiagnostic(string status)
        {
            string path = Path.Combine(Path.GetTempPath(), "SitzSteh-Diagnose.txt");
            File.WriteAllText(path, status + Environment.NewLine + "UI timer ticks: " + diagnosticTicks + Environment.NewLine +
                "Sound loaded: " + (player != null) + Environment.NewLine + "Countdown: " + rhythm.Remaining(Now).ToString("F1", CultureInfo.InvariantCulture));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SystemEvents.SessionSwitch -= OnSessionSwitch;
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
                if (timer != null) { timer.Stop(); timer.Dispose(); }
                if (reminder != null) reminder.Close();
                if (tray != null) { tray.Visible = false; if (tray.ContextMenuStrip != null) tray.ContextMenuStrip.Dispose(); tray.Dispose(); }
                if (player != null) player.Dispose();
                if (soundStream != null) soundStream.Dispose();
                if (sittingIcon != null) sittingIcon.Dispose();
                if (standingIcon != null) standingIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class ReminderForm : Form
    {
        private readonly System.Windows.Forms.Timer dismiss;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x00000080; return cp; }
        }

        internal ReminderForm(Posture target, bool test, Action<Posture> confirm)
        {
            Text = "Sitz & Steh · Erinnerung";
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            ClientSize = new Size(374, test ? 170 : 202);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            ControlBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Theme.Paper;
            StartPosition = FormStartPosition.Manual;
            Controls.Add(new Label { Text = test ? "SITZ & STEH · TEST" : "SITZ & STEH · DEIN WECHSEL", Bounds = new Rectangle(18, 14, 310, 22),
                ForeColor = Theme.Muted, Font = new Font("Segoe UI", 9, FontStyle.Bold), UseMnemonic = false });
            Controls.Add(new Label { Text = "Zeit zum " + (target == Posture.Standing ? "Stehen" : "Sitzen"),
                Bounds = new Rectangle(16, 44, 335, 34), ForeColor = Theme.Ink, Font = new Font("Segoe UI", 19, FontStyle.Bold) });
            Controls.Add(new Label { Text = test ? "So sieht deine stündliche Erinnerung aus.\nDein Takt bleibt unverändert." : "Eine Stunde ist um. Bereit für den Wechsel?\nDer Rhythmus läuft stündlich weiter.",
                Bounds = new Rectangle(18, 87, 338, 42), ForeColor = Theme.Muted, Font = new Font("Segoe UI", 10) });
            SoftButton close = new SoftButton("×", false) { Bounds = new Rectangle(331, 7, 34, 30) };
            close.AccessibleName = "Erinnerung schließen";
            close.Click += delegate { Close(); };
            Controls.Add(close);
            if (!test)
            {
                SoftButton yes = new SoftButton(target == Posture.Standing ? "Ich stehe jetzt" : "Ich sitze jetzt", true)
                    { Bounds = new Rectangle(18, 146, 205, 40) };
                yes.Click += delegate { confirm(target); if (!IsDisposed) Close(); };
                Controls.Add(yes);
                SoftButton later = new SoftButton("Schließen", false) { Bounds = new Rectangle(235, 146, 120, 40) };
                later.Click += delegate { Close(); };
                Controls.Add(later);
            }
            dismiss = new System.Windows.Forms.Timer { Interval = test ? 12000 : 45000 };
            dismiss.Tick += delegate { Close(); };
            dismiss.Start();
            Load += delegate
            {
                Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
                Location = new Point(area.Right - Width - 18, area.Bottom - Height - 18);
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && dismiss != null) dismiss.Dispose();
            base.Dispose(disposing);
        }
    }
}
