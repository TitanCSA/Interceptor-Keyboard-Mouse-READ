using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;

internal static class WindowsDriverPackage
{
    private const string HardwarePublisher = "Microsoft Windows Hardware Compatibility Publisher";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TrustFile
    {
        internal uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] internal string Path;
        internal IntPtr File, Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        internal uint Size;
        internal IntPtr Policy, Client;
        internal uint Ui, Revocation, Choice;
        internal IntPtr File;
        internal uint StateAction;
        internal IntPtr StateData, Url;
        internal uint Flags, UiContext;
        internal IntPtr SignatureSettings;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProviderCert
    {
        internal uint Size;
        internal IntPtr Context;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperProvDataFromStateData(IntPtr stateData);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperGetProvSignerFromChain(IntPtr data, uint signer, [MarshalAs(UnmanagedType.Bool)] bool counterSigner, uint index);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperGetProvCertFromChain(IntPtr signer, uint index);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupGetInfDriverStoreLocation(string filename, IntPtr platform, string locale, StringBuilder store, int size, out int required);

    internal static void VerifyPublisher(string path)
    {
        var action = new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
        var file = new TrustFile { Size = (uint)Marshal.SizeOf(typeof(TrustFile)), Path = path };
        IntPtr filePointer = Marshal.AllocHGlobal((int)file.Size);
        Marshal.StructureToPtr(file, filePointer, false);
        var trust = new TrustData {
            Size = (uint)Marshal.SizeOf(typeof(TrustData)), Ui = 2, Choice = 1, File = filePointer, StateAction = 1
        };
        try
        {
            int result = WinVerifyTrust(new IntPtr(-1), ref action, ref trust);
            if (result != 0)
                throw new InvalidDataException("Windows could not verify the signature of " + Path.GetFileName(path) + " (0x" + result.ToString("X8") + ").");
            IntPtr data = WTHelperProvDataFromStateData(trust.StateData);
            IntPtr signer = data == IntPtr.Zero ? IntPtr.Zero : WTHelperGetProvSignerFromChain(data, 0, false, 0);
            IntPtr certificate = signer == IntPtr.Zero ? IntPtr.Zero : WTHelperGetProvCertFromChain(signer, 0);
            if (certificate != IntPtr.Zero)
            {
                var provider = (ProviderCert)Marshal.PtrToStructure(certificate, typeof(ProviderCert));
                using (var signingCertificate = new X509Certificate2(provider.Context))
                    if (String.Equals(signingCertificate.GetNameInfo(X509NameType.SimpleName, false), HardwarePublisher, StringComparison.Ordinal)) return;
            }
            throw new InvalidDataException("The driver package requires a Microsoft Windows Hardware Compatibility Publisher signature: " + Path.GetFileName(path));
        }
        finally
        {
            trust.StateAction = 2;
            WinVerifyTrust(new IntPtr(-1), ref action, ref trust);
            Marshal.DestroyStructure(filePointer, typeof(TrustFile));
            Marshal.FreeHGlobal(filePointer);
        }
    }

    internal static IList<string> FindPublishedPackages(string originalName, Version version, string packagedInf)
    {
        var matches = new List<string>();
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF");
        foreach (string published in Directory.EnumerateFiles(folder, "oem*.inf"))
        {
            string name = Path.GetFileName(published);
            if (!Regex.IsMatch(name, @"\Aoem[0-9]+\.inf\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) continue;
            var storedInf = new StringBuilder(32768);
            int required;
            if (!SetupGetInfDriverStoreLocation(published, IntPtr.Zero, null, storedInf, storedInf.Capacity, out required))
            {
                int error = Marshal.GetLastWin32Error();
                if (ReadInstaller.SameFile(published, packagedInf)) throw new Win32Exception(error, "Could not resolve the Driver Store path for " + name);
                continue;
            }
            string path = storedInf.ToString();
            if (!String.Equals(Path.GetFileName(path), originalName, StringComparison.OrdinalIgnoreCase)) continue;
            if (ReadInstaller.InfVersion(File.ReadAllText(path)) != version) continue;
            if (!ReadInstaller.SameFile(path, packagedInf)) throw new InvalidDataException("The Driver Store INF differs from this READ package: " + name);
            matches.Add(name);
        }
        return matches;
    }
}
