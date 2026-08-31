namespace KikiEye;

internal sealed partial class MonitorForm
{
    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_MINIMIZEBOX = 0x20000;
            const int WS_SYSMENU = 0x80000;
            const int WS_EX_APPWINDOW = 0x00040000;
            var cp = base.CreateParams;
            cp.Style |= WS_MINIMIZEBOX | WS_SYSMENU;
            cp.ExStyle |= WS_EX_APPWINDOW;
            return cp;
        }
    }
}
