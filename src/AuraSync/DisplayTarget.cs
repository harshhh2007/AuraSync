using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
namespace AuraSync;
internal static class DisplayTarget
{
    internal static string DeviceName="";
    private static Forms.Screen Screen => Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==DeviceName) ?? Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
    [DllImport("gdi32.dll", CharSet=CharSet.Unicode)] private static extern IntPtr CreateDC(string driver,string device,IntPtr output,IntPtr init);
    [DllImport("gdi32.dll")] private static extern int GetDeviceCaps(IntPtr dc,int index);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    internal static int RefreshRate(string? device=null){
        var screen=device==null?Screen:Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==device)??Forms.Screen.PrimaryScreen??Screen;
        var dc=CreateDC("DISPLAY",screen.DeviceName,IntPtr.Zero,IntPtr.Zero);
        if(dc==IntPtr.Zero)return 60;
        try{int hz=GetDeviceCaps(dc,116);return hz>=30&&hz<=1000?hz:60;}finally{DeleteDC(dc);}
    }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int L,T,R,B; }
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    internal static void Fit(Window w){var b=Screen.Bounds;var h=new WindowInteropHelper(w).Handle;if(h==IntPtr.Zero){w.Left=0;w.Top=0;w.Width=SystemParameters.PrimaryScreenWidth;w.Height=SystemParameters.PrimaryScreenHeight;return;}SetWindowPos(h,IntPtr.Zero,b.X,b.Y,b.Width,b.Height,0x0014);}
    internal static bool ForegroundFullscreen(){var h=GetForegroundWindow();if(h==IntPtr.Zero||h==GetShellWindow())return false;GetWindowThreadProcessId(h,out uint pid);if(pid==(uint)Environment.ProcessId||!GetWindowRect(h,out var r))return false;var b=Screen.Bounds;return r.L<=b.Left+2&&r.T<=b.Top+2&&r.R>=b.Right-2&&r.B>=b.Bottom-2;}
}
