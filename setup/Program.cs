using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using Microsoft.Win32;

namespace KikiEye.Setup;

internal static class Program
{
    internal const string AppName = "KikiEye";
    internal const string Version = "1.4.0";
    internal static readonly string InstallDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);

    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        Application.SetColorMode(SystemColorMode.System);

        bool silent = args.Any(a => a.Equals("/S", StringComparison.OrdinalIgnoreCase)
                                 || a.Equals("/install", StringComparison.OrdinalIgnoreCase));
        bool uninstall = args.Any(a => a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)
                                    || a.Equals("/u", StringComparison.OrdinalIgnoreCase));
        try
        {
            if (uninstall)
            {
                Actions.Uninstall();
                if (!silent) MessageBox.Show("已卸载 KikiEye。", AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (silent)
            {
                Actions.Install();
                return;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.ExitCode = 1;
            return;
        }

        Application.Run(new SetupForm());
    }
}

internal static class Actions
{
    internal static string ExePath => Path.Combine(Program.InstallDir, "KikiEye.exe");

    internal static void Install()
    {
        using var zip = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")
            ?? throw new InvalidOperationException("安装包不完整。请用 pack.ps1 构建 Setup。");

        Directory.CreateDirectory(Program.InstallDir);
        KillApp();
        using (var ms = new MemoryStream())
        {
            zip.CopyTo(ms);
            ms.Position = 0;
            using var archive = new ZipArchive(ms, ZipArchiveMode.Read);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                var dest = Path.Combine(Program.InstallDir, entry.FullName.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                entry.ExtractToFile(dest, overwrite: true);
            }
        }

        var self = Environment.ProcessPath!;
        var uninst = Path.Combine(Program.InstallDir, "Uninstall.exe");
        if (!string.Equals(self, uninst, StringComparison.OrdinalIgnoreCase))
            File.Copy(self, uninst, overwrite: true);

        var ico = Path.Combine(Program.InstallDir, "kikieye.ico");
        Shortcut(StartMenuLink(), ExePath, ico);
        Shortcut(DesktopLink(), ExePath, ico);
        WriteUninstallKey(uninst);
    }

    internal static void Uninstall()
    {
        TryDelete(StartMenuLink());
        TryDelete(DesktopLink());
        KillApp();
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall", writable: true))
            key?.DeleteSubKey("KikiEye", throwOnMissingSubKey: false);

        var dir = Program.InstallDir;
        if (!Directory.Exists(dir)) return;

        var bat = Path.Combine(Path.GetTempPath(), "kikieye-uninst.cmd");
        File.WriteAllText(bat, $"""
            @echo off
            timeout /t 1 /nobreak >nul
            rmdir /s /q "{dir}"
            del "%~f0"
            """);
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{bat}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        });
    }

    internal static void KillApp()
    {
        foreach (var p in Process.GetProcessesByName("KikiEye"))
        {
            try
            {
                if (p.Id == Environment.ProcessId) continue;
                p.CloseMainWindow();
                if (!p.WaitForExit(1500)) p.Kill(entireProcessTree: true);
            }
            catch { }
        }
    }

    internal static bool IsInstalled() => File.Exists(ExePath);

    private static string StartMenuLink() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "KikiEye.lnk");

    private static string DesktopLink() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "KikiEye.lnk");

    private static void Shortcut(string link, string target, string icon)
    {
        var t = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("WScript.Shell unavailable");
        dynamic shell = Activator.CreateInstance(t)!;
        dynamic sc = shell.CreateShortcut(link);
        sc.TargetPath = target;
        sc.WorkingDirectory = Path.GetDirectoryName(target);
        sc.WindowStyle = 1;
        sc.Description = "KikiEye";
        if (File.Exists(icon)) sc.IconLocation = icon;
        else sc.IconLocation = target;
        sc.Save();
    }

    private static void WriteUninstallKey(string uninst)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\KikiEye")!;
        key.SetValue("DisplayName", "KikiEye");
        key.SetValue("DisplayVersion", Program.Version);
        key.SetValue("Publisher", "KikiEye contributors");
        key.SetValue("InstallLocation", Program.InstallDir);
        key.SetValue("DisplayIcon", ExePath);
        key.SetValue("UninstallString", $"\"{uninst}\" /uninstall");
        key.SetValue("QuietUninstallString", $"\"{uninst}\" /uninstall /S");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("URLInfoAbout", "https://github.com/kekeqwq/kikieye");
        long kb = 0;
        try
        {
            foreach (var f in Directory.EnumerateFiles(Program.InstallDir, "*", SearchOption.AllDirectories))
                kb += new FileInfo(f).Length;
            key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, kb / 1024), RegistryValueKind.DWord);
        }
        catch { }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}

internal sealed class SetupForm : Form
{
    public SetupForm()
    {
        Text = $"KikiEye {Program.Version} 安装";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Regular, GraphicsUnit.Point);

        var ico = Path.Combine(AppContext.BaseDirectory, "kikieye.ico");
        if (File.Exists(ico)) Icon = new Icon(ico);

        var label = new Label
        {
            Text = "安装到当前用户：开始菜单 + 桌面快捷方式。不需要管理员。设置 → 应用 里可卸载。",
            AutoSize = true,
            MaximumSize = new Size(420, 0),
            Margin = new Padding(0, 0, 0, 12),
            UseMnemonic = false,
        };
        var install = new Button
        {
            Text = "安装",
            AutoSize = true,
            MinimumSize = new Size(120, 36),
            FlatStyle = FlatStyle.System,
            Margin = new Padding(0, 0, 8, 0),
        };
        var uninstall = new Button
        {
            Text = "卸载",
            AutoSize = true,
            MinimumSize = new Size(120, 36),
            FlatStyle = FlatStyle.System,
            Margin = new Padding(0, 0, 8, 0),
        };
        var close = new Button
        {
            Text = "关闭",
            AutoSize = true,
            MinimumSize = new Size(120, 36),
            FlatStyle = FlatStyle.System,
            DialogResult = DialogResult.Cancel,
        };
        AcceptButton = install;
        CancelButton = close;

        install.Click += (_, _) =>
        {
            try
            {
                Actions.Install();
                var r = MessageBox.Show(this, "安装完成。现在启动？", Program.AppName,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (r == DialogResult.Yes)
                    Process.Start(new ProcessStartInfo(Actions.ExePath) { UseShellExecute = true });
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        uninstall.Click += (_, _) =>
        {
            if (!Actions.IsInstalled())
            {
                MessageBox.Show(this, "未安装。", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, "卸载 KikiEye？", Program.AppName,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                Actions.Uninstall();
                MessageBox.Show(this, "已卸载。", Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            WrapContents = false,
            Margin = new Padding(0, 8, 0, 0),
        };
        row.Controls.AddRange([install, uninstall, close]);
        var col = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(24, 20, 24, 20),
        };
        col.Controls.AddRange([label, row]);
        Controls.Add(col);
    }
}

