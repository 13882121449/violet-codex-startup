using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Gdi=System.Drawing;

[assembly:AssemblyTitle("暮港来信 · Codex 随窗主题")]
[assembly:AssemblyDescription("登录后在托盘等待，在 Codex 打开时放映并显示壁纸。")]
[assembly:AssemblyVersion("3.0.0.0")]

namespace Leiden {
    sealed partial class Overture : Window {
        Film film=new Film();
        Stopwatch clock=new Stopwatch();
        SoundPlayer player;
        MemoryStream wave;
        public bool Muted {get{return film.Muted;}}
        public bool ReturnFocus=false;
        public Overture(bool mute,IntPtr host,bool follow=false) {
            film.Muted=mute;
            // 登录后长时间空闲，系统可能不允许后台进程获得键盘焦点。
            // 仅在开场时临时置顶，不改变宿主的任何窗口样式。
            Topmost=follow;blendToClient=follow&&host!=IntPtr.Zero;
            Title="暮港来信  ·  Codex";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            Background=Art.B("#071221");WindowStartupLocation=WindowStartupLocation.Manual;
            Content=stage;
            screenTarget=host;
            SourceInitialized+=delegate{
                filmHandle=new WindowInteropHelper(this).Handle;
                Native.AllowDisplayBounds(filmHandle);
                Native.Box area;
                if(host!=IntPtr.Zero&&Native.Display(host,out area))Native.Place(filmHandle,area);
                else{
                    var bounds=Forms.Screen.FromPoint(Forms.Cursor.Position).Bounds;
                    Native.Place(filmHandle,new Native.Box{L=bounds.Left,T=bounds.Top,R=bounds.Right,B=bounds.Bottom});
                }
            };
            SetupScreen();
            displayTimer.Interval=TimeSpan.FromMilliseconds(100);
            displayTimer.Tick+=delegate{SyncDisplay();};
            ContentRendered+=delegate{
                if(closed||!IsVisible)return;
                if(controls==null)controls=new ControlWindow(this,ToggleMute,delegate{Finish();});
                SyncDisplay();displayTimer.Start();StartScreen();
            };
            IsVisibleChanged+=delegate{
                if(!IsVisible){
                    displayTimer.Stop();
                    if(controls!=null&&controls.IsVisible)controls.Hide();
                }else if(started&&!closed){
                    SyncDisplay();displayTimer.Start();
                }
            };
            PreviewKeyDown+=delegate(object s,KeyEventArgs e) {
                if(e.Key==Key.Escape || e.Key==Key.Space || e.Key==Key.Enter){e.Handled=true;Finish();}
                else if(e.Key==Key.M && !e.IsRepeat){ToggleMute();e.Handled=true;}
            };
            Closed+=delegate{
                closed=true;displayTimer.Stop();controls=null;
                CloseMovie();CompositionTarget.Rendering-=Draw;clock.Stop();StopSound();Art.Release();
            };
        }
        readonly FilmStage stage=new FilmStage();
        readonly DispatcherTimer displayTimer=new DispatcherTimer(DispatcherPriority.Background);
        readonly IntPtr screenTarget;
        ControlWindow controls;
        IntPtr filmHandle;
        Native.Box lastScreen;
        double lastScale;
        public bool OwnsFocus(IntPtr h){
            return h!=IntPtr.Zero&&(h==filmHandle||(controls!=null&&h==controls.Handle));
        }
        // 主窗移到另一块屏幕、旋转或缩放变化时，重排同一播放器，不重启解码或音乐。
        void SyncDisplay(){
            if(closed||filmHandle==IntPtr.Zero||!IsVisible)return;
            Native.Box rect,screen;
            if(!Native.GetWindowRect(filmHandle,out rect))return;
            IntPtr target=screenTarget!=IntPtr.Zero&&Native.Visible(screenTarget)?screenTarget:filmHandle;
            bool automatic=true;
#if TEST
            automatic=!ManualArea&&Array.IndexOf(Environment.GetCommandLineArgs(),"--blend-proof")<0;
#endif
            if(automatic&&Native.Display(target,out screen)&&!rect.Equals(screen)){
                Native.Place(filmHandle,screen);
                if(!Native.GetWindowRect(filmHandle,out rect))return;
            }
            double scale=Native.Scale(filmHandle);
            if(!rect.Equals(lastScreen)||scale!=lastScale){
                lastScreen=rect;lastScale=scale;
                stage.InvalidateArrange();stage.InvalidateVisual();
                var view=Composition.Picture(rect.Width,rect.Height);
                Diary.Note("片头显示区域 "+rect.Width+"×"+rect.Height+"，缩放 "+(scale*100).ToString("F0")+"%，"+
                    (Composition.Extended(view,rect.Width,rect.Height)?"背景延展。":"等比铺满。"));
            }
            if(controls!=null)controls.Align(rect,scale);
        }
        void DrawLayers(double seconds){
            stage.Advance(seconds);
            if(controls!=null)controls.Draw(seconds,Muted);
        }
#if TEST
        internal bool ManualArea=false;
        internal Rect ViewForTest {get{return stage.PictureBounds;}}
        internal IntPtr BarForTest {get{return controls==null?IntPtr.Zero:controls.Handle;}}
        internal IntPtr VideoForTest {get{return video==null?IntPtr.Zero:video.Handle;}}
        internal string PlaybackForTest {get{return video==null?"使用实时绘制":video.Report();}}
#endif
        void Draw(object sender,EventArgs e){
            double t=clock.Elapsed.TotalSeconds;
            if(t>=Art.Duration){Completed=true;Finish();return;}
            if(t<=film.Time)return;
            film.Time=t;film.InvalidateVisual();DrawLayers(t);
        }
        string stopReason="窗口被关闭";
        public void Finish(string reason="主动跳过"){
            if(closed)return;
            ReturnFocus=IsActive;
            Stop(reason);
        }
        public void Stop(string reason){if(closed)return;stopReason=reason;Close();}
        void ToggleMute(){
            film.Muted=!film.Muted;
            if(video!=null){video.SetMute(Muted);DrawLayers(position);return;}
            StopSound();PlaySound();
        }
        void StopSound(){
            if(player!=null){player.Stop();player.Dispose();player=null;}
            if(wave!=null){wave.Dispose();wave=null;}
        }
        void PlaySound(){
            if(Muted||!clock.IsRunning)return;
            try {
                using(Stream data=Art.Open("score")){
                    int offset=(int)(clock.Elapsed.TotalSeconds*44100)*4;
                    if(offset>data.Length-256)return;
                    // 静音后重新打开声音时，从当前帧对应的采样点开始播。
                    wave=new MemoryStream();byte[] header=new byte[44];
                    if(data.Read(header,0,44)!=44)return;
                    data.Position=44+offset;int count=(int)(data.Length-data.Position);
                    Buffer.BlockCopy(BitConverter.GetBytes(count+36),0,header,4,4);
                    Buffer.BlockCopy(BitConverter.GetBytes(count),0,header,40,4);
                    wave.Write(header,0,44);data.CopyTo(wave);wave.Position=0;
                    player=new SoundPlayer(wave);player.Load();player.Play();
                }
            } catch(Exception){StopSound();film.Muted=true;}
        }
    }

    sealed class InkMenu : Forms.ToolStripProfessionalRenderer {
        public InkMenu(){RoundedEdges=false;}
        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e) {
            e.Graphics.Clear(Gdi.Color.FromArgb(16,28,48));
        }
        protected override void OnRenderImageMargin(Forms.ToolStripRenderEventArgs e){}
        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e) {
            using(var fill=new Gdi.SolidBrush(e.Item.Selected?Gdi.Color.FromArgb(38,75,85):Gdi.Color.FromArgb(16,28,48)))
                e.Graphics.FillRectangle(fill,new Gdi.Rectangle(Gdi.Point.Empty,e.Item.Size));
        }
        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e){
            using(var pen=new Gdi.Pen(Gdi.Color.FromArgb(77,85,99)))e.Graphics.DrawLine(pen,12,2,e.Item.Width-12,2);
        }
        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e){
            using(var pen=new Gdi.Pen(Gdi.Color.FromArgb(162,137,100)))e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
    }

    sealed partial class PostOffice : Application {
        readonly Forms.NotifyIcon tray=new Forms.NotifyIcon();
        readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
        readonly DispatcherTimer tick=new DispatcherTimer(DispatcherPriority.Background);
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly OpeningCycle cycle=new OpeningCycle();
        readonly FocusGap focusGap=new FocusGap();
        readonly string pref=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"1214_暮港偏好_v1.ini");
        readonly EventWaitHandle wake;
        Forms.ToolStripMenuItem display,sound,lines,opening;
        readonly Forms.ToolStripMenuItem[] levels=new Forms.ToolStripMenuItem[3];
        Glass glass;
        Overture intro;
        bool enabled=true,mute=false,autoplay=true,exiting=false;
        bool preview;
        IntPtr ignored=IntPtr.Zero;
        long retryAt;
        Gdi.Icon icon;
        string exitReason="未收到托盘退出指令";
        bool layerChecked,paperPrepared;

        public PostOffice(EventWaitHandle pulse,bool previewOnly) {
            wake=pulse;preview=previewOnly;ShutdownMode=ShutdownMode.OnExplicitShutdown;
            DispatcherUnhandledException+=delegate(object sender,DispatcherUnhandledExceptionEventArgs ev) {
                ev.Handled=true;if(!exiting){Diary.Note("主题异常 "+ev.Exception.GetType().Name);Quit("界面异常");MessageBox.Show("壁纸已关闭，Codex 不受影响。\n"+ev.Exception.Message,"暮港来信");}
            };
        }
        void LoadSettings(){
            try {
                if(!File.Exists(pref))return;
                foreach(var v in File.ReadAllLines(pref,Encoding.UTF8)){
                    if(v=="静音=是")mute=true;
                    if(v=="片头=否")autoplay=false;
                    if(v=="角花=否")glass.Paper.Border=false;
                    if(v=="浓度=0")glass.Paper.Level=0;
                    if(v=="浓度=2")glass.Paper.Level=2;
                }
            } catch(IOException){} catch(UnauthorizedAccessException){}
        }
        void SaveSettings(){
            if(preview)return;
            try{
                File.WriteAllLines(pref,new string[]{"静音="+(mute?"是":"否"),"片头="+(autoplay?"是":"否"),
                    "角花="+(glass.Paper.Border?"是":"否"),"浓度="+glass.Paper.Level},Encoding.UTF8);
            }catch(Exception){Hint("设置仅本次有效，未能保存到启动器目录。");}
        }
        Forms.ToolStripMenuItem Item(string label,Action action) {
            var item=new Forms.ToolStripMenuItem(label);
            item.Padding=new Forms.Padding(8,5,10,5);
            item.Click+=delegate{action();};
            menu.Items.Add(item);return item;
        }
        void Hint(string text) {
            tray.BalloonTipTitle="暮港来信";tray.BalloonTipText=text;tray.ShowBalloonTip(3000);
        }
        void CopyTheme() {
            try {
                using(var reader=new StreamReader(Art.Open("theme"),Encoding.UTF8))Clipboard.SetText(reader.ReadToEnd().Trim());
                Hint("已复制主题。到 Codex 设置的「外观」页导入深色主题。");
            }catch(Exception){Hint("剪贴板正忙，可以稍后再试。");}
        }
        void BuildMenu(){
            icon=Gdi.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray.Icon=icon;tray.Text="暮港来信 · 自动跟随 Codex，单击显隐，右键设置";
            menu.Renderer=new InkMenu();menu.ShowImageMargin=false;menu.ShowCheckMargin=false;
            menu.Font=new Gdi.Font("Microsoft YaHei UI",10);menu.ForeColor=Gdi.Color.FromArgb(248,237,219);
            var title=Item("暮港来信    ·    VIOLET",delegate{});
            title.ForeColor=Gdi.Color.FromArgb(244,201,139);
            menu.Items.Add(new Forms.ToolStripSeparator());
            display=Item("",Toggle);
            for(int i=0;i<3;i++) {
                int n=i;
                levels[i]=Item("",delegate{glass.Paper.Level=n;enabled=true;glass.Paper.InvalidateVisual();SaveSettings();});
            }
            lines=Item("",delegate{glass.Paper.Border=!glass.Paper.Border;glass.Paper.InvalidateVisual();SaveSettings();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            Item("复制 Codex 深色主题",CopyTheme);
            Item("重播开场",delegate{if(intro==null)ShowFilm();});
            sound=Item("",delegate{mute=!mute;SaveSettings();});
            opening=Item("",delegate{autoplay=!autoplay;SaveSettings();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            Item("退出本次主题",delegate{Quit("托盘菜单退出");});
            tray.ContextMenuStrip=menu;
            menu.Opening+=delegate{
                display.Text=enabled?"隐藏壁纸":"显示壁纸";
                string[] desc={"轻墨   ·   专注阅读","暮色   ·   日常","浓彩   ·   看画"};
                for(int i=0;i<3;i++){
                    bool on=glass.Paper.Level==i;
                    levels[i].Text=(on?"◆   ":"      ")+desc[i];
                    levels[i].ForeColor=on?Gdi.Color.FromArgb(124,227,192):menu.ForeColor;
                }
                lines.Text=glass.Paper.Border?"关闭信纸角花":"打开信纸角花";
                sound.Text=mute?"下次开场开启声音":"下次开场静音";
                opening.Text=autoplay?"关闭自动开场":"开启自动开场";
                sound.Enabled=intro==null;
            };
            tray.MouseClick+=delegate(object s,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Toggle();};
            tray.Visible=true;
        }
        void Toggle(){enabled=!enabled;if(!enabled)glass.Vanish();}
        protected override void OnStartup(StartupEventArgs e) {
            base.OnStartup(e);
            bool appEvent=Array.IndexOf(e.Args,"--app-start")>=0;
            Diary.Note(preview?"预览启动。":appEvent?"Windows 检测到 Codex 启动，已恢复随窗主题。":"随窗主题开始待命。");
            SessionEnding+=delegate(object sender,SessionEndingCancelEventArgs a){
                exitReason="Windows 会话结束 "+a.ReasonSessionEnding;
            };
            Exit+=delegate{Diary.Note("主题进程结束，"+exitReason+"。");};
            glass=new Glass();LoadSettings();
            if(preview){ShowFilm();return;}
            BuildMenu();
            tick.Tick+=Update;
            tick.Interval=TimeSpan.FromMilliseconds(80);tick.Start();
        }
        bool following;
        void ShowFilm(bool follow=false){
            Diary.Note(follow?"识别到客户端打开，开始放映。":"手动播放。");
            following=follow;
            paperPrepared=false;
            focusGap.Expired(false,0);
            glass.Vanish();
            var target=cycle.Window;
            var process=cycle.Process;
            intro=new Overture(mute,target,follow);
            intro.Closed+=delegate{
                bool focus=intro.ReturnFocus;
                if(intro.Muted!=mute){mute=intro.Muted;SaveSettings();}
                intro=null;
                if(exiting)return;
                if(preview){Quit("预览结束");return;}
                // 片头结束前若用户已关闭客户端，不重新打开它。
                if(focus&&Native.StillOpen(target,process)&&Native.Visible(target))Native.Activate(target);
                tick.Interval=TimeSpan.FromMilliseconds(35);
            };
            if(follow&&Native.GetForegroundWindow()!=target){cycle.Retry();intro.Stop("开始前焦点改变，稍后重试");return;}
            intro.Show();
            if(!follow)intro.Activate();
        }
        // 只对切到前台的候选窗做身份检查。空闲时不遍历进程或读取窗口内容。
        bool Candidate(IntPtr fg,long now,bool alive){
            if(fg==IntPtr.Zero)return false;
#if TEST
            if(simulating)return fg==sample&&Native.Visible(fg);
#endif
            if(alive&&fg==cycle.Window)return Native.Visible(fg);
            if(fg==ignored&&now<retryAt)return false;
            if(!Native.Matches(fg)){
                ignored=fg;retryAt=now+2000;return false;
            }
            ignored=IntPtr.Zero;
            return Native.Visible(fg);
        }
        void Update(object sender,EventArgs args) {
            long now=clock.ElapsedMilliseconds;
            bool alive=Native.StillOpen(cycle.Window,cycle.Process);
            if(!alive&&cycle.Window!=IntPtr.Zero)Diary.Note("原窗口关闭，继续等待。");
            IntPtr fg=Native.GetForegroundWindow();
            if(intro!=null){
                tick.Interval=TimeSpan.FromMilliseconds(55);
                if(cycle.Window!=IntPtr.Zero && (!alive || !Native.Visible(cycle.Window))){
                    glass.Vanish();
                    intro.Stop(alive?"客户端最小化或不可见":"客户端已关闭");cycle.Observe(alive,IntPtr.Zero,0,now);
                }else if(following){
                    IntPtr filmWindow=new WindowInteropHelper(intro).Handle;
                    bool away=fg!=cycle.Window&&!intro.OwnsFocus(fg);
                    if(away)glass.Vanish();
                    if(focusGap.Expired(away,now)){
                        intro.Stop("已切换前台窗口");
                    }else if(away&&intro.IsVisible){
                        intro.Hide();
                    }else if(!away&&!intro.IsVisible){
                        // 不抢夺焦点，继续放映原进度。
                        intro.ShowActivated=false;intro.Show();
                    }else if(!away&&enabled&&intro.Watched>=13.3){
                        glass.Attach(cycle.Window,true,filmWindow);
                        if(!paperPrepared&&glass.IsVisible&&Native.InFrontOf(filmWindow,glass.Handle)&&
                            Native.InFrontOf(glass.Handle,cycle.Window)&&Native.IsPassthrough(glass.Handle)){
                            paperPrepared=true;
                            Diary.Note("已在片头和主窗之间铺好壁纸，媒体进度 "+intro.Watched.ToString("F2")+" 秒。");
                        }
                    }
                }
                return;
            }
            if(wake.WaitOne(0)){
                enabled=true;
                IntPtr existing=Native.Find();
                if(existing!=IntPtr.Zero)Native.Activate(existing);
                else try{Native.Launch();}catch(Exception ex){Hint("无法打开客户端。"+ex.Message);}
                return;
            }
            Native.Box box;
            bool match=Candidate(fg,now,alive) && Native.Bounds(fg,out box);
            bool start=cycle.Observe(alive,match?fg:IntPtr.Zero,match?Native.Pid(fg):0,now);
            if(start){
                layerChecked=false;
                enabled=true;
                if(autoplay){
                    if(Native.GetForegroundWindow()!=fg){cycle.Retry();glass.Vanish();return;}
                    ShowFilm(true);return;
                }
            }
            glass.Attach(cycle.Window,enabled&&cycle.Ready);
            Native.Box actual,client;
            if(!layerChecked&&glass.IsVisible&&Native.IsPassthrough(glass.Handle)&&
                Native.InFrontOf(glass.Handle,cycle.Window)&&Native.Bounds(cycle.Window,out client)&&
                Native.GetWindowRect(glass.Handle,out actual)&&client.Equals(actual)){
                layerChecked=true;
                Diary.Note("本次打开已显示鼠标穿透壁纸，客户区 "+actual.Width+"×"+actual.Height+"。");
            }
            tick.Interval=TimeSpan.FromMilliseconds(match?50:alive?160:280);
        }
        void Quit(string reason){
            if(exiting)return;
            exiting=true;exitReason=reason;tick.Stop();
            if(intro!=null)intro.Stop("主题退出");
            if(glass!=null)glass.Close();
            tray.Visible=false;tray.Dispose();menu.Dispose();if(icon!=null)icon.Dispose();
            Shutdown();
        }
        // 来自 Windows 的通知只能等待已启动的客户端，不能反过来再启动一次客户端。
        internal static bool PassiveStart(string[] args) {
            return Array.IndexOf(args,"--app-start")>=0||Array.IndexOf(args,"--watch")>=0;
        }
        [STAThread] public static void Main(string[] args) {
            bool preview=Array.IndexOf(args,"--preview")>=0;
            bool watch=PassiveStart(args);
            bool first;
            using(var one=new Mutex(true,preview?null:@"Local\Leiden.Codex.20261214",out first))
            using(var pulse=new EventWaitHandle(false,EventResetMode.AutoReset,preview?null:@"Local\Leiden.Codex.Wake.20261214")){
                if(!first){if(!watch)pulse.Set();return;}
                if(!watch&&!preview)pulse.Set();
                try{new PostOffice(pulse,preview).Run();}
                catch(Exception ex){MessageBox.Show(ex.Message,"暮港来信 · 启动失败");}
                finally{one.ReleaseMutex();}
            }
        }
    }
}
