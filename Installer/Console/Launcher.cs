using System;

internal static partial class Setup
{
    private static bool SelectAction(ref bool remove) { return true; }

    private static int RunInstaller(string folder, bool remove)
    {
        return new ReadInstaller(folder, Console.WriteLine).Run(remove);
    }

    private static void ShowError(string message)
    {
        Console.Error.WriteLine(message);
    }
}
