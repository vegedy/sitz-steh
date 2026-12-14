using System;
using SitzSteh;

internal static class Tests
{
    private static int count;
    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAILED: " + name);
        count++;
        Console.WriteLine("PASS " + name);
    }
    private static void Near(double a, double b, string name) { Check(Math.Abs(a-b) < 0.00001, name); }

    public static void Main()
    {
        Rhythm r = new Rhythm(Posture.Sitting, 100, Rhythm.Hour);
        Near(r.Remaining(100), 3600, "Starts with one full hour");
        Check(!r.Tick(3699.999), "No early reminder");
        Check(r.Tick(3700) && r.Current == Posture.Standing, "Standing at exactly one hour");
        Check(!r.Tick(3700), "No duplicate reminder");
        Check(r.Tick(7300) && r.Current == Posture.Sitting, "Sitting after the second hour");
        r.SetNow(Posture.Standing, 7500);
        Near(r.Remaining(7500), 3600, "Manual standing replaces deadline");
        Check(!r.Tick(10999) && r.Tick(11100), "Manual override controls next change");
        r.SetNow(Posture.Sitting, 12000);
        r.SetNow(Posture.Sitting, 13000);
        Near(r.Remaining(13000), 3600, "Confirming same posture also resets hour");
        r.SetPaused(true, 13600);
        Near(r.Remaining(100000), 3000, "Paused clock preserves remaining time");
        Check(!r.Tick(100000), "No reminders during pause");
        r.SetPaused(true, 100000);
        Near(r.Remaining(100000), 3000, "Duplicate pause is harmless");
        r.SetPaused(false, 100000);
        Check(!r.Tick(102999) && r.Tick(103000), "Resume uses remaining time");
        r.SetPaused(true, 103500);
        r.SetNow(Posture.Standing, 104000);
        Check(r.Paused, "Override does not clear a system pause");
        Near(r.Remaining(105000), 3600, "Override during pause grants a full hour");
        r.SetPaused(false, 105000);
        Near(r.Remaining(105001), 3599, "Paused override resumes correctly");
        Check(r.Tick(200000), "Delayed timer emits a reminder");
        Check(!r.Tick(200000), "Delayed timer does not catch up repeatedly");
        Near(r.Remaining(200000), 3600, "Delayed callback starts a fresh hour");
        r.SetNow(Posture.Sitting, 200100);
        r.SetPaused(true, 203700);
        r.SetPaused(false, 204000);
        Check(r.Tick(204000), "A due reminder survives a pause at the boundary");
        bool rejected = false;
        try { new Rhythm(Posture.Sitting, 0, 0); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "Reject invalid interval");
        Console.WriteLine(count + " checks passed.");
    }
}
