using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Leiden {
    static class Proof {
        public static RenderTargetBitmap Render(int w,int h,Action<DrawingContext> paint) {
            var view=new DrawingVisual();
            using(var d=view.RenderOpen()){paint(d);}
            var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            image.Render(view); image.Freeze();return image;
        }
        static void Save(string name,BitmapSource bitmap) {
            var enc=new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create(name))enc.Save(file);
        }
        public static void Frames(string root) {
            Directory.CreateDirectory(root); Art.Prepare();
            foreach(double sec in new double[]{1.33,4.1,6.91,7.87,8.49,9.18,10.25,12.98}){
                double t=sec;
                Save(Path.Combine(root,"1214_镜头"+t.ToString("F2",CultureInfo.InvariantCulture)+"_v1.png"),
                    Render(1600,900,delegate(DrawingContext d){ Art.Timeline(d,t,true,false); }));
            }
            var paper=Art.Load("wall");
            foreach(int w in new int[]{600,1440,2160}) {
                Save(Path.Combine(root,"1214_壁纸合成"+w+"_v1.png"),Render(w,900,delegate(DrawingContext d){
                    d.DrawRectangle(Art.B("#101C30"),null,new Rect(0,0,w,900));Art.Paper(d,paper,w,900,1,true);
                }));
            }
        }
        // 将和启动器同一套绘制逻辑输出给编码器，成片不包含快捷键提示。
        public static void StreamMovie(){
            const int w=1600,h=900,fps=60;
            byte[] buf=new byte[w*h*4];
            using(var output=Console.OpenStandardOutput()) {
                for(int f=0;f<fps*Art.Duration;f++) {
                    var bmp=Render(w,h,delegate(DrawingContext d){Art.Timeline(d,(double)f/fps,false,false);});
                    bmp.CopyPixels(buf,w*4,0);output.Write(buf,0,buf.Length);
                    if(f%40==0){GC.Collect();Console.Error.WriteLine("帧 {0} / 900",f);}
                }
            }
        }
#if PROOF
        [STAThread] public static int Main(string[] a) {
            if(a.Length==1 && a[0]=="--movie")StreamMovie();else Frames(a[0]); return 0;
        }
#endif
    }
}
