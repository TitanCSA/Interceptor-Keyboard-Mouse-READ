using System;
using System.Diagnostics;

internal static partial class Setup
{
    private static bool SelectAction(ref bool remove) { return true; }

    private static int RunInstaller(ProcessStartInfo info, bool remove)
    {
        using (var process = Process.Start(info))
        {
            process.WaitForExit();
            return process.ExitCode;
        }
    }

    private static void ShowError(string message)
    {
        Console.Error.WriteLine(message);
    }
}
