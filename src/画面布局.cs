using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;

namespace Leiden {
    // 画面单位来自原片 1600 × 900。布局不依赖显示器列表或某一档分辨率。
    static class Composition {
        public static Rect Picture(double w,double h){
            if(w<=0||h<=0)return Rect.Empty;
            // 优先铺满。保留横向中央 1120 单位，以及从上沿 15 到 855 的内容。
            double scale=Math.Min(Math.Max(w/Art.W,h/Art.H),Math.Min(w/1120,h/840));
            double width=Art.W*scale,height=Art.H*scale;
            double y=(h-height)*(height>h?.25:.5);
            return new Rect((w-width)/2,y,width,height);
        }
        public static bool Extended(Rect film,double w,double h){
            return film.Width<w-.01||film.Height<h-.01;
        }
        public static Rect Paper(double w,double h,double ratio){
            // 焦点为双眼中心。超宽窗口限制纵向放大，空余部分用左侧天空延伸。
            double iw=Math.Max(h*ratio,Math.Min(w*1.085,h*ratio*1.34));
            double ih=iw/ratio;
            double focus=.5+.311*Art.S(.44,1.54,w/h);
            double x=Math.Max(w-iw,Math.Min(0,w*focus-iw*.718));
            if(iw<w)x=w-iw;
            double y=Math.Min(0,Math.Max(h-ih,h*.278-ih*.271));
            return new Rect(x,y,iw,ih);
        }
    }

    // 延展区域只使用当前镜头自己的背景画。低分辨率柔焦图在需要时构建一次。
    sealed class SceneMat {
        readonly BitmapSource[] stills=new BitmapSource[3];
        readonly string[] keys={"gem","type","port"};
        BitmapSource Frame(int i){
            if(stills[i]!=null)return stills[i];
            BitmapImage img=new BitmapImage();
            using(var stream=Art.Open(keys[i])){
                img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=128;
                img.StreamSource=stream;img.EndInit();img.Freeze();
            }
            var visual=new DrawingVisual();
            using(var ctx=visual.RenderOpen())ctx.DrawImage(img,new Rect(-6,-3.375,108,60.75));
            visual.Effect=new BlurEffect{Radius=4,KernelType=KernelType.Gaussian};
            var soft=new RenderTargetBitmap(96,54,96,96,PixelFormats.Pbgra32);
            soft.Render(visual);soft.Freeze();stills[i]=soft;return soft;
        }
        public static double Shot(double t){return Art.S(2.89,3.32,t)+Art.S(6.95,7.38,t);}
        Brush Bleed(int i,Rect film){
            return new ImageBrush(Frame(i)){ViewportUnits=BrushMappingMode.Absolute,
                Viewport=film,TileMode=TileMode.FlipXY,Stretch=Stretch.Fill};
        }
        public void Paint(DrawingContext d,double w,double h,Rect film,double time){
            if(!Composition.Extended(film,w,h))return;
            var bounds=new Rect(0,0,w,h);
            d.PushClip(new RectangleGeometry(bounds));
            double shot=Shot(time);
            int lower=(int)shot;
            d.DrawRectangle(Bleed(lower,film),null,bounds);
            if(shot>lower&&lower<2){
                d.PushOpacity(shot-lower);d.DrawRectangle(Bleed(lower+1,film),null,bounds);d.Pop();
            }
            d.DrawRectangle(Art.B("#63051022"),null,bounds);
            // 让虚化边缘和中间画面之间有柔和的暗部过渡。
            bool wide=film.Width<w-.01;
            double gap=wide?film.X:film.Y;
            double edge=Math.Min(100,gap);
            if(edge>.5){
                if(wide){
                    d.DrawRectangle(Art.Wash("#00051123","#77051123",0),null,new Rect(gap-edge,0,edge,h));
                    d.DrawRectangle(Art.Wash("#77051123","#00051123",0),null,new Rect(film.Right,0,edge,h));
                }else{
                    d.DrawRectangle(Art.Wash("#00051123","#77051123",90),null,new Rect(0,gap-edge,w,edge));
                    d.DrawRectangle(Art.Wash("#77051123","#00051123",90),null,new Rect(0,film.Bottom,w,edge));
                }
            }
            if(gap>32){
                // 沿画幅两边放一组对称的信纸金饰，短边空间不足时自动省略。
                double unit=Math.Min(1.9,Math.Min(w,h)/940);
                double inset=Math.Min(gap*.45,36*unit);
                for(int i=0;i<2;i++){
                    double p=gap-inset;
                    double x=wide?(i==0?p:w-p):w*.5;
                    double y=wide?h*.5:(i==0?p:h-p);
                    d.PushTransform(new TranslateTransform(x,y));
                    if(wide)d.PushTransform(new RotateTransform(90));
                    d.PushTransform(new ScaleTransform(unit,unit));
                    Art.Ornament(d,0,0,165,Art.B("#BCFFE1A4"));
                    d.Pop();if(wide)d.Pop();d.Pop();
                }
            }
            d.Pop();
        }
    }

    // 原生视频子窗和实时绘制共用一套布局。超出放映窗的边缘由父窗口裁切。
    sealed class FilmStage:Panel {
        readonly SceneMat mat=new SceneMat();
        double time,shot=-1;
        public Rect PictureBounds {get;private set;}
        public void Display(UIElement item){
            Children.Clear();Children.Add(item);InvalidateMeasure();
        }
        public FilmStage(){ClipToBounds=true;Background=Art.B("#071221");}
        public void Advance(double seconds){
            time=seconds;
            if(!Composition.Extended(PictureBounds,ActualWidth,ActualHeight))return;
            double next=SceneMat.Shot(time);
            if(next==shot)return;
            shot=next;InvalidateVisual();
        }
        protected override Size MeasureOverride(Size available){
            if(Double.IsInfinity(available.Width)||Double.IsInfinity(available.Height))return new Size();
            if(Children.Count!=0)Children[0].Measure(available);
            return available;
        }
        protected override Size ArrangeOverride(Size size){
            if(size.Width<=0||size.Height<=0)return size;
            Rect frame=Composition.Picture(size.Width,size.Height);
            if(PictureBounds!=frame){PictureBounds=frame;InvalidateVisual();}
            if(Children.Count!=0)Children[0].Arrange(frame);
            return size;
        }
        protected override void OnRender(DrawingContext d){
            base.OnRender(d);
            if(ActualWidth>0&&ActualHeight>0)mat.Paint(d,ActualWidth,ActualHeight,Composition.Picture(ActualWidth,ActualHeight),time);
        }
    }
}
