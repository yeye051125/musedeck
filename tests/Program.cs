using System;
using MuseLaunchpad;

internal static class TestProgram
{
    static int passed, failed;
    static void Check(string name, bool ok)
    {
        if (ok) { passed++; Console.WriteLine("PASS " + name); }
        else { failed++; Console.WriteLine("FAIL " + name); }
    }
    static void Throws<T>(string name, Action action) where T : Exception
    {
        try { action(); Check(name, false); }
        catch (T) { Check(name, true); }
        catch { Check(name, false); }
    }

    static int Main()
    {
        Version v;
        Check("parse v2.4.2", UpdatePolicy.TryParseTag("v2.4.2", out v) && v == new Version(2, 4, 2));
        Check("parse V1.2", UpdatePolicy.TryParseTag(" V1.2 ", out v) && v == new Version(1, 2));
        Check("reject prerelease suffix", !UpdatePolicy.TryParseTag("v2.4.1-beta", out v));
        Check("reject one-part tag", !UpdatePolicy.TryParseTag("v2", out v));
        Check("reject text tag", !UpdatePolicy.TryParseTag("latest", out v));
        string normalized;
        Check("newer patch", UpdatePolicy.IsNewer("2.4.1", "v2.4.2", out normalized) && normalized == "2.4.2");
        Check("newer minor numerically", UpdatePolicy.IsNewer("2.4.1", "v2.10.0", out normalized));
        Check("same version not newer", !UpdatePolicy.IsNewer("2.4.1", "v2.4.1", out normalized));
        Check("older remote not newer", !UpdatePolicy.IsNewer("2.4.1", "v2.4.0", out normalized));
        Check("invalid remote not newer", !UpdatePolicy.IsNewer("2.4.1", "latest", out normalized) && normalized == null);
        Check("invalid local not newer", !UpdatePolicy.IsNewer("bad", "v2.4.2", out normalized));

        var now = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);
        Check("skipped exact version suppressed", UpdatePolicy.IsSuppressed("2.4.2", "2.4.2", "", null, now));
        Check("skipped only that version", !UpdatePolicy.IsSuppressed("2.4.3", "2.4.2", "", null, now));
        Check("snooze active", UpdatePolicy.IsSuppressed("2.4.2", "", "2.4.2", now.AddHours(1), now));
        Check("snooze boundary expired", !UpdatePolicy.IsSuppressed("2.4.2", "", "2.4.2", now, now));
        Check("snooze expired", !UpdatePolicy.IsSuppressed("2.4.2", "", "2.4.2", now.AddMinutes(-1), now));
        Check("snooze only that version", !UpdatePolicy.IsSuppressed("2.4.3", "", "2.4.2", now.AddHours(1), now));
        Check("empty version not suppressed", !UpdatePolicy.IsSuppressed("", "2.4.2", "2.4.2", now.AddHours(1), now));
        Check("snooze is 24 hours", UpdatePolicy.SnoozeUntil(now) == now.AddHours(24));

        long t = now.Ticks;
        Check("legacy record without start time rejected", !ProcessPolicy.StartTimeMatches(0, t));
        Check("missing actual start rejected", !ProcessPolicy.StartTimeMatches(t, 0));
        Check("same start accepted", ProcessPolicy.StartTimeMatches(t, t));
        Check("start rounding within 2s accepted", ProcessPolicy.StartTimeMatches(t, t + TimeSpan.TicksPerSecond));
        Check("different start rejected", !ProcessPolicy.StartTimeMatches(t, t + TimeSpan.TicksPerSecond * 3));
        Check("earlier different start rejected", !ProcessPolicy.StartTimeMatches(t, t - TimeSpan.TicksPerSecond * 3));

        string rt = @"C:\Temp\MuseDeck\runtime";
        Check("owned runtime image accepted", ProcessPolicy.IsOwnedRuntimeImage(@"C:\Temp\MuseDeck\runtime\Muse.Root.exe", rt));
        Check("owned runtime path case-insensitive", ProcessPolicy.IsOwnedRuntimeImage(@"c:\temp\musedeck\RUNTIME\muse.root.exe", rt));
        Check("other executable in runtime rejected", !ProcessPolicy.IsOwnedRuntimeImage(@"C:\Temp\MuseDeck\runtime\other.exe", rt));
        Check("parent directory executable rejected", !ProcessPolicy.IsOwnedRuntimeImage(@"C:\Temp\MuseDeck\Muse.Root.exe", rt));
        Check("sibling prefix collision rejected", !ProcessPolicy.IsOwnedRuntimeImage(@"C:\Temp\MuseDeck\runtime2\Muse.Root.exe", rt));
        Check("path traversal rejected", !ProcessPolicy.IsOwnedRuntimeImage(@"C:\Temp\MuseDeck\runtime\..\evil\Muse.Root.exe", rt));
        Check("empty image rejected", !ProcessPolicy.IsOwnedRuntimeImage("", rt));

        // Close behavior: default never stops managed instances.
        Check("close default hides to tray", ClosePolicy.Decide(2, false, false) == CloseDecision.HideToTray);
        Check("close explicit but unconfirmed hides to tray", ClosePolicy.Decide(2, true, false) == CloseDecision.HideToTray);
        Check("close explicit and confirmed stops all", ClosePolicy.Decide(2, true, true) == CloseDecision.StopAllAndExit);
        Check("close with none warm exits launcher only", ClosePolicy.Decide(0, false, false) == CloseDecision.ExitLauncherOnly);
        Check("close with none warm never stops all", ClosePolicy.Decide(0, true, true) == CloseDecision.ExitLauncherOnly);
        Check("stop-all needs confirmation when warm", ClosePolicy.RequiresStopAllConfirmation(1, true));
        Check("plain close needs no confirmation", !ClosePolicy.RequiresStopAllConfirmation(1, false));

        // Termination gate: identity + explicit intent, fail closed on legacy.
        Check("can terminate owned matching explicit", ProcessPolicy.CanTerminate(@"C:\Temp\MuseDeck\runtime\Muse.Root.exe", rt, t, t, true));
        Check("cannot terminate without explicit intent", !ProcessPolicy.CanTerminate(@"C:\Temp\MuseDeck\runtime\Muse.Root.exe", rt, t, t, false));
        Check("cannot terminate legacy record", !ProcessPolicy.CanTerminate(@"C:\Temp\MuseDeck\runtime\Muse.Root.exe", rt, 0, t, true));
        Check("cannot terminate PID-reuse mismatch", !ProcessPolicy.CanTerminate(@"C:\Temp\MuseDeck\runtime\Muse.Root.exe", rt, t, t + TimeSpan.TicksPerSecond * 30, true));
        Check("cannot terminate foreign image", !ProcessPolicy.CanTerminate(@"C:\Elsewhere\Muse.Root.exe", rt, t, t, true));

        Console.WriteLine("Result: " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
