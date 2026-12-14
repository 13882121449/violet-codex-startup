using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Leiden {
    // 只读取顶层窗口句柄、应用包标识和客户区边界。窗口样式只改自己的图层。
    static class Native {
        public const string Family="OpenAI.Codex_2p2nqsd0c76g0";
        const int ExStyle=-20, Layer=0x80000, Pass=0x20, Tool=0x80, NoActivate=0x08000000;
        const int Changes=Layer|Pass|Tool|NoActivate;
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo {public int Size;public Box Bounds,Work;public uint Flags;}
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo data);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        public static double Scale(IntPtr h){
            try{uint dpi=GetDpiForWindow(h);return dpi==0?1:dpi/96.0;}
            catch(EntryPointNotFoundException){return 1;}
        }
        public static bool Display(IntPtr h,out Box box){
            var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
            bool ok=GetMonitorInfo(MonitorFromWindow(h,2),ref info);
            box=info.Bounds;return ok&&box.Width>0&&box.Height>0;
        }
        public static void NoFocus(IntPtr h){SetStyle(h,ExStyle,GetStyle(h,ExStyle)|NoActivate|Tool);}
        [StructLayout(LayoutKind.Sequential)]
        struct Limits { public Location Reserved,Maximum,Position,MinTrack,MaxTrack; }
        // 无边框自有窗口由程序按物理屏幕定位。避免系统按当前桌面横屏范围截短竖屏或跨屏窗口。
        public static void AllowDisplayBounds(IntPtr h){
            HwndSource.FromHwnd(h).AddHook(delegate(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
                if(message==0x24&&lp!=IntPtr.Zero){
                    var limits=(Limits)Marshal.PtrToStructure(lp,typeof(Limits));
                    limits.MaxTrack.x=Math.Max(32767,limits.MaxTrack.x);
                    limits.MaxTrack.y=Math.Max(32767,limits.MaxTrack.y);
                    Marshal.StructureToPtr(limits,lp,false);
                    // 继续传给 WPF，使内容测量也采用这些边界，不能只放大外框。
                }
                return IntPtr.Zero;
            });
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct Box {
            public int L,T,R,B;
            public int Width {get{return R-L;}}
            public int Height {get{return B-T;}}
            public override string ToString(){return L+","+T+" / "+Width+"×"+Height;}
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Location {public int x,y;}
        delegate bool WindowCallback(IntPtr h,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback cb,IntPtr data);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int flag);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Box box);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h,out Box box);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h,ref Location pos);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetStyle(IntPtr h,int key);
        [DllImport("user32.dll",EntryPoint="SetWindowLongW")] static extern int SetStyle(IntPtr h,int key,int flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr place,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll",SetLastError=true)] static extern bool SetLayeredWindowAttributes(IntPtr h,uint color,byte alpha,uint flags);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int GetPackageFamilyName(IntPtr process,ref uint size,StringBuilder name);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h,uint flags,StringBuilder buffer,ref uint size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr handle,int attr,out int value,int size);
        public static uint Pid(IntPtr h){uint pid;GetWindowThreadProcessId(h,out pid);return pid;}
        public static bool Matches(IntPtr h) {
            if(h==IntPtr.Zero || !IsWindowVisible(h) || GetWindow(h,4)!=IntPtr.Zero ||
                (GetStyle(h,ExStyle)&Tool)!=0)return false;
            var cls=new StringBuilder(128);
            GetClassName(h,cls,cls.Capacity);
            if(!cls.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return false;
            IntPtr process=OpenProcess(0x1000,false,Pid(h));
            if(process==IntPtr.Zero)return false;
            try {
                var name=new StringBuilder(256);uint n=(uint)name.Capacity;
                if(GetPackageFamilyName(process,ref n,name)!=0 || !String.Equals(name.ToString(),Family,StringComparison.OrdinalIgnoreCase))return false;
                var path=new StringBuilder(2048);n=(uint)path.Capacity;
                if(!QueryFullProcessImageName(process,0,path,ref n))return false;
                return SupportedApp(name.ToString(),path.ToString());
            } finally {CloseHandle(process);}
        }
        public static bool SupportedApp(string family,string path) {
            if(!String.Equals(family,Family,StringComparison.OrdinalIgnoreCase))return false;
            // 只匹配已核对的应用包与桌面程序，安装目录及版本号可变。
            string file=System.IO.Path.GetFileName(path);
            return String.Equals(file,"ChatGPT.exe",StringComparison.OrdinalIgnoreCase) ||
                String.Equals(file,"Codex.exe",StringComparison.OrdinalIgnoreCase);
        }
        public static bool StillOpen(IntPtr h,uint pid) {
            return h!=IntPtr.Zero && pid!=0 && IsWindow(h) && Pid(h)==pid &&
                (IsWindowVisible(h)||IsIconic(h));
        }
        public static bool Visible(IntPtr h) {
            int hidden;
            return IsWindowVisible(h)&&!IsIconic(h)&&(DwmGetWindowAttribute(h,14,out hidden,4)!=0||hidden==0);
        }
        public static bool Bounds(IntPtr h,out Box r) {
            var pt=new Location();
            if(!GetClientRect(h,out r)||!ClientToScreen(h,ref pt))return false;
            r.L+=pt.x;r.R+=pt.x;r.T+=pt.y;r.B+=pt.y;
            return r.Width>=360&&r.Height>=280;
        }
        public static IntPtr Find() {
            IntPtr best=IntPtr.Zero, fg=GetForegroundWindow();long max=0;
            EnumWindows(delegate(IntPtr h,IntPtr unused){
                if(!Matches(h))return true;
                Box r;bool enough=Bounds(h,out r);
                if(!enough&&!IsIconic(h))return true;
                long score=1+Math.Max(0L,(long)r.Width*r.Height);
                if(Visible(h))score+=100000000;
                if(h==fg)score+=1000000000;
                if(score>max){max=score;best=h;}
                return true;
            },IntPtr.Zero);
            return best;
        }
        public static void Activate(IntPtr target) {
            if(target==IntPtr.Zero)return;
            if(IsIconic(target))ShowWindowAsync(target,9);
            SetForegroundWindow(target);
        }
        public static void Launch() {
            Process.Start(new ProcessStartInfo("explorer.exe",@"shell:AppsFolder\"+Family+"!App") {UseShellExecute=true});
        }
        public static bool IsPassthrough(IntPtr h) {
            return (GetStyle(h,ExStyle)&Changes)==Changes;
        }
        public static void Protect(IntPtr h) {
            SetStyle(h,ExStyle,GetStyle(h,ExStyle)|Changes);
            if(!IsPassthrough(h))throw new InvalidOperationException("无法设置鼠标穿透，已停用壁纸。");
        }
        public static bool Place(IntPtr h,Box b) {
            return SetWindowPos(h,IntPtr.Zero,b.L,b.T,b.Width,b.Height,0x10|0x200);
        }
        static IntPtr KeepFilmStyle(IntPtr h,int message,IntPtr key,IntPtr data,ref bool handled){
            // 只在自己的非透明放映窗开启整窗淡出时处理一次扩展样式通知。
            // WPF 默认会移除非逐像素透明窗口上的分层标志，视频子窗又不能使用逐像素透明。
            if(message==0x007C&&unchecked((int)key.ToInt64())==ExStyle)handled=true;
            return IntPtr.Zero;
        }
        public static bool FadeFilm(IntPtr h,byte alpha) {
            int style=GetStyle(h,ExStyle);
            if((style&Layer)==0){
                var source=HwndSource.FromHwnd(h);
                if(source==null)return false;
                source.AddHook(KeepFilmStyle);
                try{SetStyle(h,ExStyle,style|Layer);}
                finally{source.RemoveHook(KeepFilmStyle);}
            }
            if(SetLayeredWindowAttributes(h,0,alpha,2))return true;
#if TEST
            Console.WriteLine("透明度失败 "+Marshal.GetLastWin32Error()+"，设置前 "+style.ToString("X8")+"，设置后 "+GetStyle(h,ExStyle).ToString("X8"));
#endif
            SetStyle(h,ExStyle,style&~Layer);
            return false;
        }
        public static bool PlacePaper(IntPtr h,IntPtr host,Box b,IntPtr cover) {
            IntPtr front=GetForegroundWindow();
            if(front!=host&&(cover==IntPtr.Zero||front!=cover))return false;
            // 片尾预先铺好壁纸，只放到放映窗后方，避免画面提前透出来。
            if(cover!=IntPtr.Zero){
                return SetWindowPos(h,cover,b.L,b.T,b.Width,b.Height,0x10|0x200)
                    &&InFrontOf(cover,h)&&InFrontOf(h,host);
            }
            // 后台启动的非激活窗口即使定位成功，仍可能被 Windows 排在宿主下面。
            // 先用普通层级，确实落后时才提升自己的壁纸。全程保留宿主焦点。
            if(Place(h,b)&&InFrontOf(h,host))return GetForegroundWindow()==host;
            if(GetForegroundWindow()!=host)return false;
            return SetWindowPos(h,new IntPtr(-1),b.L,b.T,b.Width,b.Height,0x10|0x200)
                &&GetForegroundWindow()==host&&InFrontOf(h,host);
        }
        public static void LowerPaper(IntPtr h){
            if((GetStyle(h,ExStyle)&8)!=0)
                SetWindowPos(h,new IntPtr(-2),0,0,0,0,0x01|0x02|0x10|0x200);
        }
        public static bool InFrontOf(IntPtr h,IntPtr host) {
            // 绕过其他窗口（例如系统托盘），只判断两个指定窗口的相对层次。
            int limit=2048;
            for(var p=GetWindow(host,3);p!=IntPtr.Zero&&--limit>0;p=GetWindow(p,3)){
                if(p==h)return true;
            }
            return false;
        }
    }

    sealed class Wallpaper : FrameworkElement {
        readonly BitmapSource art=Art.Load("wall");
        public int Level=1;public bool Border=true;
        protected override void OnRender(DrawingContext d) {
            if(ActualWidth>0 && ActualHeight>0)Art.Paper(d,art,ActualWidth,ActualHeight,Level,Border);
        }
    }

    sealed class Glass : Window {
        public readonly Wallpaper Paper=new Wallpaper();
        public IntPtr Handle;
        public Glass() {
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
            Background=Brushes.Transparent;ShowActivated=false;ShowInTaskbar=false;
            IsHitTestVisible=false;Focusable=false;WindowStartupLocation=WindowStartupLocation.Manual;
            Width=1;Height=1;Left=-10000;Top=-10000;Content=Paper;
            SourceInitialized+=delegate {
                Handle=new WindowInteropHelper(this).Handle;
                Native.AllowDisplayBounds(Handle);
                Native.Protect(Handle);
                HwndSource.FromHwnd(Handle).AddHook(OnMessage);
            };
        }
        IntPtr OnMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
            if(msg==0x84){handled=true;return new IntPtr(-1);}
            if(msg==0x21){handled=true;return new IntPtr(3);}
            return IntPtr.Zero;
        }
        public void Vanish(){if(IsVisible){Hide();Native.LowerPaper(Handle);}}
        public void Attach(IntPtr host,bool enabled,IntPtr cover=default(IntPtr)) {
            Native.Box b,old;
            var fg=Native.GetForegroundWindow();
            if(!enabled || host==IntPtr.Zero || (fg!=host&&(cover==IntPtr.Zero||fg!=cover)) ||
                !Native.Visible(host) || !Native.Bounds(host,out b)){Vanish();return;}
            bool first=!IsVisible;
            if(first){Show();Native.Protect(Handle);}
            if(first||!Native.GetWindowRect(Handle,out old)||!b.Equals(old)||!Native.InFrontOf(Handle,host)||
                (cover!=IntPtr.Zero&&!Native.InFrontOf(cover,Handle))){
                if(!Native.PlacePaper(Handle,host,b,cover))Vanish();
            }
        }
    }
}
