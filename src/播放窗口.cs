using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;

namespace Leiden {
    static class Diary {
        public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
        public const string Movie="1214_暮港来信_60帧_v3.mp4";
        public static void Note(string line){
#if TEST
            Console.WriteLine(line);
#else
            try{
                var file=Path.Combine(Root,"1214_随窗诊断_v3.log");
                if(File.Exists(file)&&new FileInfo(file).Length>=512*1024)return;
                File.AppendAllText(file,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+"  "+line+Environment.NewLine);
            }catch(IOException){}catch(UnauthorizedAccessException){}
#endif
        }
    }
    // 媒体引擎直出子窗口，WPF 只负责小块控制栏。媒体销毁后再销毁窗口。
    sealed class ScreenHost:HwndHost {
        const string Library="LeidenCinema.dll";
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr CreateWindowEx(int ex,string cls,string name,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr inst,IntPtr other);
        [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr window);
        [DllImport(Library,CharSet=CharSet.Unicode,ExactSpelling=true)] [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32)]
        static extern int CinemaStart(IntPtr window,string uri,int muted,out IntPtr media);
        [DllImport(Library)]static extern int CinemaState(IntPtr media,out double position);
        [DllImport(Library)]static extern int CinemaSurface(IntPtr media);
        [DllImport(Library)]static extern int CinemaPresent(IntPtr media);
        [DllImport(Library)]static extern void CinemaStats(IntPtr media,out int frames,out int lost);
        [DllImport(Library)]static extern void CinemaMute(IntPtr media,int muted);
        [DllImport(Library)]static extern void CinemaStop(IntPtr media);
        IntPtr engine;
        public bool Surface {get;private set;}
        protected override HandleRef BuildWindowCore(HandleRef parent){
            return new HandleRef(this,CreateWindowEx(0,"STATIC","",0x50000004,0,0,1,1,parent.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero));
        }
        protected override void DestroyWindowCore(HandleRef hwnd){StopMovie();DestroyWindow(hwnd.Handle);}
        public int BeginMovie(string path,bool mute) {
            // Windows 本地文件直接交给媒体源解析器，避免中文路径二次转义。
            int result=CinemaStart(Handle,Path.GetFullPath(path),mute?1:0,out engine);
            if(result>=0)Surface=CinemaSurface(engine)!=0;
            return result;
        }
        public int Present(){return CinemaPresent(engine);}
        public int State(out double time){return CinemaState(engine,out time);}
        public void SetMute(bool on){if(engine!=IntPtr.Zero)CinemaMute(engine,on?1:0);}
        public int Drawn=-1,Lost=-1;
#if TEST
        public string Report(){
            if(engine==IntPtr.Zero)return "引擎已关闭";
            int frames,lost;CinemaStats(engine,out frames,out lost);
            return Surface?"已提交 "+frames+" 时间戳缺帧 "+lost:"已渲染 "+frames+" 丢帧 "+lost;
        }
#endif
        public void StopMovie(){
            if(engine==IntPtr.Zero)return;
            var p=engine;engine=IntPtr.Zero;
            CinemaStats(p,out Drawn,out Lost);CinemaStop(p);
        }
    }

    sealed partial class Overture {
        ScreenHost video;
        readonly DispatcherTimer mediaTimer=new DispatcherTimer(DispatcherPriority.Normal);
        readonly DispatcherTimer frameTimer=new DispatcherTimer(DispatcherPriority.Normal);
        readonly Stopwatch runtime=new Stopwatch();
        double lastAdvance,position;
        bool started,closed;
        readonly bool blendToClient;
        bool blendFailed;
        int blendSteps;
        byte lastAlpha=255;
        public static byte FilmAlpha(double position){
            // 最后约半秒直接露出主窗口，过渡跟随媒体时钟，首尾都缓动。
            double u=Math.Min(1,Math.Max(0,(position-14.48)/.45));
            return (byte)Math.Round(255*(1-u*u*(3-2*u)));
        }
        public int Rendered=-1,Dropped=-1;
#if TEST
        public bool SubmittedFrames {get;private set;}
#endif
        public double Watched {get{return position;}}
        public bool Completed;
        string mediaPath;
        void SetupScreen(){
            mediaPath=Path.Combine(Diary.Root,"assets",Diary.Movie);
#if TEST
            var folder=Path.GetFullPath(Path.Combine(Diary.Root,".."));
            mediaPath=Path.Combine(folder,"assets",Diary.Movie);
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--sample")>=0)mediaPath=Path.Combine(folder,"1214_暮港来信_开场预览_v1.mp4");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--fallback")>=0)mediaPath="";
#endif
            if(!File.Exists(mediaPath)||!File.Exists(Path.Combine(Diary.Root,"LeidenCinema.dll"))){
                Diary.Note("本地媒体组件不完整，使用实时绘制。");stage.Display(film);return;
            }
            video=new ScreenHost{Focusable=false};
            stage.Display(video);
        }
        void StartScreen(){
            if(closed||started||!IsVisible)return;
            started=true;runtime.Start();
            if(video!=null){
                try {
                    int hr=video.BeginMovie(mediaPath,Muted);
                    if(hr>=0){
                        if(video.Surface){
                            Diary.Note("使用独立视频表面，计数为提交帧数与时间戳缺帧。");
                            frameTimer.Tick+=PresentFrame;frameTimer.Interval=TimeSpan.FromMilliseconds(4);
                            frameTimer.Start();
                        }else Diary.Note("使用系统窗口播放器。");
                        mediaTimer.Tick+=PollFilm;mediaTimer.Interval=TimeSpan.FromMilliseconds(33);
                        mediaTimer.Start();return;
                    }
                    Diary.Note("播放器初始化失败 0x"+hr.ToString("X8"));
                } catch(Exception e){Diary.Note("系统播放模块未能加载 "+e.GetType().Name);}
            }
            StartFallback();
        }
        void PresentFrame(object sender,EventArgs args){
            if(closed||video==null)return;
            int result=video.Present();
            if(result>=0)return;
            Diary.Note("视频输出异常 0x"+result.ToString("X8"));
            StartFallback();
        }
        void StartFallback(){
            if(closed)return;
            CloseMovie();
#if TEST
            if(Checks.Measure&&Array.IndexOf(Environment.GetCommandLineArgs(),"--fallback")<0){
                Diary.Note("测试要求媒体引擎，不用回退结果替代。");Finish();return;
            }
#endif
            Art.Prepare();
            stage.Display(film);clock.Restart();PlaySound();CompositionTarget.Rendering+=Draw;
            Diary.Note("启用实时绘制后备。");
        }
        void PollFilm(object sender,EventArgs args){
            if(closed||video==null)return;
            double t;
            int status=video.State(out t);
            double now=runtime.Elapsed.TotalSeconds;
            if(t>position && !Double.IsInfinity(t)){position=t;lastAdvance=now;}
            if(blendToClient&&!blendFailed&&position>=14.32&&IsVisible){
                if(mediaTimer.Interval.TotalMilliseconds>12)mediaTimer.Interval=TimeSpan.FromMilliseconds(12);
                byte alpha=FilmAlpha(position);
                if(alpha<lastAlpha){
                    if(Native.FadeFilm(new WindowInteropHelper(this).Handle,alpha)){
                        lastAlpha=alpha;blendSteps++;
                    }else{
                        blendFailed=true;
                        Diary.Note("当前桌面不支持窗口淡出，保留视频原片尾。");
                    }
                }
            }
            DrawLayers(position);
            if(status==2){
                Completed=true;Finish();return;
            }
            if(position>=Art.Duration-.03&&now-lastAdvance>.18){Completed=true;Finish();return;}
            if(status<0||now-lastAdvance>3.0||now>Art.Duration+4){
                Diary.Note("播放异常 0x"+status.ToString("X8")+"，已播 "+position.ToString("F2")+" 秒。");
                if(position<1)StartFallback();else Finish("媒体播放异常");
            }
        }
        void CloseMovie(){
            frameTimer.Stop();frameTimer.Tick-=PresentFrame;
            mediaTimer.Stop();mediaTimer.Tick-=PollFilm;
            if(video==null)return;
            video.StopMovie();Rendered=video.Drawn;Dropped=video.Lost;
#if TEST
            SubmittedFrames=video.Surface;
#endif
            if(blendSteps>0)Diary.Note("片尾透明过渡 "+blendSteps+" 步，最终不透明度 "+lastAlpha+"/255。");
            Diary.Note(String.Format("片头{0}，进度 {1:F2} 秒，耗时 {2:F2} 秒，"+(video.Surface?"提交 {3}，时间戳缺帧 {4}。":"渲染 {3}，丢帧 {4}。"),
                Completed?"结束":"中止（"+stopReason+"）",position,runtime.Elapsed.TotalSeconds,Rendered,Dropped));
            video.Dispose();video=null;
        }
    }
}
