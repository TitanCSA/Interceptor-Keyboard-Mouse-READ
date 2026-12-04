using System;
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
        bool verify = args.Length == 1 && args[0] == "--verify-package";
        bool remove = args.Length == 1 && (args[0] == "/uninstall" || args[0] == "--uninstall");
        if (args.Length == 0 && !SelectAction(ref remove)) return 0;
        if (args.Length != 0 && !verify && !remove && !(args.Length == 1 && (args[0] == "/install" || args[0] == "--install"))) return 87;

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
            if (verify)
            {
                new ReadInstaller(folder, Console.WriteLine).VerifyPackage();
                Console.WriteLine("Signed READ installer payload verified. No system changes made.");
                return 0;
            }
            return RunInstaller(folder, remove);
        }
        catch (Exception error)
        {
            var failure = error as InstallerFailure;
            ShowError(error.Message);
            return failure == null ? 1 : failure.ExitCode;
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
