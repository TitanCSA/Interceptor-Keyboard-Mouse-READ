using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Security.Cryptography;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

internal sealed class InstallerFailure : Exception
{
    internal readonly int ExitCode;

    internal InstallerFailure(string message, int exitCode) : base(message) { ExitCode = exitCode; }
}

internal sealed class ReadInstaller
{
    private const int Restart = 3010;
    private const int RestartBeforeRetry = 3017;
    internal const string Services = @"SYSTEM\CurrentControlSet\Services\";
    private const string State = @"SOFTWARE\TitanCSA\NativeRead\";
    private static readonly string[] MapperServices = { "Interceptor", "InterceptorKeyboardMouse", "InterceptorKeyboardMouseRelease" };
    private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    private readonly string folder;
    private readonly Action<string> log;
    private readonly Payload package;
    private readonly string inf;
    private readonly string driver;
    private readonly string statePath;

    public sealed class Payload
    {
        public int Schema { get; set; }
        public string Version { get; set; }
        public string ReadService { get; set; }
        public string LegacyService { get; set; }
        public string Driver { get; set; }
        public string Inf { get; set; }
        public string Catalog { get; set; }
        public bool Laboratory { get; set; }
    }

    internal ReadInstaller(string folder, Action<string> log)
    {
        this.folder = folder;
        this.log = log;
        package = new JavaScriptSerializer().Deserialize<Payload>(File.ReadAllText(Path.Combine(folder, "NativeRead.json")));
        if (package == null || package.Schema != 1 || package.Laboratory ||
            !Regex.IsMatch(package.Version ?? "", @"\A[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+\z") ||
            (package.LegacyService != "Interceptor" && package.LegacyService != "InterceptorKeyboardMouse" &&
             package.LegacyService != "InterceptorKeyboardMouseRelease") ||
            (package.ReadService != "InterceptorReadClass" && package.ReadService != "InterceptorKeyboardMouseReadClass") ||
            package.Driver != package.ReadService + ".sys" || package.Inf != package.LegacyService + "Control.inf" ||
            !String.Equals(package.Catalog, package.LegacyService + "Control.cat", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unexpected READ package identity.");
        inf = Path.Combine(folder, "Driver", package.Inf);
        driver = Path.Combine(folder, "Driver", package.Driver);
        statePath = State + package.LegacyService;
    }

    internal int Run(bool remove)
    {
        using (var mutex = new Mutex(false, @"Global\InterceptorSetup-Maintenance"))
        {
            Acquire(mutex, 30000);
            try
            {
                foreach (string mapper in MapperServices)
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(Services + mapper))
                    {
                        if (key == null) continue;
                        if (IsSet(key.GetValue("DeleteFlag")))
                            throw new InstallerFailure("Windows is still removing " + mapper + ". Restart Windows, then run setup again.", RestartBeforeRetry);
                        throw new InvalidOperationException("Uninstall the previous input mapper (" + mapper + ") before running this package.");
                    }
                }

                if (IsSet(Registry.LocalMachine.GetValueAt(Services + package.ReadService, "DeleteFlag")))
                    throw new InstallerFailure("Windows is still removing the previous READ driver. Restart Windows, then run setup again.",
                        remove ? Restart : RestartBeforeRetry);
                using (var filters = new ReadClassFilters(package.ReadService))
                {
                    string image = ExistingInstalledImage(filters);
                    Version installed = image == null ? null : CheckInstalledPackage(image, remove);
                    return remove ? Uninstall(filters) : Install(filters, image, installed);
                }
            }
            finally { mutex.ReleaseMutex(); }
        }
    }

    private int Install(ReadClassFilters filters, string image, Version installed)
    {
        if (IsSet(Registry.LocalMachine.GetValueAt(statePath, "RemovalPending")))
            throw new InstallerFailure("Removal is pending for this edition. Run Uninstall to finish before reinstalling.", RestartBeforeRetry);

        VerifyPackage();
        // Inspect both keyboard and mouse classes before staging or replacing a driver.
        bool configured = filters.IsConfigured();
        string boot = CurrentBoot();
        var pendingBoot = Registry.LocalMachine.GetValueAt(statePath, "PendingBoot") as string;
        bool sameImage = image != null && installed == new Version(package.Version) && File.Exists(image) && SameFile(image, driver);
        if (configured && sameImage && pendingBoot == boot) return RequestInstallRestart();
        if (configured && sameImage && RunHelper("--status") == 0)
        {
            ClearValue("PendingBoot");
            log("The matching READ driver is already installed and responding.");
            return 0;
        }

        CheckProcess(RunPnP("/add-driver " + Quote(inf)), "Stage signed READ driver");
        using (var key = Registry.LocalMachine.CreateSubKey(statePath)) key.SetValue("PendingBoot", boot, RegistryValueKind.String);
        CheckProcess(RunHelper("--install-control " + Quote(inf)), "Configure the READ control device");
        string installedImage = InstalledImage();
        if (installedImage == null || CheckInstalledPackage(installedImage, false) != new Version(package.Version) || !SameFile(installedImage, driver))
            throw new InvalidOperationException("Windows did not register the matching signed READ service image. Class filters were left untouched.");
        filters.Apply(false);
        return RequestInstallRestart();
    }

    internal void VerifyPackage()
    {
        string contents = File.ReadAllText(inf);
        if (InfVersion(contents) != new Version(package.Version) ||
            contents.IndexOf(@"HID\", StringComparison.OrdinalIgnoreCase) >= 0 ||
            !Regex.IsMatch(contents, "^AddService=" + Regex.Escape(package.ReadService) + @",2,ReadService\r?$", RegexOptions.IgnoreCase | RegexOptions.Multiline))
            throw new InvalidDataException("The INF must install the matching READ filter on the root control endpoint only.");
        WindowsDriverPackage.VerifyPublisher(Path.Combine(folder, "Driver", package.Catalog));
        WindowsDriverPackage.VerifyPublisher(driver);
        string clock = Path.Combine(folder, "Driver", "TitanDemoClock.sys");
        if (File.Exists(clock)) WindowsDriverPackage.VerifyPublisher(clock);
    }

    private int Uninstall(ReadClassFilters filters)
    {
        string boot = CurrentBoot();
        var removalBoot = Registry.LocalMachine.GetValueAt(statePath, "RemovalBoot") as string;
        // Check the installed INF against this payload before changing the device or class lists.
        var packages = WindowsDriverPackage.FindPublishedPackages(package.Inf, new Version(package.Version), inf);
        using (var key = Registry.LocalMachine.CreateSubKey(statePath)) key.SetValue("RemovalPending", 1, RegistryValueKind.DWord);
        bool changed = filters.Apply(true, () => RecordRemovalBoot(boot));
        int result = RunHelper("--remove-control");
        CheckProcess(result, "Remove the READ control device");
        if (changed || result == Restart || DriverRunning() || removalBoot == boot)
            return RequestUninstallRestart(boot);

        bool restart = false;
        foreach (string name in packages)
        {
            result = RunPnP("/delete-driver " + name);
            CheckProcess(result, "Remove inactive driver package " + name);
            if (result == Restart)
            {
                RecordRemovalBoot(boot);
                restart = true;
            }
        }
        if (restart || IsSet(Registry.LocalMachine.GetValueAt(Services + package.ReadService, "DeleteFlag")))
            return RequestUninstallRestart(boot);
        ClearValue("PendingBoot");
        ClearValue("RemovalBoot");
        ClearValue("RemovalPending");
        log("Uninstall complete.");
        return 0;
    }

    private string InstalledImage()
    {
        using (var key = Registry.LocalMachine.OpenSubKey(Services + package.ReadService))
        {
            if (key == null) return null;
            string image = key.GetValue("ImagePath") as string;
            if (String.IsNullOrWhiteSpace(image)) throw new InvalidOperationException("The registered READ service has no image path.");
            image = image.Trim('"');
            if (image.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) image = Path.Combine(Windows, image.Substring(12));
            if (image.StartsWith(@"\??\", StringComparison.Ordinal)) image = image.Substring(4);
            if (!Path.IsPathRooted(image)) throw new InvalidOperationException("The registered READ service has an unexpected image path.");
            string store = Path.Combine(Windows, "System32", "DriverStore", "FileRepository") + Path.DirectorySeparatorChar;
            image = Path.GetFullPath(image);
            if (!image.StartsWith(store, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(Path.GetFileName(image), package.Driver, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The registered READ service does not reference its expected Driver Store image.");
            return image;
        }
    }

    private string ExistingInstalledImage(ReadClassFilters filters)
    {
        string image = InstalledImage();
        if (image == null) return null;
        string directory = Path.GetDirectoryName(image);
        string owner = Path.GetFileName(directory);
        bool knownOwner = false;
        foreach (string edition in MapperServices)
            if (owner.StartsWith(edition + "Control.inf_", StringComparison.OrdinalIgnoreCase)) knownOwner = true;
        if (!knownOwner) return image;

        try { File.GetAttributes(directory); return image; }
        catch (DirectoryNotFoundException) { }
        catch (FileNotFoundException) { }

        // PnP can remove the published package and leave its stopped service
        // registered. The next install can rebind it when no device uses it.
        if (DriverRunning() || filters.HasReadRegistration() || ControlDevicePresent())
            throw new InstallerFailure("Windows still references a missing READ package. Restart Windows, then use the matching READ installer to finish recovery.", RestartBeforeRetry);
        log("Windows retained a stopped READ service after removing its package. Setup can use the current package.");
        return null;
    }

    private static bool ControlDevicePresent()
    {
        using (var query = new ManagementObjectSearcher("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE Present = TRUE AND PNPClass = 'System'"))
        using (var devices = query.Get())
            foreach (ManagementObject device in devices)
                using (device)
                {
                    string id = device["PNPDeviceID"] as string;
                    if (id == null) continue;
                    foreach (string edition in MapperServices)
                        if (id.StartsWith(@"ROOT\" + edition + @"\", StringComparison.OrdinalIgnoreCase)) return true;
                }
        return false;
    }

    private Version CheckInstalledPackage(string image, bool remove)
    {
        string directory = Path.GetDirectoryName(image);
        string owner = Path.GetFileName(directory);
        if (!owner.StartsWith(package.Inf + "_", StringComparison.OrdinalIgnoreCase))
        {
            foreach (string edition in MapperServices)
                if (owner.StartsWith(edition + "Control.inf_", StringComparison.OrdinalIgnoreCase) &&
                    IsSet(Registry.LocalMachine.GetValueAt(State + edition, "RemovalPending")))
                    throw new InstallerFailure("The previous READ edition is still being uninstalled. Use that edition to finish removal.", RestartBeforeRetry);
            throw new InvalidOperationException("Another READ package owns the class filter service. Remove it before continuing.");
        }
        Version installed = InfVersion(File.ReadAllText(Path.Combine(directory, package.Inf)));
        var requested = new Version(package.Version);
        if (installed > requested || (remove && installed != requested))
            throw new InvalidOperationException("Use the installer matching the installed READ version (" + installed + ").");
        return installed;
    }

    internal static Version InfVersion(string contents)
    {
        var match = Regex.Match(contents, @"^DriverVer\s*=[^,\r\n]+,([0-9]+\.[0-9]+\.[0-9]+\.[0-9]+)[ \t\r]*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);
        if (!match.Success) throw new InvalidDataException("The READ package INF has no readable driver version.");
        return new Version(match.Groups[1].Value);
    }

    internal static bool SameFile(string first, string second)
    {
        using (var sha = SHA256.Create())
        using (var left = File.OpenRead(first))
        using (var right = File.OpenRead(second))
        {
            return Convert.ToBase64String(sha.ComputeHash(left)) == Convert.ToBase64String(sha.ComputeHash(right));
        }
    }

    private static string CurrentBoot()
    {
        using (var query = new ManagementObjectSearcher("SELECT LastBootUpTime FROM Win32_OperatingSystem"))
        using (var systems = query.Get())
            foreach (ManagementObject system in systems)
                using (system)
                    return ManagementDateTimeConverter.ToDateTime((string)system["LastBootUpTime"]).ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);
        throw new InvalidOperationException("Could not determine when Windows last started.");
    }

    private bool DriverRunning()
    {
        using (var controller = new ServiceController(package.ReadService))
        {
            try { return controller.Status != ServiceControllerStatus.Stopped; }
            catch (InvalidOperationException failure)
            {
                var native = failure.InnerException as Win32Exception;
                if (native != null && native.NativeErrorCode == 1060) return false;
                throw;
            }
        }
    }

    private int RunPnP(string args) { return RunProcess(Path.Combine(Windows, "System32", "pnputil.exe"), args); }
    private int RunHelper(string args) { return RunProcess(Path.Combine(folder, "NativeReadSetup.exe"), args); }

    private int RunProcess(string executable, string args)
    {
        var start = new ProcessStartInfo(executable, args) {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = folder
        };
        try
        {
            using (var process = Process.Start(start))
            {
                Task<string> output = process.StandardOutput.ReadToEndAsync();
                Task<string> errors = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                string stdout = output.GetAwaiter().GetResult().Trim();
                string stderr = errors.GetAwaiter().GetResult().Trim();
                if (stdout.Length != 0) log(stdout);
                if (stderr.Length != 0) log(stderr);
                return process.ExitCode;
            }
        }
        catch (Win32Exception error)
        {
            string name = Path.GetFileName(executable);
            if (error.NativeErrorCode == 1260 || error.NativeErrorCode == 577 || error.NativeErrorCode == 4551)
                throw new InstallerFailure("Windows application control blocked " + name + ". Ask your administrator to check the application control policy.", error.NativeErrorCode);
            throw new InstallerFailure("Could not start " + name + ": " + error.Message, error.NativeErrorCode);
        }
    }

    private static void CheckProcess(int result, string operation)
    {
        if (result != 0 && result != Restart)
            throw new InstallerFailure(operation + " failed (exit code " + result + ").", result);
    }

    private int RequestInstallRestart() { log("Restart Windows to load the class filter."); return Restart; }

    private int RequestUninstallRestart(string boot)
    {
        RecordRemovalBoot(boot);
        log("Restart Windows, then run Uninstall again to remove the inactive package.");
        return Restart;
    }

    private void RecordRemovalBoot(string boot)
    {
        using (var key = Registry.LocalMachine.CreateSubKey(statePath)) key.SetValue("RemovalBoot", boot, RegistryValueKind.String);
    }

    private void ClearValue(string name)
    {
        using (var key = Registry.LocalMachine.OpenSubKey(statePath, true))
            if (key != null) key.DeleteValue(name, false);
    }

    private static bool IsSet(object value) { return Object.Equals(value, 1); }
    private static string Quote(string path) { return "\"" + path + "\""; }

    internal static void Acquire(Mutex mutex, int timeout)
    {
        try
        {
            if (!mutex.WaitOne(timeout)) throw new InstallerFailure("Another setup operation is already running.", 1618);
        }
        catch (AbandonedMutexException) { }
    }
}

internal static class InstallerRegistry
{
    internal static object GetValueAt(this RegistryKey root, string path, string name)
    {
        using (var key = root.OpenSubKey(path)) return key == null ? null : key.GetValue(name);
    }
}
