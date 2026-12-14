using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using SitzSteh;

internal static class UiTests
{
    private static int count;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAILED: " + name);
        count++;
        Console.WriteLine("PASS " + name);
    }
    private static object Field(object target, string name)
    {
        return target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    }
    private static object Call(object target, string name, params object[] args)
    {
        return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    }
    private static double Now(object target)
    {
        return (double)target.GetType().GetProperty("Now", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target, null);
    }

    [STAThread]
    public static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        DataContractJsonSerializer serializer = new DataContractJsonSerializer(typeof(Preferences));
        using (MemoryStream legacy = new MemoryStream(Encoding.UTF8.GetBytes("{\"Sound\":true,\"Standing\":true}")))
        {
            Preferences loaded = (Preferences)serializer.ReadObject(legacy);
            Check(!loaded.WindowsNotifications && loaded.Sound && loaded.Standing, "Existing settings default to the app card");
        }
        using (EventWaitHandle signal = new EventWaitHandle(false, EventResetMode.AutoReset))
        using (MainForm form = new MainForm(false, true, signal))
        {
            form.Show();
            Application.DoEvents();
            Preferences preferences = (Preferences)Field(form, "preferences");
            preferences.Sound = false;
            NotifyIcon tray = (NotifyIcon)Field(form, "tray");
            CheckBox windowsNotifications = form.Controls.OfType<CheckBox>().Single(box => box.Text == "Windows-Benachrichtigungen verwenden");
            Check(!windowsNotifications.Checked, "Windows notifications start unchecked");
            // Simulate the session being available, independent of the test runner's desktop.
            Call(form, "OnSessionSwitch", null, new SessionSwitchEventArgs(SessionSwitchReason.SessionUnlock));
            Application.DoEvents();
            Rhythm rhythm = (Rhythm)Field(form, "rhythm");
            Call(form, "SetPosture", Posture.Standing);
            Check(rhythm.Current == Posture.Standing && rhythm.Remaining(Now(form)) > 3599,
                "UI standing button resets the hour");
            Call(form, "TogglePause");
            Check(rhythm.Paused, "UI pause freezes timer");
            Call(form, "OnSessionSwitch", null, new SessionSwitchEventArgs(SessionSwitchReason.SessionLock));
            Application.DoEvents();
            Call(form, "OnSessionSwitch", null, new SessionSwitchEventArgs(SessionSwitchReason.SessionUnlock));
            Application.DoEvents();
            Check(rhythm.Paused, "Unlock preserves a manual pause");
            Call(form, "SetPosture", Posture.Sitting);
            Check(!rhythm.Paused && rhythm.Current == Posture.Sitting, "Manual posture clears manual pause");
            Call(form, "OnSessionSwitch", null, new SessionSwitchEventArgs(SessionSwitchReason.SessionLock));
            Application.DoEvents();
            Check(rhythm.Paused, "Session lock pauses timer");
            Call(form, "SetPosture", Posture.Standing);
            Check(rhythm.Paused, "Manual posture preserves lock pause");
            Call(form, "OnSessionSwitch", null, new SessionSwitchEventArgs(SessionSwitchReason.SessionUnlock));
            Application.DoEvents();
            Check(!rhythm.Paused && rhythm.Remaining(Now(form)) > 3599, "Unlock resumes remaining hour");
            Call(form, "OnPowerModeChanged", null, new PowerModeChangedEventArgs(PowerModes.Suspend));
            Application.DoEvents();
            Check(rhythm.Paused, "Suspend event pauses timer");
            Call(form, "OnPowerModeChanged", null, new PowerModeChangedEventArgs(PowerModes.Resume));
            Application.DoEvents();
            Check(!rhythm.Paused, "Resume event resumes timer");

            rhythm.SetNow(Posture.Sitting, Now(form) - Rhythm.Hour);
            Call(form, "OnTick", null, EventArgs.Empty);
            Check(rhythm.Current == Posture.Standing, "Due UI timer changes posture");
            ReminderForm reminder = (ReminderForm)Field(form, "reminder");
            Check(reminder != null && !reminder.IsDisposed && String.IsNullOrEmpty(tray.BalloonTipTitle),
                "Due timer uses only the app card by default");
            if (args.Length > 0)
            {
                Directory.CreateDirectory(args[0]);
                using (Bitmap image = new Bitmap(reminder.Width, reminder.Height))
                {
                    reminder.DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                    image.Save(Path.Combine(args[0], "Erinnerung.png"));
                }
            }
            Button confirm = reminder.Controls.OfType<Button>().Single(b => b.Text == "Ich stehe jetzt");
            confirm.PerformClick();
            Check(reminder.IsDisposed && rhythm.Remaining(Now(form)) > 3599, "Reminder confirmation restarts hour and closes card");
            double before = rhythm.Remaining(Now(form));
            Call(form, "Notify", true);
            Check(rhythm.Current == Posture.Standing && Math.Abs(before - rhythm.Remaining(Now(form))) < 1,
                "Test reminder preserves running rhythm");
            Check(Field(form, "reminder") is ReminderForm && String.IsNullOrEmpty(tray.BalloonTipTitle),
                "Test reminder uses only the app card by default");
            windowsNotifications.Checked = true;
            using (MemoryStream saved = new MemoryStream())
            {
                serializer.WriteObject(saved, preferences);
                saved.Position = 0;
                Check(((Preferences)serializer.ReadObject(saved)).WindowsNotifications, "Windows notification choice is saved");
            }
            Call(form, "Notify", true);
            Check(Field(form, "reminder") == null && tray.BalloonTipTitle == "Test: Zeit zum Sitzen",
                "Test reminder uses only the Windows notification when selected");
            rhythm.SetNow(Posture.Standing, Now(form) - Rhythm.Hour);
            Call(form, "OnTick", null, EventArgs.Empty);
            Check(Field(form, "reminder") == null && tray.BalloonTipTitle == "Zeit zum Sitzen",
                "Due timer uses only the Windows notification when selected");
            windowsNotifications.Checked = false;
            Call(form, "Notify", true);
            Check(Field(form, "reminder") is ReminderForm && tray.BalloonTipTitle == "Zeit zum Sitzen",
                "Clearing the checkbox restores the app card");
            Call(form, "HideToTray");
            Check(!form.Visible && !form.ShowInTaskbar, "Close-to-tray hides main window");
            Call(form, "ShowMain");
            Check(form.Visible && form.ShowInTaskbar, "Tray action reopens main window");
            if (args.Length > 0)
            {
                using (Bitmap image = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(image, new Rectangle(0, 0, image.Width, image.Height));
                    image.Save(Path.Combine(args[0], "Hauptfenster.png"));
                }
            }
        }
        Console.WriteLine(count + " UI checks passed.");
    }
}
