using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Leiden {
    // 资源在编译时嵌入。桌面壁纸只交给独立的静态图层，开场用另三张场景画。
    static partial class Art {
        public const double W=1600, H=900, Duration=15;
        public static readonly Rect Frame=new Rect(0,0,W,H);
        public static Stream Open(string name) {
            Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if(s==null)throw new InvalidDataException("缺少资源 "+name);
            return s;
        }
        public static BitmapSource Load(string key) {
            using(Stream s=Open(key)) {
                var b=new BitmapImage();
                b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad; b.StreamSource=s; b.EndInit();
                b.Freeze(); return b;
            }
        }
        public static Color C(string hex) {return (Color)ColorConverter.ConvertFromString(hex);}
        static readonly Dictionary<string,Brush> inks=new Dictionary<string,Brush>();
        public static Brush B(string hex) {
            Brush b;
            if(!inks.TryGetValue(hex,out b)) {
                b=new SolidColorBrush(C(hex));b.Freeze();inks.Add(hex,b);
            }
            return b;
        }
        public static LinearGradientBrush Wash(string a,string b,double degrees) {
            var brush=new LinearGradientBrush(C(a),C(b),degrees);brush.Freeze();return brush;
        }
        public static RadialGradientBrush Light(string c) {
            Color start=C(c),end=start;end.A=0;
            var b=new RadialGradientBrush(start,end);b.Freeze();return b;
        }
        public static double Clip(double v) {return Math.Max(0,Math.Min(1,v));}
        public static double S(double a,double b,double t) {double u=Clip((t-a)/(b-a));return u*u*(3-2*u);}
        public static void Line(DrawingContext d,Brush b,double n,double x,double y,double x2,double y2) {
            d.DrawLine(new Pen(b,n),new Point(x,y),new Point(x2,y2));
        }
        public static void Shape(DrawingContext d,Brush b,Pen pen,params Point[] pts) {
            var g=new StreamGeometry();
            using(var s=g.Open()) {
                s.BeginFigure(pts[0],true,true);
                for(int i=1;i<pts.Length;i++)s.LineTo(pts[i],true,false);
            }
            g.Freeze();d.DrawGeometry(b,pen,g);
        }
        static Dictionary<string,FormattedText> words=new Dictionary<string,FormattedText>();
        public static void Text(DrawingContext d,string value,string family,double size,double x,double y,string color,bool centered) {
            if(String.IsNullOrEmpty(value))return;
            string key=value+"|"+family+"|"+size+"|"+color;
            FormattedText ft;
            if(!words.TryGetValue(key,out ft)) {
                ft=new FormattedText(value,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                    new Typeface(family),size,B(color),1.0);
                if(words.Count<160)words.Add(key,ft);
            }
            d.DrawText(ft,new Point(x-(centered?ft.Width*.5:0),y-ft.Height*.5));
        }
        public static void Ornament(DrawingContext d,double x,double y,double w,Brush ink) {
            d.PushTransform(new TranslateTransform(x,y));
            for(int i=-1;i<=1;i+=2) {
                d.PushTransform(new ScaleTransform(i,1));
                Line(d,ink,1,15,0,w,0);
                Shape(d,ink,null,new Point(9,0),new Point(32,-2.1),new Point(59,0),new Point(32,2.1));
                Shape(d,ink,null,new Point(w-3,0),new Point(w,3),new Point(w+3,0),new Point(w,-3));
                d.Pop();
            }
            Shape(d,null,new Pen(ink,1.3),new Point(-8,0),new Point(0,-6),new Point(8,0),new Point(0,6));
            d.DrawEllipse(ink,null,new Point(),2.2,2.2);d.Pop();
        }

        // 根据窗口比例重新构图，让眼睛靠右，聊天文字和输入框区域减少叠色。
        public static void Paper(DrawingContext d,BitmapSource image,double w,double h,int level,bool ornament) {
            double ratio=(double)image.PixelWidth/image.PixelHeight;
            Rect photo=Composition.Paper(w,h,ratio);
            var mask=new LinearGradientBrush();mask.StartPoint=new Point(0,0);mask.EndPoint=new Point(1,0);
            mask.MappingMode=BrushMappingMode.Absolute;mask.EndPoint=new Point(w,0);
            double power=new double[]{.57,1,1.42}[level];
            double[] at={0,.16,.30,.51,.65,.774,.89,1};
            double[] cover={.20,.135,.082,.072,.112,.245,.277,.236};
            for(int i=0;i<at.Length;i++)mask.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(cover[i]*power*255),255,255,255),at[i]));
            var heightMask=new LinearGradientBrush();heightMask.StartPoint=new Point(0,0);heightMask.EndPoint=new Point(0,1);
            heightMask.MappingMode=BrushMappingMode.Absolute;heightMask.EndPoint=new Point(0,h);
            foreach(double v in new double[]{0,.08,.18,.50,.69,.85,1}) {
                double f=(v==0?.49:v==.08?.8:v==.85?.58:v==1?.76:1);
                heightMask.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255*f),255,255,255),v));
            }
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h),7,7));
            d.PushOpacityMask(mask);d.PushOpacityMask(heightMask);
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            if(photo.X>0){
                // 超宽窗口只延伸画作左侧的天空与港口，不重复人物。
                double strip=Math.Min(photo.X,photo.Width*.28);
                var sky=new ImageBrush(image){
                    Viewbox=new Rect(0,0,strip/photo.Width,1),
                    ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,Stretch=Stretch.Fill};
                d.PushTransform(new TranslateTransform(photo.X+.5,photo.Y));
                d.PushTransform(new ScaleTransform(-1,1));
                d.DrawRectangle(sky,null,new Rect(0,0,photo.X+1,photo.Height));
                d.Pop();d.Pop();
            }
            d.DrawImage(image,photo);d.Pop();d.Pop();d.Pop();
            if(ornament) {
                d.PushOpacity(power*.49);
                var gold=B("#FFDF9B");
                // 细金线和邮笺角花只靠外沿，控件位置留空。
                for(int i=0;i<4;i++) {
                    d.PushTransform(new TranslateTransform(i%2==0?0:w,i<2?0:h));
                    d.PushTransform(new ScaleTransform(i%2==0?1:-1,i<2?1:-1));
                    var p=new Pen(gold,1);
                    d.DrawGeometry(null,p,Geometry.Parse("M 5,67 L 5,19 Q 5,5 19,5 L 92,5 M 6,22 Q 18,19 22,6 M 6,12 Q 11,16 16,10 Q 12,5 6,12"));
                    Shape(d,gold,null,new Point(87,5),new Point(93,3.5),new Point(104,5),new Point(93,6.5));
                    d.DrawEllipse(gold,null,new Point(5,71),1.5,1.5);
                    d.Pop();d.Pop();
                }
                d.Pop();
            }
            d.Pop();
        }
    }
}
