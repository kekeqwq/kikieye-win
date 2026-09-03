using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace KikiEye;

internal sealed class CapturePreview : IDisposable
{
    private IGraphBuilder? _graph;
    private IMediaControl? _control;
    private IVideoWindow? _window;

    public void Start(IntPtr hwnd)
    {
        var cap = FindCapture()
                  ?? throw new InvalidOperationException($"dshow device not found: {Config.DeviceId}");

        object graphObj = new FilterGraph();
        object builderObj = new CaptureGraphBuilder2();
        var graph = Com.Qi<IGraphBuilder>(graphObj);
        var builder = Com.Qi<ICaptureGraphBuilder2>(builderObj);
        builder.SetFiltergraph(graph);
        graph.AddFilter(cap, "capture");

        var preview = PinCat.Preview;
        var video = PinCat.Video;
        int hr = builder.RenderStream(in preview, in video, cap, null, null);
        if (hr < 0)
        {
            Console.Error.WriteLine($"kikieye: preview pin 0x{hr:X8}, trying capture pin");
            var capture = PinCat.Capture;
            hr = builder.RenderStream(in capture, in video, cap, null, null);
        }
        if (hr < 0)
            throw new InvalidOperationException($"RenderStream hr=0x{hr:X8}");

        var mc = Com.Qi<IMediaControl>(graphObj);
        try { mc.Pause(); } catch { }

        var vw = Com.Qi<IVideoWindow>(graphObj);
        Native.LogHr("put_Owner", vw.put_Owner(hwnd));
        vw.put_WindowStyle(Native.WS_CHILD | Native.WS_VISIBLE | Native.WS_CLIPSIBLINGS | Native.WS_CLIPCHILDREN);
        Native.LogHr("put_MessageDrain", vw.put_MessageDrain(hwnd));
        try { vw.put_AutoShow(-1); } catch { }
        try { vw.put_BorderColor(0); } catch { }
        _graph = graph;
        _control = mc;
        _window = vw;
        Fit(hwnd);

        mc.Run();
        Fit(hwnd);
        Console.Error.WriteLine($"kikieye: {Config.DeviceName}  {Config.Width}x{Config.Height}  {Config.Fps} fps  videowindow");
    }

    public void Fit(IntPtr hwnd)
    {
        if (_window is null && hwnd == IntPtr.Zero) return;
        var vw = _window;
        if (vw is null) return;
        var sz = Native.ClientRect(hwnd);
        int w = Config.Width;
        int h = Config.Height;
        Native.LogHr("SetWindowPosition", vw.SetWindowPosition(0, 0, w, h));
        Native.LogHr("put_Visible", vw.put_Visible(-1));
        Console.Error.WriteLine($"kikieye: video hwnd {w}x{h} px  (client {sz.Width}x{sz.Height})");
    }

    public void Stop()
    {
        try { _control?.Stop(); } catch { }
        try { _window?.put_Owner(IntPtr.Zero); } catch { }
    }

    public void Dispose()
    {
        Stop();
        if (_window is not null) Marshal.ReleaseComObject(_window);
        if (_control is not null) Marshal.ReleaseComObject(_control);
        if (_graph is not null) Marshal.ReleaseComObject(_graph);
        _window = null;
        _control = null;
        _graph = null;
    }

    private static IBaseFilter? FindCapture()
    {
        var t = Type.GetTypeFromCLSID(Native.CLSID_SystemDeviceEnum);
        if (t is null) return null;
        var cre = Com.Qi<ICreateDevEnum>(Activator.CreateInstance(t)!);
        int hr = cre.CreateClassEnumerator(in Native.CLSID_VideoInputDeviceCategory, out var en, 0);
        if (hr != 0 || en is null)
        {
            Console.Error.WriteLine("kikieye: dshow video x0");
            return null;
        }

        Native.Throw(Native.CreateBindCtx(0, out var ctx), "CreateBindCtx");
        IntPtr pbc = Marshal.GetIUnknownForObject(ctx);
        var filterId = new Guid("56a86895-0ad4-11ce-b03a-0020af0ba770"); // IBaseFilter
        var unkId = new Guid("00000000-0000-0000-C000-000000000046");
        IBaseFilter? found = null;
        int n = 0;
        try
        {
            while (true)
            {
                var one = new IMonikerDs[1];
                if (en.Next(1, one, IntPtr.Zero) != 0) break;
                int dhr = one[0].GetDisplayName(pbc, IntPtr.Zero, out var dn);
                string display = dhr >= 0 ? (dn ?? "") : "";
                Console.Error.WriteLine($"kikieye: dshow  {display}");
                n++;
                bool match = display.Contains(Config.DeviceId, StringComparison.OrdinalIgnoreCase)
                             || display.Contains(Config.DeviceName, StringComparison.OrdinalIgnoreCase);
                if (found is null && match)
                {
                    var iid = filterId;
                    int ohr = one[0].BindToObject(pbc, IntPtr.Zero, ref iid, out var filterObj);
                    if (ohr < 0 || filterObj is null)
                    {
                        iid = unkId;
                        ohr = one[0].BindToObject(pbc, IntPtr.Zero, ref iid, out filterObj);
                    }
                    if (ohr < 0 || filterObj is null)
                        Console.Error.WriteLine($"kikieye: BindToObject 0x{ohr:X8}");
                    else
                    {
                        found = Com.Qi<IBaseFilter>(filterObj);
                        Console.Error.WriteLine($"kikieye: opened {Config.DeviceName}");
                    }
                }
                Marshal.ReleaseComObject(one[0]);
            }
        }
        finally
        {
            Marshal.Release(pbc);
            Marshal.ReleaseComObject(ctx);
        }
        Console.Error.WriteLine($"kikieye: dshow video x{n}");
        return found;
    }
}

internal static class Com
{
    public static T Qi<T>(object com) where T : class
    {
        var unk = Marshal.GetIUnknownForObject(com);
        try
        {
            var iid = typeof(T).GUID;
            int hr = Marshal.QueryInterface(unk, in iid, out var p);
            if (hr < 0 || p == IntPtr.Zero)
                throw new InvalidCastException($"QI {typeof(T).Name} hr=0x{hr:X8}");
            try { return (T)Marshal.GetObjectForIUnknown(p); }
            finally { Marshal.Release(p); }
        }
        finally { Marshal.Release(unk); }
    }
}

internal static class PinCat
{
    public static readonly Guid Preview = new("fb6c4282-0353-11d1-905f-0000c0cc16ba");
    public static readonly Guid Capture = new("fb6c4281-0353-11d1-905f-0000c0cc16ba");
    public static readonly Guid Video = new("73646976-0000-0010-8000-00aa00389b71");
    public static readonly Guid LookDownstream = new("AC798BE0-98E3-11d1-B3F1-00AA003761C5");
}

internal static class Native
{
    public static readonly Guid CLSID_SystemDeviceEnum = new("62BE5D10-60EB-11d0-BD3B-00A0C911CE86");
    public static readonly Guid CLSID_VideoInputDeviceCategory = new("860BB310-5D01-11d0-BD3B-00A0C911CE86");
    public static readonly Guid FORMAT_VideoInfo = new("05589f80-c356-11ce-bf01-00aa0055595a");
    public const int WS_CHILD = 0x40000000;
    public const int WS_VISIBLE = 0x10000000;
    public const int WS_CLIPSIBLINGS = 0x04000000;
    public const int WS_CLIPCHILDREN = 0x02000000;
    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWA_BORDER_COLOR = 34;
    public const int DWMWCP_ROUND = 2;
    public const int DWMWA_COLOR_NONE = unchecked((int)0xFFFFFFFE);
    public const int WM_NCLBUTTONDOWN = 0x00A1;
    public const int HTCAPTION = 2;

    public const uint MF_VERSION = 0x00020070;
    public static readonly Guid MR_VIDEO_RENDER_SERVICE = new("1092a86c-ab1a-459a-a336-831fbc4d11ff");

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFStartup(uint version, uint flags);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFShutdown();

    [DllImport("ole32.dll")]
    public static extern int CreateBindCtx(uint reserved, out IBindCtx ppbc);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void Throw(int hr, string what)
    {
        if (hr < 0)
            throw new InvalidOperationException($"{what} hr=0x{hr:X8}", Marshal.GetExceptionForHR(hr));
    }

    public static void LogHr(string what, int hr)
    {
        if (hr < 0)
            Console.Error.WriteLine($"kikieye: {what} 0x{hr:X8}");
    }

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);

    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_SHOWWINDOW = 0x0040;

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern IntPtr SetCapture(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    internal struct POINT { public int X, Y; }

    [DllImport("user32.dll")]
    public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("dwmapi.dll")]
    public static extern int DwmGetColorizationColor(out uint pcrColorization, out bool pfOpaqueBlend);

    public static int AccentColorRef()
    {
        try
        {
            var s = new Windows.UI.ViewManagement.UISettings();
            var c = s.GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
            return c.R | (c.G << 8) | (c.B << 16);
        }
        catch
        {
            DwmGetColorizationColor(out uint color, out _);
            int r = (int)((color >> 16) & 0xFF);
            int g = (int)((color >> 8) & 0xFF);
            int b = (int)(color & 0xFF);
            return r | (g << 8) | (b << 16);
        }
    }

    public static Size ClientRect(IntPtr hwnd)
    {
        GetClientRect(hwnd, out var r);
        return new Size(r.right - r.left, r.bottom - r.top);
    }

    public static void FreeMediaType(ref AM_MEDIA_TYPE mt)
    {
        if (mt.cbFormat != 0 && mt.pbFormat != IntPtr.Zero)
        {
            Marshal.FreeCoTaskMem(mt.pbFormat);
            mt.cbFormat = 0;
            mt.pbFormat = IntPtr.Zero;
        }
        if (mt.pUnk != IntPtr.Zero)
        {
            Marshal.Release(mt.pUnk);
            mt.pUnk = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT { public int left, top, right, bottom; }
}

[ComImport, Guid("0000000f-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMonikerDs
{
    void GetClassID(out Guid pClassID);
    [PreserveSig] int IsDirty();
    void Load(IntPtr pStm);
    void Save(IntPtr pStm, [MarshalAs(UnmanagedType.Bool)] bool fClearDirty);
    void GetSizeMax(out long pcbSize);
    [PreserveSig] int BindToObject(IntPtr pbc, IntPtr pmkToLeft, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvResult);
    [PreserveSig] int BindToStorage(IntPtr pbc, IntPtr pmkToLeft, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvResult);
    [PreserveSig] int Reduce(IntPtr pbc, int dwReduceHowFar, IntPtr ppmkToLeft, out IntPtr ppmkReduced);
    [PreserveSig] int ComposeWith(IntPtr pmkRight, [MarshalAs(UnmanagedType.Bool)] bool fOnlyIfNotGeneric, out IntPtr ppmkComposite);
    [PreserveSig] int Enum([MarshalAs(UnmanagedType.Bool)] bool fForward, out IntPtr ppenumMoniker);
    [PreserveSig] int IsEqual(IntPtr pmkOtherMoniker);
    [PreserveSig] int Hash(out int pdwHash);
    [PreserveSig] int IsRunning(IntPtr pbc, IntPtr pmkToLeft, IntPtr pmkNewlyRunning);
    [PreserveSig] int GetTimeOfLastChange(IntPtr pbc, IntPtr pmkToLeft, out long pFileTime);
    [PreserveSig] int Inverse(out IntPtr ppmk);
    [PreserveSig] int CommonPrefixWith(IntPtr pmkOther, out IntPtr ppmkPrefix);
    [PreserveSig] int RelativePathTo(IntPtr pmkOther, out IntPtr ppmkRelPath);
    [PreserveSig] int GetDisplayName(IntPtr pbc, IntPtr pmkToLeft, [MarshalAs(UnmanagedType.LPWStr)] out string ppszDisplayName);
    [PreserveSig] int ParseDisplayName(IntPtr pbc, IntPtr pmkToLeft, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName, out int pchEaten, out IntPtr ppmkOut);
    [PreserveSig] int IsSystemMoniker(out int pdwMksys);
}

[ComImport, Guid("00000102-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IEnumMonikerDs
{
    [PreserveSig] int Next(int celt, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IMonikerDs[] rgelt, IntPtr pceltFetched);
    [PreserveSig] int Skip(int celt);
    [PreserveSig] int Reset();
    [PreserveSig] int Clone(out IEnumMonikerDs ppenum);
}

[ComImport, Guid("FA10746C-9B63-4b6c-BC49-FC300EA5F256")]
internal class EnhancedVideoRenderer { }

[ComImport, Guid("70e102b0-5556-11ce-97c0-00aa0055595a")]
internal class VideoRenderer { }

[ComImport, Guid("FA993888-4383-415A-A930-DD472A8CF6F7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFGetService
{
    [PreserveSig] int GetService(in Guid guidService, in Guid riid, out IntPtr ppvObject);
}

[ComImport, Guid("a490b1e4-ab84-4d31-a1b2-181e03b1077a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFVideoDisplayControl
{
    void GetNativeVideoSize(out int cx, out int cy);
    void GetIdealVideoSize(out int cx, out int cy);
    [PreserveSig] int SetVideoPosition(IntPtr pnrcSource, in Native.RECT prcDest);
    void GetVideoPosition(IntPtr pnrcSource, IntPtr prcDest);
    void SetAspectRatioMode(uint dwMode);
    void GetAspectRatioMode(out uint pdwMode);
    [PreserveSig] int SetVideoWindow(IntPtr hwndVideo);
    void GetVideoWindow(out IntPtr phwndVideo);
    void RepaintVideo();
    void GetCurrentImage(IntPtr pBih);
    void SetBorderColor(uint Clr);
    void GetBorderColor(out uint pClr);
    void SetRenderingPrefs(uint dwRenderFlags);
    void GetRenderingPrefs(out uint pdwRenderFlags);
    void SetFullscreen(int fFullscreen);
    void GetFullscreen(out int pfFullscreen);
}

[ComImport, Guid("e436ebb3-524f-11ce-9f53-0020af0ba770")]
internal class FilterGraph { }

[ComImport, Guid("BF87B6E1-8C27-11d0-B3F0-00AA003761C5")]
internal class CaptureGraphBuilder2 { }

[ComImport, Guid("56a868a9-0ad4-11ce-b03a-0020af0ba770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IGraphBuilder
{
    void AddFilter([MarshalAs(UnmanagedType.Interface)] IBaseFilter pFilter, [MarshalAs(UnmanagedType.LPWStr)] string pName);
    void RemoveFilter(IntPtr pFilter);
    void EnumFilters(out IntPtr ppEnum);
    void FindFilterByName([MarshalAs(UnmanagedType.LPWStr)] string pName, out IntPtr ppFilter);
    void ConnectDirect(IntPtr ppinOut, IntPtr ppinIn, IntPtr pmt);
    void Reconnect(IntPtr ppin);
    void Disconnect(IntPtr ppin);
    void SetDefaultSyncSource();
    void Connect(IntPtr ppinOut, IntPtr ppinIn);
    void Render(IntPtr ppinOut);
    void RenderFile([MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFile, IntPtr lpcwstrPlayList);
    void AddSourceFilter([MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFileName, [MarshalAs(UnmanagedType.LPWStr)] string lpcwstrFilterName, out IntPtr ppFilter);
    void SetLogFile(IntPtr hFile);
    void Abort();
    void ShouldOperationContinue();
}

[ComImport, Guid("93E5A4E0-2D50-11d2-ABFA-00A0C9C6E38D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICaptureGraphBuilder2
{
    void SetFiltergraph([MarshalAs(UnmanagedType.Interface)] IGraphBuilder pfg);
    void GetFiltergraph(out IGraphBuilder ppfg);
    void SetOutputFileName(in Guid pType, [MarshalAs(UnmanagedType.LPWStr)] string lpstrFile, out IntPtr ppf, out IntPtr ppSink);
    void FindInterface(in Guid pCategory, in Guid pType, [MarshalAs(UnmanagedType.Interface)] IBaseFilter pf, in Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppint);
    [PreserveSig] int RenderStream(in Guid pCategory, in Guid pType, [MarshalAs(UnmanagedType.IUnknown)] object pSource, [MarshalAs(UnmanagedType.IUnknown)] object? pfCompressor, [MarshalAs(UnmanagedType.IUnknown)] object? pfRenderer);
    void ControlStream(in Guid pCategory, in Guid pType, IntPtr pFilter, IntPtr pstart, IntPtr pstop, ushort wStartCookie, ushort wStopCookie);
    void AllocCapFile([MarshalAs(UnmanagedType.LPWStr)] string lpstr, long dwlSize);
    void CopyCaptureFile([MarshalAs(UnmanagedType.LPWStr)] string lpwstrOld, [MarshalAs(UnmanagedType.LPWStr)] string lpwstrNew, int fAllowEscAbort, IntPtr pCallback);
    void FindPin(IntPtr pSource, int pindir, in Guid pCategory, in Guid pType, [MarshalAs(UnmanagedType.Bool)] bool fUnconnected, int num, out IntPtr pPin);
}

[ComImport, Guid("56a86895-0ad4-11ce-b03a-0020af0ba770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IBaseFilter { }

[ComImport, Guid("56a868b1-0ad4-11ce-b03a-0020af0ba770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMediaControl
{
    void GetTypeInfoCount(out uint pctinfo);
    void GetTypeInfo(uint iTInfo, int lcid, out IntPtr ppTInfo);
    void GetIDsOfNames(ref Guid riid, IntPtr rgszNames, uint cNames, int lcid, IntPtr rgDispId);
    void Invoke(int dispIdMember, ref Guid riid, int lcid, short wFlags, IntPtr pDispParams, IntPtr pVarResult, IntPtr pExcepInfo, IntPtr puArgErr);
    void Run();
    void Pause();
    void Stop();
    void GetState(int msTimeout, out int pfs);
    void RenderFile([MarshalAs(UnmanagedType.BStr)] string strFilename);
    void AddSourceFilter([MarshalAs(UnmanagedType.BStr)] string strFilename, [MarshalAs(UnmanagedType.IDispatch)] out object ppUnk);
    void get_FilterCollection([MarshalAs(UnmanagedType.IDispatch)] out object ppUnk);
    void get_RegFilterCollection([MarshalAs(UnmanagedType.IDispatch)] out object ppUnk);
    void StopWhenReady();
}

[ComImport, Guid("56a868b4-0ad4-11ce-b03a-0020af0ba770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IVideoWindow
{
    void GetTypeInfoCount(out uint pctinfo);
    void GetTypeInfo(uint iTInfo, int lcid, out IntPtr ppTInfo);
    void GetIDsOfNames(ref Guid riid, IntPtr rgszNames, uint cNames, int lcid, IntPtr rgDispId);
    void Invoke(int dispIdMember, ref Guid riid, int lcid, short wFlags, IntPtr pDispParams, IntPtr pVarResult, IntPtr pExcepInfo, IntPtr puArgErr);
    void put_Caption([MarshalAs(UnmanagedType.BStr)] string strCaption);
    void get_Caption([MarshalAs(UnmanagedType.BStr)] out string strCaption);
    void put_WindowStyle(int windowStyle);
    void get_WindowStyle(out int windowStyle);
    void put_WindowStyleEx(int windowStyleEx);
    void get_WindowStyleEx(out int windowStyleEx);
    void put_AutoShow(int autoShow);
    void get_AutoShow(out int autoShow);
    void put_WindowState(int windowState);
    void get_WindowState(out int windowState);
    void put_BackgroundPalette(int backgroundPalette);
    void get_BackgroundPalette(out int backgroundPalette);
    [PreserveSig] int put_Visible(int visible);
    void get_Visible(out int visible);
    void put_Left(int left);
    void get_Left(out int left);
    void put_Width(int width);
    void get_Width(out int width);
    void put_Top(int top);
    void get_Top(out int top);
    void put_Height(int height);
    void get_Height(out int height);
    [PreserveSig] int put_Owner(IntPtr owner);
    void get_Owner(out IntPtr owner);
    [PreserveSig] int put_MessageDrain(IntPtr drain);
    void get_MessageDrain(out IntPtr drain);
    void get_BorderColor(out int color);
    void put_BorderColor(int color);
    void get_FullScreenMode(out int fullScreenMode);
    void put_FullScreenMode(int fullScreenMode);
    void SetWindowForeground(int focus);
    void NotifyOwnerMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
    [PreserveSig] int SetWindowPosition(int left, int top, int width, int height);
    void GetWindowPosition(out int left, out int top, out int width, out int height);
    void GetMinIdealImageSize(out int width, out int height);
    void GetMaxIdealImageSize(out int width, out int height);
    void GetRestorePosition(out int left, out int top, out int width, out int height);
    void HideCursor(int hideCursor);
    void IsCursorHidden(out int cursorHidden);
}

[ComImport, Guid("C6E13340-30AC-11d0-A18C-00A0C9118956"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAMStreamConfig
{
    [PreserveSig] int SetFormat(ref AM_MEDIA_TYPE pmt);
    void GetFormat(out IntPtr ppmt);
    void GetNumberOfCapabilities(out int piCount, out int piSize);
    void GetStreamCaps(int iIndex, out AM_MEDIA_TYPE pmt, IntPtr pSCC);
}

[ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICreateDevEnum
{
    [PreserveSig] int CreateClassEnumerator(in Guid type, out IEnumMonikerDs? enumMoniker, int flags);
}

[ComImport, Guid("55272A00-42CB-11CE-8135-00AA00300CAB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyBag
{
    void Read([MarshalAs(UnmanagedType.LPWStr)] string pszPropName, [In, Out, MarshalAs(UnmanagedType.Struct)] ref object pVar, IntPtr pErrorLog);
    void Write([MarshalAs(UnmanagedType.LPWStr)] string pszPropName, ref object pVar);
}

[StructLayout(LayoutKind.Sequential)]
internal struct AM_MEDIA_TYPE
{
    public Guid majortype;
    public Guid subtype;
    [MarshalAs(UnmanagedType.Bool)] public bool bFixedSizeSamples;
    [MarshalAs(UnmanagedType.Bool)] public bool bTemporalCompression;
    public uint lSampleSize;
    public Guid formattype;
    public IntPtr pUnk;
    public uint cbFormat;
    public IntPtr pbFormat;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VIDEOINFOHEADER
{
    public Native.RECT rcSource;
    public Native.RECT rcTarget;
    public uint dwBitRate;
    public uint dwBitErrorRate;
    public long AvgTimePerFrame;
    public BITMAPINFOHEADER bmiHeader;
}

[StructLayout(LayoutKind.Sequential)]
internal struct BITMAPINFOHEADER
{
    public uint biSize;
    public int biWidth;
    public int biHeight;
    public ushort biPlanes;
    public ushort biBitCount;
    public uint biCompression;
    public uint biSizeImage;
    public int biXPelsPerMeter;
    public int biYPelsPerMeter;
    public uint biClrUsed;
    public uint biClrImportant;
}
