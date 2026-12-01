using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;

internal static partial class Setup
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool remove = args.Length == 1 && (args[0] == "/uninstall" || args[0] == "--uninstall");
        if (args.Length == 0 && !SelectAction(ref remove)) return 0;
        if (args.Length != 0 && !remove && !(args.Length == 1 && (args[0] == "/install" || args[0] == "--install"))) return 87;

        string folder = Path.Combine(Path.GetTempPath(), "InterceptorRead-" + Guid.NewGuid().ToString("N"));
        try
        {
            var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var access = new DirectorySecurity();
            access.SetOwner(administrators);
            access.SetAccessRuleProtection(true, false);
            var inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            access.AddAccessRule(new FileSystemAccessRule(administrators, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            access.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, inherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.CreateDirectory(folder, access);
            Extract(folder);
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var powershell = Path.Combine(windows, "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
            var arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" +
                Path.Combine(folder, "Install.ps1") + "\"" + (remove ? " -Uninstall" : "");
            var info = new ProcessStartInfo(powershell, arguments);
            info.UseShellExecute = false;
            return RunInstaller(info, remove);
        }
        catch (Exception error)
        {
            ShowError(error.Message);
            return 1;
        }
        finally
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Extract(string folder)
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.zip"))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            foreach (var entry in archive.Entries)
            {
                string target = Path.GetFullPath(Path.Combine(folder, entry.FullName));
                if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase) || entry.Name.Length == 0)
                    throw new InvalidDataException("Unexpected installer payload path.");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var input = entry.Open())
                using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
                    input.CopyTo(output);
            }
        }
    }
}
