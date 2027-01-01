using System;
using System.Diagnostics;
using MuseLaunchpad;

// Isolated fake-process harness. It never touches a real Muse process:
// the only PID it may terminate is the harmless fake Muse.Root.exe sleeper
// started by run-fake-process-test.ps1 inside an isolated directory.
internal static class FakeProcessHarness
{
    static int Main(string[] args)
    {
        if (args.Length >= 1 && args[0] == "decide-default")
        {
            var d = ClosePolicy.Decide(1, false, false);
            Console.WriteLine("DECISION=" + d);
            return d == CloseDecision.HideToTray ? 0 : 1;
        }
        if (args.Length >= 5 && (args[0] == "terminate-confirmed" || args[0] == "terminate-mismatch"))
        {
            int pid = int.Parse(args[1]);
            long recorded = long.Parse(args[2]);
            string runtimeDir = args[3];
            string image = args[4];
            long actual;
            using (var p = Process.GetProcessById(pid))
            {
                actual = p.StartTime.ToUniversalTime().Ticks;
                bool can = ProcessPolicy.CanTerminate(image, runtimeDir, recorded, actual, true);
                Console.WriteLine("CAN_TERMINATE=" + can);
                if (!can) return 2;
                p.Kill();
                p.WaitForExit(5000);
                Console.WriteLine("FAKE_TERMINATED=" + p.HasExited);
                return p.HasExited ? 0 : 1;
            }
        }
        Console.WriteLine("usage: decide-default | terminate-* <pid> <recordedTicks> <runtimeDir> <image>");
        return 64;
    }
}
