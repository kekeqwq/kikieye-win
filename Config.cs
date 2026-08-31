namespace KikiEye;

internal static class Config
{
    // ffmpeg -hide_banner -list_devices true -f dshow -i dummy
    public const string DeviceName = "Live Gamer ULTRA S GC553Pro";
    public const string DeviceId = "vid_07ca&pid_1553";
    public const string AudioDeviceName = "HDMI (Live Gamer ULTRA S GC553Pro)";
    public const int Width = 2560;
    public const int Height = 1440;
    public const int Fps = 120;
    public const int CornerDip = 12;
    public const string Version = "1.3.0";
    public const string Updated = "2026-08-31";
}
