using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Tasklings;

/// <summary>
/// İndirilen exe'ye çift tıklanınca kendini kullanıcı klasörüne kurar:
/// Başlat menüsü kısayolu, "Uygulamalar" listesinde kaldırma kaydı, açılışta başlatma.
/// Yönetici izni istemez; her şey kullanıcının kendi profilinde.
/// </summary>
internal static class Installer
{
    public const string QuitEvent = "Tasklings.Quit";
    public const string MutexName = "Tasklings.Tekil";

    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Tasklings";

    private static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Tasklings");

    private static string InstalledExe => Path.Combine(Dir, "Tasklings.exe");

    private static string ShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Tasklings.lnk");

    private static string SettingsDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tasklings");

    /// <summary>Bu örnek kurulu kopyadan mı çalışıyor (taşınabilir değil mi)?</summary>
    public static bool IsInstalledCopy =>
        Environment.ProcessPath is string p &&
        string.Equals(Path.GetFullPath(p), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

    /// <summary>Menüden kaldırma: ayrı bir süreç kaldırır, bu örnek kapanma sinyalini alıp çıkar.</summary>
    public static void StartUninstall() =>
        Process.Start(new ProcessStartInfo(InstalledExe, "--uninstall") { UseShellExecute = false });

    /// <summary>Kurulu kopya dışında bir yerden (ör. İndirilenler) açıldıysa kurulum gerekir.</summary>
    public static bool ShouldInstall()
    {
        string? exe = Environment.ProcessPath;
        if (exe == null) return false;
        if (string.Equals(Path.GetFullPath(exe), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase)) return false;
        // geliştirme sırasında derleme klasöründen çalışırken kurma
        return !exe.Contains(@"\bin\", StringComparison.OrdinalIgnoreCase);
    }

    public static void Install()
    {
        string src = Environment.ProcessPath!;
        bool fresh = !File.Exists(InstalledExe);

        StopRunning();
        Directory.CreateDirectory(Dir);
        for (int i = 0; ; i++)
        {
            try { File.Copy(src, InstalledExe, true); break; }
            catch (IOException) when (i < 25) { Thread.Sleep(200); }
        }

        CreateShortcut();
        Register();
        if (fresh || Startup.Enabled) Startup.Register(InstalledExe);

        Process.Start(new ProcessStartInfo(InstalledExe, fresh ? "--welcome" : "") { UseShellExecute = false });
    }

    public static void Uninstall(bool quiet)
    {
        StopRunning();
        try { Startup.Enabled = false; } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
        try { File.Delete(ShortcutPath); } catch { }
        try { if (Directory.Exists(SettingsDir)) Directory.Delete(SettingsDir, true); } catch { }

        if (!quiet)
            MessageBox.Show("Tasklings has been removed from this computer.", "Tasklings",
                MessageBoxButtons.OK, MessageBoxIcon.Information);

        // Çalışan exe kendini silemez: bu süreç kapandıktan sonra klasörü arka planda sil.
        if (!string.Equals(Path.GetDirectoryName(Environment.ProcessPath), Dir, StringComparison.OrdinalIgnoreCase))
        {
            try { Directory.Delete(Dir, true); } catch { }
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{Dir}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden,
            });
        }
        catch { }
    }

    /// <summary>Açık bir Tasklings varsa kapanmasını ister ve kapanmasını bekler.</summary>
    private static void StopRunning()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(QuitEvent, out var ev))
            {
                ev.Set();
                ev.Dispose();
            }
        }
        catch { }

        for (int i = 0; i < 30; i++)
        {
            if (!Mutex.TryOpenExisting(MutexName, out var m)) return;
            m.Dispose();
            Thread.Sleep(100);
        }
    }

    private static void CreateShortcut()
    {
        try
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return;
            object shell = Activator.CreateInstance(t)!;
            object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { ShortcutPath })!;
            var lt = lnk.GetType();
            void Set(string name, object value) => lt.InvokeMember(name, BindingFlags.SetProperty, null, lnk, new[] { value });
            Set("TargetPath", InstalledExe);
            Set("WorkingDirectory", Dir);
            Set("Description", "Pixel creatures on your taskbar");
            Set("IconLocation", InstalledExe + ",0");
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        }
        catch { }
    }

    private static void Register()
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(UninstallKey);
            string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
            k.SetValue("DisplayName", "Tasklings");
            k.SetValue("DisplayVersion", version);
            k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("Publisher", "Tasklings");
            k.SetValue("DisplayIcon", InstalledExe);
            k.SetValue("InstallLocation", Dir);
            k.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
            k.SetValue("QuietUninstallString", $"\"{InstalledExe}\" --uninstall --quiet");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
        }
        catch { }
    }
}
