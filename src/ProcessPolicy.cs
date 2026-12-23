using System;

namespace MuseLaunchpad
{
    internal static class ProcessPolicy
    {
        // Process.StartTime is stable for a live process. Allow a small rounding
        // window for records serialized through different Windows API paths.
        public static bool StartTimeMatches(long recordedUtcTicks, long actualUtcTicks)
        {
            if (recordedUtcTicks <= 0) return true; // legacy record created before v2.4.1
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
    }
}
