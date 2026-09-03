using System.Runtime.InteropServices;

namespace KikiEye;

internal sealed partial class MonitorForm : Form
{
    private CapturePreview? _preview;
    private AudioMonitor? _audio;
    private readonly int _accent;
    private bool _drag;
    private Point _dragMouse;
    private Point _dragLoc;

    public MonitorForm()
    {
        Text = "KikiEye";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        MinimizeBox = true;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = Color.Black;
        Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "kikieye.ico"));
        SetStyle(ControlStyles.UserMouse, true);
        _accent = Native.AccentColorRef();
        Console.Error.WriteLine($"kikieye: accent #{_accent & 0xFF:X2}{(_accent >> 8) & 0xFF:X2}{(_accent >> 16) & 0xFF:X2}");
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int pref = Native.DWMWCP_ROUND;
        Native.DwmSetWindowAttribute(Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
        int dark = 1;
        Native.DwmSetWindowAttribute(Handle, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        SetAccentBorder(true);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        float scale = DeviceDpi / 96f;
        int sw = GetSystemMetrics(0);
        int sh = GetSystemMetrics(1);
        int x = Math.Max(0, (sw - Config.Width) / 2);
        int y = Math.Max(0, (sh - Config.Height) / 2);
        SetWindowPos(Handle, IntPtr.Zero, x, y, Config.Width, Config.Height, SWP_NOZORDER);
        Console.Error.WriteLine($"kikieye: window {Config.Width}x{Config.Height} px  screen {sw}x{sh}  scale={scale:0.00}");

        try
        {
            _preview = new CapturePreview();
            _preview.Start(Handle);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"kikieye: capture {ex}");
            TaskDialog.ShowDialog(this, new TaskDialogPage
            {
                Caption = "KikiEye",
                Heading = "采集失败",
                Text = ex.Message,
                Buttons = { TaskDialogButton.OK },
                DefaultButton = TaskDialogButton.OK,
            });
            Close();
            return;
        }

        try
        {
            _audio = new AudioMonitor();
            _audio.Start();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"kikieye: audio {ex.Message}");
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (IsHandleCreated)
            _preview?.Fit(Handle);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        SetAccentBorder(true);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        SetAccentBorder(false);
    }

    private void SetAccentBorder(bool focused)
    {
        if (!IsHandleCreated) return;
        int color = focused ? _accent : Native.DWMWA_COLOR_NONE;
        Native.DwmSetWindowAttribute(Handle, Native.DWMWA_BORDER_COLOR, ref color, sizeof(int));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Q or Keys.Escape) { Close(); e.Handled = true; return; }
        if (e.KeyCode == Keys.M) { _audio?.ToggleMute(); e.Handled = true; }
        base.OnKeyDown(e);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_SYSCOMMAND = 0x0112;
        const int SC_MINIMIZE = 0xF020;
        const int SC_RESTORE = 0xF120;
        if (m.Msg == WM_SYSCOMMAND)
        {
            int cmd = m.WParam.ToInt32() & 0xFFF0;
            if (cmd == SC_MINIMIZE) { WindowState = FormWindowState.Minimized; return; }
            if (cmd == SC_RESTORE) { WindowState = FormWindowState.Normal; return; }
        }
        const int WM_LBUTTONDOWN = 0x0201;
        const int WM_LBUTTONUP = 0x0202;
        const int WM_MOUSEMOVE = 0x0200;
        if (m.Msg == WM_LBUTTONDOWN)
        {
            _drag = true;
            GetCursorPos(out var c);
            GetWindowRect(Handle, out var wr);
            _dragMouse = new Point(c.X, c.Y);
            _dragLoc = new Point(wr.left, wr.top);
            SetCapture(Handle);
            return;
        }
        if (m.Msg == WM_MOUSEMOVE && _drag)
        {
            GetCursorPos(out var c);
            SetWindowPos(Handle, IntPtr.Zero,
                _dragLoc.X + c.X - _dragMouse.X,
                _dragLoc.Y + c.Y - _dragMouse.Y,
                Config.Width, Config.Height, SWP_NOZORDER);
            return;
        }
        if (m.Msg == WM_LBUTTONUP)
        {
            _drag = false;
            ReleaseCapture();
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _audio?.Dispose();
        _preview?.Dispose();
        base.OnFormClosed(e);
    }

    private const uint SWP_NOZORDER = 0x0004;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SetCapture(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT pt);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rc);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int left, top, right, bottom; }
}