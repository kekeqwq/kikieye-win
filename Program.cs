namespace KikiEye;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Console.Error.WriteLine($"kikieye {Config.Version}");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MonitorForm());
    }
}
