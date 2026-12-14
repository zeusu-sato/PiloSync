using System.Runtime.InteropServices;

namespace PiloSync.Cli;

public static class SendToShortcut
{
    public static (string Target, string Shortcut) Paths(string executableFolder, string sendToFolder) =>
        (Path.Combine(executableFolder, "PiloSync.exe"), Path.Combine(sendToFolder, Strings.Setup.SendToName + ".lnk"));
    public static string Create() => Create(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.SendTo));
    private static IEnumerable<string> OwnLinks(string executableFolder, string sendToFolder)
    {
        string target = Paths(executableFolder, sendToFolder).Target;
        foreach (string name in new[] { "PiloSync（Palm にインストール）", "PiloSync で Palm にインストール", "PiloSync - Install to Palm" })
        {
            string path = Path.Combine(sendToFolder, name + ".lnk");
            if (File.Exists(path) && string.Equals(Path.GetFullPath(ReadTarget(path)), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) yield return path;
        }
    }
    public static bool Exists(string executableFolder, string sendToFolder) => OwnLinks(executableFolder, sendToFolder).Any();
    public static void Remove(string executableFolder, string sendToFolder) { foreach (string path in OwnLinks(executableFolder, sendToFolder)) File.Delete(path); }
    public static string Create(string executableFolder, string sendToFolder)
    {
        var (target, shortcut) = Paths(executableFolder, sendToFolder);
        if (!File.Exists(target)) throw new FileNotFoundException(Strings.Setup.SendToNoLauncher, target);
        foreach (string name in new[] { "PiloSync（Palm にインストール）", "PiloSync で Palm にインストール", "PiloSync - Install to Palm" })
        {
            string old = Path.Combine(Path.GetDirectoryName(shortcut)!, name + ".lnk");
            if (!File.Exists(old)) continue;
            if (string.Equals(Path.GetFullPath(ReadTarget(old)), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) File.Delete(old);
            else if (string.Equals(old, shortcut, StringComparison.OrdinalIgnoreCase)) throw new IOException("The shortcut already exists and points to another application.");
        }
        Write(shortcut, target, Path.GetDirectoryName(target)!, target + ",0", Strings.Setup.SendToDescription);
        return shortcut;
    }
    // WScript.Shell は ANSI 経由で日本語名を保存・読込できないため、Unicode の IShellLinkW を使う。
    public static string ReadTarget(string path)
    {
        var link = (IShellLinkW)new ShellLinkObject();
        try { ((IPersistFile)link).Load(path, 0); var text = new System.Text.StringBuilder(1024); link.GetPath(text, text.Capacity, IntPtr.Zero, 0); return text.ToString(); }
        finally { Marshal.FinalReleaseComObject(link); }
    }
    public static void Write(string path, string target, string workingDirectory, string iconLocation, string description)
    {
        var link = (IShellLinkW)new ShellLinkObject();
        try
        {
            link.SetPath(target); link.SetWorkingDirectory(workingDirectory); link.SetDescription(description);
            int comma = iconLocation.LastIndexOf(','); link.SetIconLocation(iconLocation[..comma], int.Parse(iconLocation[(comma + 1)..]));
            ((IPersistFile)link).Save(path, true);
        }
        finally { Marshal.FinalReleaseComObject(link); }
    }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLinkObject { }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder file, int max, IntPtr data, int flags);
        void GetIDList(out IntPtr list); void SetIDList(IntPtr list);
        void GetDescription([MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder text, int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder text, int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetArguments([MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder text, int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetHotkey(out short key); void SetHotkey(short key);
        void GetShowCmd(out int show); void SetShowCmd(int show);
        void GetIconLocation([MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder text, int max, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string text, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string text, int reserved);
        void Resolve(IntPtr window, int flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string text);
    }
    [ComImport, Guid("0000010B-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPersistFile
    {
        void GetClassID(out Guid id); [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string path, int mode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string path, [MarshalAs(UnmanagedType.Bool)] bool remember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string path);
    }
}
