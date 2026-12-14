using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Leiden {
    sealed partial class PostOffice {
        bool simulating;
        IntPtr sample;
        public void SetSample(Window next){
            simulating=true;mute=true;autoplay=true;
            sample=next==null?IntPtr.Zero:new WindowInteropHelper(next).Handle;
            Console.WriteLine("测试窗口 "+sample+"，前台 "+Native.GetForegroundWindow());
        }
        public void TraceState(){
            Native.Box box;
            Console.WriteLine("毫秒 "+clock.ElapsedMilliseconds+"，前台 "+Native.GetForegroundWindow()+"，宿主 "+cycle.Window+"，目标 "+sample+"，可见 "+Native.Visible(sample)+"，尺寸有效 "+Native.Bounds(sample,out box)+"，已触发 "+cycle.Presented+"，放映 "+Showing+"，计时 "+Watching);
            if(glass.Handle!=IntPtr.Zero)Console.WriteLine("图层 "+glass.Handle+"，可见 "+glass.IsVisible+"，穿透 "+Native.IsPassthrough(glass.Handle)+"，前置 "+Native.InFrontOf(glass.Handle,cycle.Window));
        }
        public bool Watching {get{return tick.IsEnabled&&!exiting;}}
        public bool Showing {get{return intro!=null&&intro.IsVisible;}}
        public Overture FilmWindow {get{return intro;}}
        public bool FilmVisible {
            get{
                if(!Showing)return false;
                var h=new WindowInteropHelper(intro).Handle;
                Native.Box b;
                bool shown=Native.Visible(h),ahead=Native.InFrontOf(h,cycle.Window);
                Native.GetWindowRect(h,out b);
                Console.WriteLine("放映窗口 "+h+"，可见 "+shown+"，在宿主上方 "+ahead+"，位置 "+b);
                return shown&&ahead&&b.Width>600&&b.Height>360;
            }
        }
        public void AllowRealHost(){simulating=false;mute=true;autoplay=true;}
        public bool Covered {get{return glass.IsVisible&&Native.IsPassthrough(glass.Handle)&&Native.InFrontOf(glass.Handle,cycle.Window);}}
        public void Skip(){intro.Finish();}
        public void EndTest(){Quit("测试结束");}
    }
    // 只在测试版本中调用。不给宿主发送按键或鼠标事件。
    static partial class Checks {
        internal static bool Measure;
        [DllImport("user32.dll")]static extern bool GetLayeredWindowAttributes(IntPtr h,out uint color,out byte opacity,out uint mode);
        internal static readonly System.Collections.Generic.List<long> Frames=new System.Collections.Generic.List<long>(4000);
        // 从实际窗口的绘制回调末尾取点，统计提交间隔，不把它当成显示器扫描率。
        static int Performance(){
            var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            var h=Native.Find();
            Console.WriteLine("本次窗口匹配 "+h+"，可见 "+Native.Visible(h));
            var screen=ScreenForTest(h);
            Console.WriteLine("目标 "+screen.Bounds+"，渲染等级 "+(RenderCapability.Tier>>16));
            var time=Stopwatch.StartNew();
            var w=new Overture(true,h,true);
            bool proof=Array.IndexOf(Environment.GetCommandLineArgs(),"--blend-proof")>=0;
            var values=new System.Collections.Generic.HashSet<byte>();
            var sampler=new DispatcherTimer(DispatcherPriority.Normal){Interval=TimeSpan.FromMilliseconds(7)};
            int sampled=0,tailCount=0;
            if(proof){
                // 放到虚拟桌面以外，验证媒体时钟和实际窗口透明度，不占用前台。
                w.Topmost=false;w.ShowActivated=false;w.ShowInTaskbar=false;
                w.SourceInitialized+=delegate{
                    Native.Place(new WindowInteropHelper(w).Handle,new Native.Box{L=-24000,T=-24000,R=-22400,B=-23058});
                };
                sampler.Tick+=delegate{
                    byte alpha;uint color,mode;
                    sampled++;if(w.Watched>=14.48)tailCount++;
                    if(GetLayeredWindowAttributes(new WindowInteropHelper(w).Handle,out color,out alpha,out mode)&&(mode&2)!=0)
                        values.Add(alpha);
                };
                sampler.Start();
            }
            Console.WriteLine("放映窗口构造和资源准备 {0:F1} 毫秒",time.Elapsed.TotalMilliseconds);
            int before=GC.CollectionCount(0);
            Measure=true;app.Run(w);Measure=false;
            sampler.Stop();
            if(proof){
                Console.WriteLine("透明度独立取样 "+sampled+" 次，过渡期间 "+tailCount+" 次");
                Console.WriteLine("从本次放映窗口读回 {0} 档不透明度，到达全透明 {1}",values.Count,values.Contains(0));
                Check(values.Count>=6&&values.Contains(0),"实际窗口完成淡出");
            }
            if(w.Rendered>=0){
                Console.WriteLine(w.SubmittedFrames?"已提交 {0} 帧，时间戳缺帧 {1}，媒体进度 {2:F3} 秒。":"媒体引擎渲染帧数 {0}，丢帧 {1}，媒体进度 {2:F3} 秒。",w.Rendered,w.Dropped,w.Watched);
                return w.Completed&&w.Rendered>0?0:1;
            }
            if(Frames.Count<2)return 1;
            var gaps=new System.Collections.Generic.List<double>();
            int jank=0,longGap=0;double worstAt=0,worst=0;
            double per=1000.0/Stopwatch.Frequency;
            for(int i=1;i<Frames.Count;i++){
                double gap=(Frames[i]-Frames[i-1])*per;
                gaps.Add(gap);if(gap>25)jank++;if(gap>50)longGap++;
                if(gap>worst){worst=gap;worstAt=(Frames[i]-Frames[0])*per;}
            }
            gaps.Sort();
            double seconds=(Frames[Frames.Count-1]-Frames[0])*per/1000;
            Console.WriteLine("时长 {0:F3} 秒，绘制 {1} 帧，平均 {2:F2} 帧/秒，零代回收 {3} 次",seconds,Frames.Count,gaps.Count/seconds,GC.CollectionCount(0)-before);
            Console.WriteLine("间隔毫秒：中位 {0:F2}，P95 {1:F2}，P99 {2:F2}，最大 {3:F2}，位置 {4:F3} 秒，超过25毫秒 {5}，超过50毫秒 {6}",gaps[gaps.Count/2],gaps[(int)(gaps.Count*.95)],gaps[(int)(gaps.Count*.99)],worst,worstAt/1000,jank,longGap);
            return seconds>14.6?0:1;
        }
        internal static System.Windows.Forms.Screen ScreenForTest(IntPtr h){
            if(h!=IntPtr.Zero&&Native.Visible(h))return System.Windows.Forms.Screen.FromHandle(h);
            foreach(var s in System.Windows.Forms.Screen.AllScreens){
                if(s.Bounds.Width==2560&&s.Bounds.Height==1600)return s;
            }
            return System.Windows.Forms.Screen.PrimaryScreen;
        }
        [StructLayout(LayoutKind.Sequential)]struct Pt{public int x,y;}
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Pt p);
        [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,int flag);
        [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int mode);
        [DllImport("user32.dll")]static extern IntPtr GetTopWindow(IntPtr parent);
        static int TraceLayer(int owner,int seconds){
            var clock=Stopwatch.StartNew();string last=null;int inFocus=0,covered=0;
            while(clock.Elapsed.TotalSeconds<seconds){
                var h=Native.Find();var fg=Native.GetForegroundWindow();
                bool front=h!=IntPtr.Zero&&fg==h;
                if(front)inFocus++;
                string state=front?"客户端前台":Native.Pid(fg)==owner?"主题前台":"客户端后台";
                Native.Box client;Native.Bounds(h,out client);
                var current=GetTopWindow(IntPtr.Zero);
                for(int i=0;i<2048&&current!=IntPtr.Zero;i++,current=GetWindow(current,2)){
                    if(Native.Pid(current)!=owner||!Native.IsWindowVisible(current))continue;
                    Native.Box b;Native.GetWindowRect(current,out b);
                    bool above=Native.InFrontOf(current,h),pass=Native.IsPassthrough(current);
                    state+=" | "+b+" 前置="+above+" 穿透="+pass;
                    if(front&&above&&pass&&b.Equals(client))covered++;
                }
                if(last!=state){Console.WriteLine(clock.ElapsedMilliseconds+" 毫秒 "+state);last=state;}
                Thread.Sleep(180);
            }
            Console.WriteLine("客户端前台采样 "+inFocus+"，同尺寸可穿透图层采样 "+covered);
            return covered>0?0:1;
        }
        static int Observe(int own,bool playing){
            IntPtr front=Native.GetForegroundWindow();
            Native.Box b;
            if(playing){
                IntPtr client=Native.Find();
                IntPtr film=front;
                while(film!=IntPtr.Zero&&(!Native.Visible(film)||Native.Pid(film)!=own))film=GetWindow(film,3);
                Check(film!=IntPtr.Zero&&client!=IntPtr.Zero&&Native.InFrontOf(film,client)&&!Native.IsPassthrough(film),"正式版开场可见且在 Codex 上方");
                Check(Native.GetWindowRect(film,out b)&&b.Width>600&&b.Height>360,"放映窗口 "+b);
                return 0;
            }
            Check(Native.Matches(front),"开场结束后回到 Codex");
            Native.Box target;
            Check(Native.Bounds(front,out target),"正式版宿主 "+target);
            IntPtr layer=GetWindow(front,3);
            while(layer!=IntPtr.Zero&&(!Native.IsWindowVisible(layer)||Native.Pid(layer)!=own))layer=GetWindow(layer,3);
            Check(layer!=IntPtr.Zero&&Native.IsPassthrough(layer),"正式版壁纸可见且穿透");
            Check(Native.GetWindowRect(layer,out b)&&b.Equals(target),"正式版壁纸匹配 "+b);
            return 0;
        }
        static void Check(bool ok,string what) {
            Console.WriteLine((ok?"通过   ":"失败   ")+what);
            if(!ok)throw new InvalidOperationException(what);
        }
        static void Pump(int ms) {
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
            timer.Tick+=delegate{timer.Stop();frame.Continue=false;};
            timer.Start();Dispatcher.PushFrame(frame);
        }
        static void AssertVisible(Glass layer,IntPtr h) {
            Native.Box expected,actual;
            Check(Native.Bounds(h,out expected),"获得客户区 "+expected);
            layer.Attach(h,true);Pump(160);layer.Attach(h,true);Pump(60);
            Check(layer.IsVisible,"前台窗口显示壁纸");
            Check(Native.InFrontOf(layer.Handle,h),"壁纸实际位于宿主上方");
            Check(Native.IsPassthrough(layer.Handle),"分层、透明、禁止激活、工具窗口样式");
            Check(Native.GetWindowRect(layer.Handle,out actual)&&actual.Equals(expected),"壁纸边界 "+actual);
            Check(Native.GetForegroundWindow()==h,"宿主保留键盘焦点");
            var point=new Pt{x=expected.L+expected.Width/2,y=expected.T+expected.Height/2};
            var hit=WindowFromPoint(point);
            Check(hit!=layer.Handle&&(hit==h||GetAncestor(hit,2)==h),"中心点命中宿主");
        }
        static void CheckPaper(PostOffice app,string what){
            // 等实际显示稳定，避开系统刚结束窗口切换的瞬间。持续约 0.4 秒仍在上方才通过。
            int valid=0;
            for(int i=0;i<30;i++){
                Pump(80);
                if(app.Covered)valid++;else valid=0;
                if(valid>=5)break;
            }
            app.TraceState();Check(valid>=5,what);
        }
        static void Simulation(){
            Check(PostOffice.PassiveStart(new[]{"--app-start"})&&PostOffice.PassiveStart(new[]{"--watch","--app-start"}),"收到应用启动事件只恢复主题，不重复打开客户端");
            Check(PostOffice.PassiveStart(new[]{"--watch"})&&!PostOffice.PassiveStart(new string[0]),"保留登录待命和手动打开两种入口");
            var fresh=new OpeningCycle();
            IntPtr reopened=new IntPtr(128);
            Check(!fresh.Observe(false,IntPtr.Zero,0,0)&&!fresh.Observe(false,reopened,52,280)
                &&fresh.Observe(true,reopened,52,550)&&!fresh.Observe(true,reopened,52,1050),
                "两者退出后全新实例只播放一次");
            Check(Overture.FilmAlpha(14.48)==255&&Overture.FilmAlpha(14.94)==0,"淡出前保持原画，片尾完全透明");
            byte alpha=255;int levels=0;
            for(int i=0;i<=900;i++){
                byte next=Overture.FilmAlpha(i/60.0);
                if(next>alpha)throw new InvalidOperationException("片尾透明度发生反跳");
                if(next<alpha)levels++;
                alpha=next;
            }
            Check(levels>=25,"逐帧校验片尾平滑过渡");
            var gap=new FocusGap();
            Check(!gap.Expired(true,100)&&!gap.Expired(true,400)&&!gap.Expired(false,410),"短暂失焦后允许继续播放");
            Check(!gap.Expired(true,500)&&gap.Expired(true,850),"持续切换应用才结束片头");
            var s=new OpeningCycle();
            IntPtr a=new IntPtr(121),b=new IntPtr(124);
            Check(!s.Observe(false,IntPtr.Zero,0,0)&&!s.Observe(false,IntPtr.Zero,0,600000),"空闲十分钟不放映");
            Check(!s.Observe(false,a,8,601000)&&s.Observe(true,a,8,601250),"首次打开，稳定后放映");
            s.Retry();
            Check(!s.Observe(true,a,8,601350)&&s.Observe(true,a,8,601650),"放映前焦点短暂丢失，重新稳定后补播");
            Check(!s.Observe(true,a,8,602000)&&s.Ready,"同一窗口连续刷新不重复放映");
            Check(!s.Observe(true,IntPtr.Zero,0,603000)&&!s.Ready&&!s.Observe(true,a,8,605000)&&s.Ready,"切走再切回只恢复壁纸");
            Check(!s.Observe(true,b,8,606000)&&s.Ready,"同进程副窗口不重复放映");
            Check(!s.Observe(false,IntPtr.Zero,0,607000)&&!s.Presented,"客户端关闭后重新待命");
            Check(!s.Observe(false,b,8,610000)&&s.Observe(true,b,8,610270),"托盘关闭后同一窗口重新打开");
            Check(!s.Observe(false,a,10,610500)&&s.Observe(true,a,10,610760),"更新后旧进程退出，新进程立即重开");
            Check(!s.Observe(true,a,12,611000)&&s.Observe(true,a,12,611260),"客户端更新与句柄复用");
            Check(Native.SupportedApp(Native.Family,@"C:\WindowsApps\OpenAI.Codex_26.1209.4107.0_x64__2p2nqsd0c76g0\app\ChatGPT.exe")&&
                Native.SupportedApp(Native.Family,@"C:\WindowsApps\OpenAI.Codex_26.1209.5187.0_x64__2p2nqsd0c76g0\app\ChatGPT.exe"),"版本目录改变不影响匹配");
            Check(!Native.SupportedApp("Other",@"C:\ChatGPT.exe")&&!Native.SupportedApp(Native.Family,@"C:\cmd.exe"),"排除其他包和其他程序");
        }
        static Window CreateHost(PostOffice app){
            var w=new Window{Title="暮港来信 · 模拟主窗口",Width=720,Height=435,Topmost=true,Background=Art.B("#101C30"),WindowStartupLocation=WindowStartupLocation.CenterScreen};
            w.Show();app.SetSample(w);w.Activate();return w;
        }
        static int Flow(bool wait){
            int status=1;
            using(var pulse=new EventWaitHandle(false,EventResetMode.AutoReset)){
                var app=new PostOffice(pulse,false);app.SetSample(null);
                app.Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate{
                    Window mock=null;
                    try {
                        Pump(wait?41500:500);
                        Check(app.Watching&&!app.Showing&&!app.Covered,wait?"无客户端等待超过 40 秒，静默存活":"无客户端时静默待命");
                        if(wait){
                            Check(Native.Matches(Native.GetForegroundWindow()),"已有真实客户端位于前台");
                            app.AllowRealHost();Pump(2150);app.TraceState();
                            Check(app.FilmVisible,"长等待后识别前台真实 Codex 且放映窗在其上方");
                            app.Skip();Pump(600);
                            Check(app.Covered,"长等待后真实窗口恢复可穿透壁纸");
                            status=0;return;
                        }
                        mock=CreateHost(app);
                        for(int j=0;j<6;j++){Pump(310);app.TraceState();}
                        Check(app.Showing,"打开模拟窗口后自动放映");
                        var first=app.FilmWindow;
                        var pop=new Window{Title="暮港来信 · 短暂切换",Width=260,Height=100,ShowInTaskbar=false};
                        try {
                            pop.Show();pop.Activate();Pump(145);
                            Check(!app.Showing&&app.FilmWindow==first,"短暂切走时立刻隐藏片头");
                            mock.Activate();Pump(270);
                            Check(app.Showing&&app.FilmWindow==first,"返回原片头且不重新加载");
                        }finally{pop.Close();}
                        app.Skip();mock.Activate();
                        CheckPaper(app,"跳过片头后自动展示壁纸");
                        mock.WindowState=WindowState.Minimized;Pump(430);
                        Check(!app.Covered&&!app.Showing,"最小化隐藏");
                        mock.WindowState=WindowState.Normal;mock.Activate();Pump(970);
                        Check(app.Covered&&!app.Showing,"最小化恢复不重播");
                        mock.Hide();Pump(600);mock.Show();mock.Activate();Pump(1500);
                        Check(app.Showing,"隐藏到托盘再打开自动放映");
                        mock.Close();mock=null;Pump(5200);
                        Check(app.Watching&&!app.Showing&&!app.Covered,"片头中关闭宿主，超过旧退出阈值后仍在等待");
                        mock=CreateHost(app);Pump(1700);
                        Check(app.Showing,"关闭后重开再次自动放映");app.Skip();Pump(450);
                        CheckPaper(app,"重开后壁纸自动恢复");
                        status=0;
                    }catch(Exception ex){Console.Error.WriteLine(ex);}
                    finally{if(mock!=null)mock.Close();app.EndTest();}
                }));
                app.Run();
            }
            return status;
        }
        [STAThread] public static int Main(string[] args) {
            Console.OutputEncoding=System.Text.Encoding.UTF8;
            if(args.Length==1&&Array.IndexOf(new[]{"--layout","--preview-sheet","--resize","--cross"},args[0])>=0){
                try{return Screens(args[0]);}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            }
            if(Array.IndexOf(args,"--alpha-probe")>=0){
                var probe=new Overture(true,IntPtr.Zero);
                var handle=new WindowInteropHelper(probe).EnsureHandle();
                bool success=Native.FadeFilm(handle,128);
                uint color,mode;byte value;
                bool read=GetLayeredWindowAttributes(handle,out color,out value,out mode);
                Console.WriteLine("设置半透明 "+success+"，读取 "+read+"，不透明度 "+value);
                probe.Close();return success&&read&&value==128?0:1;
            }
            if(args.Length==3&&args[0]=="--trace")return TraceLayer(Int32.Parse(args[1]),Int32.Parse(args[2]));
            if(Array.IndexOf(args,"--status")>=0) {
                var client=Native.Find();
                var fg=Native.GetForegroundWindow();
                Native.Box b;
                Console.WriteLine("客户端句柄 {0}，可见 {1}，最小化 {2}，前台是客户端 {3}，尺寸有效 {4}，位置 {5}",
                    client,Native.Visible(client),Native.IsIconic(client),client!=IntPtr.Zero&&fg==client,Native.Bounds(client,out b),b);
                return 0;
            }
            if(Array.IndexOf(args,"--handoff-test")>=0){
                // 无窗口的短时测试进程，仅用于确认系统桌面是直接启动者。
                Thread.Sleep(45000);return 0;
            }
            if(Array.IndexOf(args,"--perf")>=0){
                try{return Performance();}catch(Exception e){Console.Error.WriteLine(e.GetType().FullName+" "+e.Message);return 1;}
            }
            if(Array.IndexOf(args,"--cycle")>=0){
                try{Simulation();return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            }
            if(Array.IndexOf(args,"--flow")>=0)return Flow(true);
            if(Array.IndexOf(args,"--fast")>=0)return Flow(false);
            if(args.Length==2&&(args[0]=="--playing"||args[0]=="--ready")){
                try{return Observe(Int32.Parse(args[1]),args[0]=="--playing");}
                catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
            }
            var application=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Window dummy=null,other=null;
            var overlay=new Glass();
            try {
                var live=Native.Find();
                Console.WriteLine("当前宿主句柄 "+live+"，进程 "+Native.Pid(live));
                if(Array.IndexOf(args,"--live")>=0) {
                    Check(live!=IntPtr.Zero && Native.Matches(live),"匹配本机 Codex 应用包、程序路径和窗口类型");
                    Check(live==Native.GetForegroundWindow(),"Codex 处于前台");
                    AssertVisible(overlay,live);
                    overlay.Attach(live,false);Check(!overlay.IsVisible,"关闭壁纸");
                    return 0;
                }
                dummy=new Window{Title="暮港来信 · 测试纸张",Width=650,Height=425,Background=Art.B("#101C30"),WindowStartupLocation=WindowStartupLocation.CenterScreen};
                dummy.Show();dummy.Activate();Pump(220);
                IntPtr h=new WindowInteropHelper(dummy).Handle;
                Check(!Native.Matches(h),"排除普通窗口");
                AssertVisible(overlay,h);
                dummy.Width=795;dummy.Height=535;dummy.Left-=34;dummy.Top+=15;Pump(140);
                AssertVisible(overlay,h);
                dummy.WindowState=WindowState.Minimized;Pump(140);overlay.Attach(h,true);
                Check(!overlay.IsVisible,"最小化隐藏");
                dummy.WindowState=WindowState.Normal;dummy.Activate();Pump(250);AssertVisible(overlay,h);
                other=new Window{Title="暮港来信 · 切换验证",Width=410,Height=315,Background=Art.B("#22413B")};
                other.Show();other.Activate();Pump(180);overlay.Attach(h,true);Check(!overlay.IsVisible,"另一个窗口在前台时隐藏");
                other.Close();other=null;dummy.Close();dummy=null;
                var intro=new Overture(true,IntPtr.Zero);
                intro.Show();Pump(380);intro.Finish();Pump(100);
                Check(!intro.IsVisible,"静音片头提前退出");
                return 0;
            } catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
            finally {
                if(dummy!=null)dummy.Close();if(other!=null)other.Close();
                overlay.Close();application.Shutdown();
            }
        }
    }
}
