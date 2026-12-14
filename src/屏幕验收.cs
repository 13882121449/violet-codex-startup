using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using Forms=System.Windows.Forms;
using System.Diagnostics;

namespace Leiden {
    static partial class Checks {
        static int Screens(string mode){
            if(mode=="--layout"){CheckLayout();return 0;}
            if(mode=="--preview-sheet"){Sheet();return 0;}
            return CheckScreens(mode=="--cross");
        }
        static void CheckLayout(){
            int[,] sizes={{640,480},{800,600},{1024,768},{1280,1024},{1280,720},{1366,768},
                {1440,900},{1600,900},{1920,1080},{1920,1200},{2160,1440},{2256,1504},{2560,1440},
                {2560,1600},{2880,1800},{3840,2160},{4096,2160},{5120,2880},{7680,4320},
                {2560,1080},{3440,1440},{3840,1600},{5120,1440},{7680,2160},{1080,1920},
                {1200,1920},{1440,2560},{2160,3840},{1080,1080},{360,800},{768,1366},{1537,861}};
            int n=0;
            for(int i=0;i<sizes.GetLength(0);i++){
                double w=sizes[i,0],h=sizes[i,1];
                foreach(double dpi in new[]{1,1.25,1.5,1.75,2,2.5,3}){
                    ValidateGeometry(w,h,dpi);n++;
                }
            }
            Check(n==224,n+" 组分辨率与缩放，片头比例、文字范围、壁纸焦点、进度条和按钮位置");
            int count=0;
            for(int w=360;w<=8000;w+=71)for(int h=280;h<=4600;h+=83){
                ValidateGeometry(w,h,1.5);count++;
            }
            Check(count>5000,count+" 组任意尺寸覆盖与边界检查");
        }
        static void ValidateGeometry(double w,double h,double dpi){
            Rect f=Composition.Picture(w/dpi,h/dpi);
            double k=f.Width/1600;
            double x=f.X,y=f.Y;
            bool full=f.Width>=w/dpi-.001&&f.Height>=h/dpi-.001;
            bool standard=w/h>=1.25&&w/h<=1.90476;
            var paper=Composition.Paper(w,h,1672.0/941);
            double faceX=paper.X+paper.Width*.718,faceY=paper.Y+paper.Height*.271;
            var bar=ControlLayout.Fit(w/dpi,Math.Max(1,Math.Round(56*Math.Min(dpi,Math.Min(w/190,h/210))))/dpi);
            if(Math.Abs(f.Width/f.Height-16.0/9)>1e-6||(!full&&standard)||
                (f.Width<w/dpi-.001&&f.Height<h/dpi-.001)||
                x+k*240<-.001||x+k*1360>w/dpi+.001||y+k*15<-.001||y+k*855>h/dpi+.001||
                faceX<0||faceX>w||faceY<0||faceY>h||paper.Right<w-.001||paper.Bottom<h-.001||
                bar.Sound.Left<0||bar.Sound.Right>=bar.Skip.Left||bar.Skip.Right>w/dpi+.001||
                bar.Track.Left<bar.Sound.Right||bar.Track.Right>bar.Skip.Left)
                    throw new InvalidOperationException("布局越界 "+w+"×"+h+"，缩放 "+dpi+"，原片 "+f);
        }
        static int CheckScreens(bool cross){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var screens=Forms.Screen.AllScreens;
            var host=new Window{Width=400,Height=320,Title="暮港来信 · 测试宿主",ShowActivated=false,
                ShowInTaskbar=false,WindowStyle=WindowStyle.None,Background=Art.B("#0F1F33")};
            Overture movie=null;
            try{
                IntPtr parent=IntPtr.Zero;
                if(cross){
                    Check(screens.Length>=2,"已连接至少两块显示器");
                    host.Show();parent=new WindowInteropHelper(host).Handle;Pump(100);
                }
                movie=new Overture(true,parent,cross){ShowActivated=false,ShowInTaskbar=false,ManualArea=!cross};
                if(!cross)movie.SourceInitialized+=delegate{
                    Native.Place(new WindowInteropHelper(movie).Handle,new Native.Box{L=-17000,T=-17000,R=-15400,B=-16100});
                };
                movie.Show();Pump(1500);
                var handle=new WindowInteropHelper(movie).Handle;
                var media=movie.VideoForTest;
                var bar=movie.BarForTest;
                Check(media!=IntPtr.Zero&&bar!=IntPtr.Zero,"媒体与浮层均已创建");
                int[,] sizes={{1920,1080},{2560,1600},{1366,768},{1440,1080},{3440,1440},{1080,1920},{1024,1024},{3840,2160},{5120,1440},{800,600}};
                double before=movie.Watched;
                Console.WriteLine("切换前 "+movie.PlaybackForTest);
                for(int i=0;i<(cross?screens.Length+1:sizes.GetLength(0));i++){
                    Native.Box expected;
                    if(cross){
                        var target=screens[i%screens.Length].Bounds;
                        Native.Place(parent,new Native.Box{L=target.Left+12,T=target.Top+12,R=target.Left+445,B=target.Top+355});
                        Pump(180);
                        if(!Native.Display(parent,out expected)||expected.L!=target.Left||expected.T!=target.Top)
                            throw new InvalidOperationException("测试宿主没有进入目标屏幕");
                    }else{
                        expected=new Native.Box{L=-17000,T=-17000,R=-17000+sizes[i,0],B=-17000+sizes[i,1]};
                        Native.Place(handle,expected);
                    }
                    Pump(cross?1340:460);
                    Native.Box outer,child,strip;
                    Native.GetWindowRect(handle,out outer);Native.GetWindowRect(media,out child);Native.GetWindowRect(bar,out strip);
                    var targetFrame=Composition.Picture(expected.Width,expected.Height);
                    double error=Math.Max(Math.Abs(child.Width-targetFrame.Width),Math.Abs(child.Height-targetFrame.Height));
                    Console.WriteLine(movie.PlaybackForTest+"，视频子窗可见 "+Native.IsWindowVisible(media)+"，宿主上方 "+Native.InFrontOf(handle,parent));
                    error=Math.Max(error,Math.Max(Math.Abs(child.L-outer.L-targetFrame.Left),Math.Abs(child.T-outer.T-targetFrame.Top)));
                    Console.WriteLine("预期 "+expected+" 主窗 "+outer+" 视频 "+child+" 浮层 "+strip+"，缩放 "+Native.Scale(handle)+"，进度 "+movie.Watched.ToString("F2")+"，内容 "+movie.ActualWidth+"×"+movie.ActualHeight);
                    if(!outer.Equals(expected)||error>2||Math.Abs(strip.L-outer.L)>1||Math.Abs(strip.R-outer.R)>1||
                       strip.B>outer.B||strip.T<outer.T||strip.Height<12||!Native.Visible(bar)||!Native.InFrontOf(bar,handle)||
                       movie.VideoForTest!=media||movie.BarForTest!=bar||movie.Watched<before)
                         throw new InvalidOperationException("真实布局或播放连续性未通过，最大偏差 "+error);
                    before=movie.Watched;
                }
                Check(movie.Watched>1,"媒体时钟持续前进，播放器未重建");
                Console.WriteLine("隐藏前 "+movie.PlaybackForTest);
                movie.Hide();Pump(90);Check(!Native.IsWindowVisible(bar),"隐藏时浮层同步收起");
                movie.Show();Pump(380);Check(Native.IsWindowVisible(bar)&&movie.VideoForTest==media,"恢复时浮层跟随原播放器");
                movie.Finish();Pump(100);
                Check(!Native.IsWindow(bar),"退出后浮层释放");
                if(cross)Check(movie.Rendered>movie.Dropped&&movie.Rendered>30,"跨屏时媒体实际输出画面");
                return 0;
            }finally{
                if(movie!=null&&movie.IsVisible)movie.Close();
                if(host.IsVisible)host.Close();app.Shutdown();
            }
        }
        static void Sheet(){
            Art.Prepare();
            var mat=new SceneMat();
            var wall=Art.Load("wall");
            var sheet=Proof.Render(1800,1340,delegate(DrawingContext d){
                d.DrawRectangle(Art.B("#091423"),null,new Rect(0,0,1800,1340));
                Art.Text(d,"暮港来信   /   多屏构图校验","Microsoft YaHei UI",28,40,43,"#FFE1AD",false);
                Art.Text(d,"原片等比缩放     ·     保护文字范围     ·     控件独立浮层","Microsoft YaHei UI",16,1204,43,"#C3D1DC",false);
                Tile(d,mat,wall,40,90,768,432,1920,1080,1,1.5,"16 ∶ 9    ·    1920 × 1080");
                Tile(d,mat,wall,832,90,691,432,2560,1600,1.5,5.8,"16 ∶ 10    ·    2560 × 1600");
                Tile(d,mat,wall,1547,90,213,379,1080,1920,1.5,12.9,"竖屏    ·    9 ∶ 16");
                Tile(d,mat,wall,40,584,928,388,3440,1440,1.25,12.9,"超宽屏    ·    3440 × 1440");
                Tile(d,mat,wall,992,584,517,388,1024,768,1,8.1,"4 ∶ 3    ·    1024 × 768");
                Tile(d,mat,wall,1533,584,227,388,900,1538,1,-1,"竖窗壁纸");
                Tile(d,mat,wall,40,1034,848,238,5120,1440,1.5,8.7,"32 ∶ 9    ·    5120 × 1440");
                Tile(d,mat,wall,912,1034,848,238,5120,1440,1.5,-1,"超宽壁纸    ·    5120 × 1440");
            });
            string file=Path.Combine(Diary.Root,"1214_多屏构图校验_v4.png");
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(sheet));
            using(var output=File.Create(file))enc.Save(output);Console.WriteLine(file);
        }
        static void Tile(DrawingContext d,SceneMat mat,BitmapSource wall,int x,int y,int width,int height,int w,int h,double dpi,double sec,string label){
            d.PushTransform(new TranslateTransform(x,y));
            d.PushClip(new RectangleGeometry(new Rect(0,0,width,height)));
            d.PushTransform(new ScaleTransform((double)width/w,(double)height/h));
            if(sec<0){
                d.DrawRectangle(Art.B("#102036"),null,new Rect(0,0,w,h));
                Art.Paper(d,wall,w,h,2,true);
            }else{
                var f=Composition.Picture(w,h);
                mat.Paint(d,w,h,f,sec);
                d.PushTransform(new TranslateTransform(f.X,f.Y));
                d.PushTransform(new ScaleTransform(f.Width/1600,f.Height/900));
                Art.Timeline(d,sec,false,false);d.Pop();d.Pop();
                d.PushTransform(new TranslateTransform(0,h-Math.Min(24*dpi,h*.017)-56*dpi));
                d.PushTransform(new ScaleTransform(dpi,dpi));
                FilmControls.Paint(d,w/dpi,56,sec/15,false,0);d.Pop();d.Pop();
            }
            d.Pop();d.Pop();
            Art.Text(d,label,"Microsoft YaHei UI",17,0,height+23,"#D5DFEC",false);
            d.Pop();
        }
    }
}
