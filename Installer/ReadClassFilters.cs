using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

internal sealed class ReadClassFilters : IDisposable
{
    private const string ClassRoot = @"SYSTEM\CurrentControlSet\Control\Class\";
    private static readonly string[] Classes = { "{4D36E96B-E325-11CE-BFC1-08002BE10318}", "{4D36E96F-E325-11CE-BFC1-08002BE10318}" };
    private static readonly string[] ClassDrivers = { "kbdclass", "mouclass" };
    private static readonly string[] FilterNames = { "UpperFilters", "LowerFilters" };
    private static readonly StringComparer NameComparer = StringComparer.OrdinalIgnoreCase;
    private readonly string service;
    private readonly string otherService;
    private readonly Mutex mutex;

    private sealed class Change
    {
        internal string Path;
        internal string Value;
        internal string[] Before;
        internal string[] After;
    }

    internal ReadClassFilters(string service)
    {
        this.service = service;
        otherService = service == "InterceptorReadClass" ? "InterceptorKeyboardMouseReadClass" : "InterceptorReadClass";
        mutex = new Mutex(false, @"Global\InterceptorReadClassInstall");
        try { ReadInstaller.Acquire(mutex, 10000); }
        catch { mutex.Dispose(); throw; }
    }

    internal bool IsConfigured() { return Plan(false).Count == 0; }

    internal bool HasReadRegistration()
    {
        foreach (string id in Classes)
            using (var key = OpenClass(ClassRoot + id, false))
                foreach (string name in FilterNames)
                {
                    string[] entries = Read(key, name);
                    if (entries != null && (entries.Contains(service, NameComparer) || entries.Contains(otherService, NameComparer))) return true;
                }
        return false;
    }

    internal bool Apply(bool remove, Action beforeChange = null)
    {
        List<Change> changes = Plan(remove);
        if (changes.Count == 0) return false;
        if (beforeChange != null) beforeChange();
        var written = new List<Change>();
        try
        {
            foreach (var change in changes)
            {
                Exchange(change, change.Before, change.After);
                written.Add(change);
            }
        }
        catch (Exception failure)
        {
            var errors = new List<Exception> { failure };
            for (int i = written.Count - 1; i >= 0; --i)
            {
                var change = written[i];
                try { Exchange(change, change.After, change.Before); }
                catch (Exception rollback) { errors.Add(rollback); }
            }
            if (errors.Count != 1)
                throw new AggregateException("Some class filter changes could not be restored. Driver files were retained.", errors);
            throw;
        }
        return true;
    }

    private List<Change> Plan(bool remove)
    {
        var changes = new List<Change>();
        for (int i = 0; i < Classes.Length; ++i)
        {
            string path = ClassRoot + Classes[i];
            using (var key = OpenClass(path, false))
            {
                foreach (string name in FilterNames)
                {
                    string[] before = Read(key, name);
                    string[] current = before ?? new string[0];
                    bool upper = name == "UpperFilters";
                    if (upper && !current.Contains(ClassDrivers[i], NameComparer))
                        throw new InvalidDataException("Required Windows class driver missing: " + ClassDrivers[i]);
                    if (!remove && current.Contains(otherService, NameComparer))
                        throw new InvalidOperationException("Another READ filter is registered: " + otherService);
                    if ((!upper || remove) && !current.Contains(service, NameComparer)) continue;

                    string[] after = UpdatedFilters(current, service, upper && !remove);
                    if (!Equal(before, after)) changes.Add(new Change { Path = path, Value = name, Before = before, After = after });
                }
            }
        }
        return changes;
    }

    internal static string[] UpdatedFilters(string[] current, string service, bool append)
    {
        var next = current.Where(entry => !NameComparer.Equals(entry, service)).ToList();
        if (append) next.Add(service);
        return next.Count == 0 ? null : next.ToArray();
    }

    private static void Exchange(Change change, string[] expected, string[] next)
    {
        using (var key = OpenClass(change.Path, true))
        {
            if (!Equal(Read(key, change.Value), expected))
                throw new InvalidOperationException("The class filters changed concurrently: " + change.Path + " " + change.Value);
            if (next == null) key.DeleteValue(change.Value, false);
            else key.SetValue(change.Value, next, RegistryValueKind.MultiString);
        }
    }

    private static RegistryKey OpenClass(string path, bool writable)
    {
        var key = Registry.LocalMachine.OpenSubKey(path, writable);
        if (key == null) throw new InvalidOperationException("Windows device class is unavailable: " + path);
        return key;
    }

    private static string[] Read(RegistryKey key, string name)
    {
        object value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value == null) return null;
        var filters = value as string[];
        if (filters == null) throw new InvalidDataException("Invalid class filter value: " + key.Name + " " + name);
        return filters;
    }

    private static bool Equal(string[] left, string[] right)
    {
        return left == right || (left != null && right != null && left.SequenceEqual(right, StringComparer.Ordinal));
    }

    public void Dispose()
    {
        mutex.ReleaseMutex();
        mutex.Dispose();
    }
}
