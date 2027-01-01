using System;

namespace MuseLaunchpad
{
    internal static class ProcessPolicy
    {
        // Process.StartTime is stable for a live process. Allow a small rounding
        // window for records serialized through different Windows API paths.
        // A missing/legacy start time (<= 0) NEVER authorizes adoption or
        // termination: without it we cannot rule out PID reuse, so the safe
        // answer is to leave the process alone.
        public static bool StartTimeMatches(long recordedUtcTicks, long actualUtcTicks)
        {
            if (recordedUtcTicks <= 0) return false;
            if (actualUtcTicks <= 0) return false;
            return Math.Abs(recordedUtcTicks - actualUtcTicks) <= TimeSpan.TicksPerSecond * 2;
        }

        public static bool IsOwnedRuntimeImage(string imagePath, string runtimeDirectory)
        {
            if (string.IsNullOrWhiteSpace(imagePath) || string.IsNullOrWhiteSpace(runtimeDirectory)) return false;
            try
            {
                string marker = System.IO.Path.GetFullPath(runtimeDirectory).TrimEnd('\\') + "\\";
                string image = System.IO.Path.GetFullPath(imagePath);
                return image.StartsWith(marker, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(System.IO.Path.GetFileName(image), "Muse.Root.exe", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        // Single decision point for any forced termination. All three identity
        // checks (owned runtime image, recorded start time, explicit caller
        // intent) must pass; legacy records without a start time fail closed.
        public static bool CanTerminate(string imagePath, string runtimeDirectory,
            long recordedUtcTicks, long actualUtcTicks, bool explicitStopRequested)
        {
            if (!explicitStopRequested) return false;
            if (!IsOwnedRuntimeImage(imagePath, runtimeDirectory)) return false;
            return StartTimeMatches(recordedUtcTicks, actualUtcTicks);
        }
    }

    internal enum CloseDecision { HideToTray, ExitLauncherOnly, StopAllAndExit }

    // Closing MuseDeck must never kill the Muse instances it manages by
    // default. The default close action only hides the launcher to the tray
    // (instances keep running); stopping every instance requires an explicit
    // choice AND a separate confirmation, and is never the default.
    internal static class ClosePolicy
    {
        public static CloseDecision Decide(int warmCount, bool explicitStopAll, bool stopAllConfirmed)
        {
            if (warmCount > 0 && explicitStopAll && stopAllConfirmed) return CloseDecision.StopAllAndExit;
            if (warmCount > 0) return CloseDecision.HideToTray;
            return CloseDecision.ExitLauncherOnly;
        }

        public static bool RequiresStopAllConfirmation(int warmCount, bool explicitStopAll)
        {
            return warmCount > 0 && explicitStopAll;
        }
    }
}
