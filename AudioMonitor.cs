using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace KikiEye;

internal sealed class AudioMonitor : IDisposable
{
    private WasapiCapture? _cap;
    private WasapiOut? _out;
    private BufferedWaveProvider? _buf;
    private bool _muted;

    public void Start()
    {
        using var en = new MMDeviceEnumerator();
        MMDevice? mic = null;
        foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            Console.Error.WriteLine($"kikieye: audio endpoint  {d.FriendlyName}");
            if (d.FriendlyName.Contains(Config.AudioDeviceName, StringComparison.OrdinalIgnoreCase) ||
                d.FriendlyName.Equals(Config.AudioDeviceName, StringComparison.OrdinalIgnoreCase))
            {
                mic = d;
                break;
            }
        }
        if (mic is null)
        {
            foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                if (d.FriendlyName.Contains("HDMI", StringComparison.OrdinalIgnoreCase) &&
                    d.FriendlyName.Contains("GC553", StringComparison.OrdinalIgnoreCase))
                {
                    mic = d;
                    break;
                }
            }
        }
        if (mic is null)
        {
            Console.Error.WriteLine($"kikieye: no audio endpoint '{Config.AudioDeviceName}'");
            return;
        }

        _cap = new WasapiCapture(mic);
        _buf = new BufferedWaveProvider(_cap.WaveFormat)
        {
            DiscardOnBufferOverflow = true,
            BufferDuration = TimeSpan.FromMilliseconds(80),
        };
        _cap.DataAvailable += (_, e) =>
        {
            if (!_muted) _buf.AddSamples(e.Buffer, 0, e.BytesRecorded);
        };
        _out = new WasapiOut(AudioClientShareMode.Shared, 40);
        _out.Init(_buf);
        _cap.StartRecording();
        _out.Play();
        Console.Error.WriteLine($"kikieye: audio {mic.FriendlyName}  unity gain  {_cap.WaveFormat}");
    }

    public void ToggleMute()
    {
        _muted = !_muted;
        Console.Error.WriteLine(_muted ? "kikieye: audio mute" : "kikieye: audio on");
    }

    public void Dispose()
    {
        try { _cap?.StopRecording(); } catch { }
        try { _out?.Stop(); } catch { }
        _cap?.Dispose();
        _out?.Dispose();
    }
}
