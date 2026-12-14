using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Leiden {
    static partial class Art {
        static BitmapSource gem,machine,harbor;
        static readonly Brush gleam=Light("#FFFDEAB2"),haze=Light("#9CFFCE7F");
        static readonly Geometry petal=Geometry.Parse("M -12,0 C -7,-2 -5,-10 3,-8 Q 12,-9 11,-3 L 8,0 Q 14,4 6,5 Q 0,7 -12,0");
        const string Chinese="STKaiti, KaiTi, SimSun, Microsoft YaHei UI";
        const string Caps="Baskerville Old Face, Palatino Linotype, Georgia";
        const string Script="Edwardian Script ITC, Kunstler Script, Monotype Corsiva, Georgia";
        public static void Prepare() {
            if(gem==null){gem=Load("gem");machine=Load("type");harbor=Load("port");}
        }
        public static void Release(){gem=machine=harbor=null;}
        static void Spark(DrawingContext d,double x,double y,double r) {
            if(r<=0)return;
            d.DrawEllipse(gleam,null,new Point(x,y),r,r);
            for(int i=0;i<2;i++) {
                d.PushTransform(new RotateTransform(i*90+12,x,y));
                Shape(d,B("#B8FFFAE7"),null,new Point(x-r*1.55,y),new Point(x,y-1.65),new Point(x+r*1.55,y),new Point(x,y+1.65));d.Pop();
            }
        }
        static void Air(DrawingContext d,double t,bool flower) {
            int n=flower?24:68;
            for(int i=0;i<n;i++){
                double a=i*2.39996, k=.5+.5*Math.Sin(i*47.43+4), speed=flower?72+91*k:10+19*k;
                double x=((i*379.69+103+t*speed)%1780)-90;
                double y=((1350+i*549.18+(flower?94:-26)*k*t+Math.Sin(a+1.2*t)*(flower?60:21))%1160)-130;
                double s=(.44+.56*Math.Cos(a+t*.9));
                if(!flower) {
                    double radius=1+4*k*k;
                    d.PushOpacity(.25+.7*s*s);
                    d.DrawEllipse(gleam,null,new Point(x,y),radius,radius);
                    d.Pop();
                }else{
                    d.PushOpacity((.36+.5*k)*(.5+S(0,2,Math.Abs(x-800)/250)*.5));
                    d.PushTransform(new TranslateTransform(x,y));
                    d.PushTransform(new RotateTransform(a*51+76*t+Math.Sin(t+a)*38));
                    d.PushTransform(new ScaleTransform(.38+k*k*.95,s*(.8+k*.5)));
                    d.DrawGeometry(i%3==0?B("#CFB9FF"):B("#FFE8DF"),null,petal);
                    Line(d,B("#8F9671B0"),.75,-10,0,6,-2);
                    d.Pop();d.Pop();d.Pop();d.Pop();
                }
            }
        }
        static void First(DrawingContext d,double t){
            d.DrawImage(gem,Frame);
            double light=S(0,1.24,t);
            d.PushOpacity(.78*(1-light));d.DrawRectangle(B("#020B1B"),null,Frame);d.Pop();
            d.PushOpacity(light*(1-S(2.35,3.21,t)));
            Spark(d,645,164,27*Math.Pow(Math.Max(0,1-Math.Abs(t-1.28)/.57),2));
            Spark(d,860,428,21*Math.Max(0,1-Math.Abs(t-1.83)/.45));
            Spark(d,1010,238,15*Math.Max(0,1-Math.Abs(t-2.3)/.4));
            d.Pop();
            Air(d,t,false);
            d.PushOpacity(S(.35,1.21,t)*(1-S(2.65,3.34,t)));
            Text(d,"C O D E X",Caps,49,800,698,"#FFF3D3",true);
            Ornament(d,800,746,149,B("#E8CA8D"));
            Text(d,"莱  顿  来  信",Chinese,24,800,787,"#FFEAC8",true);
            d.Pop();
        }
        static void Write(DrawingContext d,double t) {
            d.DrawImage(machine,Frame);
            double shift=84*S(4.28,4.57,t);
            const string greeting="Dear you,",line="有一封信，已经等了你很久。";
            int n=Math.Min(greeting.Length,Math.Max(0,1+(int)Math.Floor((t-3.52)/.087)));
            int m=Math.Min(line.Length,Math.Max(0,1+(int)Math.Floor((t-4.65)/.146)));
            Text(d,greeting.Substring(0,n),"Courier New",46,465,239-shift,"#462D28",false);
            Text(d,line.Substring(0,m),"STZhongsong, SimSun, Microsoft YaHei UI",43,465,267,"#462D28",false);
            if(t>6.38) {
                d.PushOpacity(S(6.38,6.86,t));
                Text(d,"Violet",Script,69,1035,376,"#694335",true);
                d.Pop();
            }
            double when=m>0?4.65+(m-1)*.146:3.52+(n-1)*.087;
            double dt=t-when;
            if((m+n)>0 && dt>=0 && dt<.102 && !(m==0 && n==5)) {
                // 独立绘制带铆钉的字杆。击锤绕轴上扬，随后回落。
                double phase=Math.Sin(Math.PI*dt/.102), a=(m+n)%7-3;
                var pivot=new Point(801+a*13,764);
                var tip=new Point(801+a*13*(1-phase),739-166*phase);
                d.DrawLine(new Pen(B("#3E271C"),8),pivot,tip);
                d.DrawLine(new Pen(B("#ECB875"),3),pivot,new Point(tip.X-1,tip.Y));
                d.DrawRoundedRectangle(Wash("#FFE4AB","#76432D",70),new Pen(B("#432917"),1),new Rect(tip.X-9,tip.Y-11,18,25),2,2);
                d.DrawEllipse(B("#F4BE73"),null,pivot,5,5);
                d.DrawEllipse(B("#4B3022"),null,pivot,2,2);
            }
            d.PushOpacity(.48);Air(d,t,false);d.Pop();
        }
        // 盖片绕折痕旋转，远端的宽度由透视投影决定。
        static void Letter(DrawingContext d,double t){
            double u=S(7.02,7.95,t),fly=S(9.32,11.58,t),open=S(8.02,8.71,t);
            double scale=(.86+.14*u)*(1-.96*fly);
            double x=800+fly*530-205*Math.Sin(fly*2*Math.PI);
            double y=472+(1-u)*558+18*Math.Sin((t-7.55)*2.1)-340*fly-139*Math.Sin(3.1*Math.PI*fly);
            d.PushOpacity(S(7.05,7.62,t)*(1-S(11.11,11.53,t)));
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new RotateTransform(-6.7+8*Math.Sin(t*2.7)*fly+fly*329));
            d.PushTransform(new ScaleTransform(scale,scale*(1-.64*Math.Pow(Math.Sin(fly*8.9),2))));
            d.PushOpacity(.52*(1-S(9.3,9.87,t)));
            d.DrawEllipse(Light("#950E1222"),null,new Point(0,177),470,70);d.Pop();
            var rim=new Pen(B("#BB8C5F"),1.45);
            d.DrawRoundedRectangle(Wash("#BB825B","#FAE3B7",90),rim,new Rect(-294,-164,588,328),5,5);
            double bend=Math.PI*open, z=193*Math.Sin(bend);
            double end=-164-193*Math.Cos(bend)*900/(900-z);
            Point l=new Point(-294,-164),r=new Point(294,-164);
            if(open<.5)Shape(d,Wash("#FCE6C8","#C1996C",90),rim,l,r,new Point(0,end));
            d.PushClip(new RectangleGeometry(new Rect(-290,-420,580,568)));
            double offset=(1-S(7.48,8.19,t))*198;
            d.DrawRoundedRectangle(Wash("#FFFCF0","#E6CCA8",90),rim,new Rect(-270,-142-offset,540,292),3,3);
            Text(d,"Dear you,","Courier New",22,-196,-83-offset,"#64372B",false);
            Text(d,"有一封信，已经等了你很久。",Chinese,21,-196,-31-offset,"#492624",false);
            Text(d,"Violet",Script,42,149,70-offset,"#6F3429",true);
            d.Pop();
            Shape(d,Wash("#FFF3D9","#CD9B6D",23),rim,l,new Point(-294,164),new Point(43,27));
            Shape(d,Wash("#CDA57A","#FFEDD0",17),rim,r,new Point(294,164),new Point(-43,27));
            Shape(d,Wash("#FFEAC8","#E1BD92",80),rim,new Point(-294,164),new Point(0,-27),new Point(294,164));
            // 信封底部压出细线和两枝烫金叶纹。
            for(int side=-1;side<=1;side+=2){
                d.PushTransform(new ScaleTransform(side,1));
                var ink=B("#AD8150");
                Line(d,ink,1.2,24,149,252,149);
                d.DrawGeometry(null,new Pen(ink,1.4),Geometry.Parse("M 225,149 Q 166,146 135,105 M 179,136 Q 158,133 144,130 M 187,141 Q 166,129 166,113"));
                d.DrawGeometry(ink,null,Geometry.Parse("M 156,126 Q 147,110 131,105 Q 134,116 156,126 M 147,130 Q 136,120 123,129 Q 134,136 147,130 M 166,120 Q 158,110 164,97 Q 172,110 166,120 M 192,142 Q 184,125 179,124 Q 177,136 192,142"));
                d.Pop();
            }
            Ornament(d,0,149,36,B("#AF844E"));
            if(open>=.5) {
                Shape(d,B("#703E2417"),null,l,r,new Point(4,end+7));
                Shape(d,Wash("#FFF1D3","#E8C297",105),rim,l,r,new Point(0,end));
                Line(d,B("#BB9765"),1,-271,-161,0,end-12);Line(d,B("#BB9765"),1,271,-161,0,end-12);
            }
            if(t>8.69) {
                double stamp=S(8.69,8.9,t)*(1+.065*Math.Sin(S(8.88,9.18,t)*Math.PI));
                d.PushTransform(new TranslateTransform(0,24));
                d.PushTransform(new ScaleTransform(stamp,stamp));
                d.DrawEllipse(B("#6944211B"),null,new Point(2,6),49,48);
                var pts=new Point[96];
                for(int i=0;i<pts.Length;i++){
                    double a=i*Math.PI*2/96,radius=47+Math.Sin(a*7)+2*Math.Cos(a*5)+1.7*Math.Cos(a*11);
                    pts[i]=new Point(Math.Cos(a)*radius,Math.Sin(a)*radius);
                }
                Shape(d,Wash("#B94F46","#580F21",72),new Pen(B("#62152A"),2),pts);
                d.DrawEllipse(Wash("#611625","#AC4341",65),new Pen(B("#CE6960"),2.4),new Point(),37,37);
                d.DrawEllipse(null,new Pen(B("#5C1823"),2),new Point(),33,33);
                Text(d,"V",Script,53,-4,0,"#F1BB81",true);
                d.Pop();d.Pop();
            }
            d.Pop();d.Pop();d.Pop();d.Pop();
        }
        static void Evening(DrawingContext d,double t) {
            d.DrawImage(harbor,Frame);
            double enter=S(10.7,12.19,t);
            d.PushOpacity(.21+.18*enter);
            d.DrawRectangle(Wash("#081533","#020F350F",90),null,Frame);d.Pop();
            d.PushOpacity(.46+.19*Math.Sin(t*2.1));d.DrawEllipse(haze,null,new Point(1268,590),278,158);d.Pop();
            for(int i=0;i<24;i++) {
                double q=.5+.5*Math.Sin(t*(2+i%6)+i*4.12);
                double px=1264+Math.Sin(i*29.08)*(.5+i/25.0)*119;
                d.PushOpacity(q*.76);Line(d,B("#FFE791"),1.7,px,637+i*4,px+q*17,637+i*4);d.Pop();
            }
            if(t<11.55)Letter(d,t);
            if(enter>0) {
                d.PushOpacity(enter);
                d.PushTransform(new TranslateTransform(0,19*(1-enter)));
                Text(d,"C O D E X     /     L E I D E N",Caps,20,800,167,"#FFE9BA",true);
                Text(d,"Violet Evergarden",Script,160,797,331,"#84243861",true);
                Text(d,"Violet Evergarden",Script,160,797,328,"#FFF5E1",true);
                Ornament(d,800,448,209,B("#FFE4AD"));
                d.PushOpacity(S(11.64,12.6,t));
                Text(d,"致每一个值得被温柔以待的今天。",Chinese,32,800,505,"#AB202445",true);
                Text(d,"致每一个值得被温柔以待的今天。",Chinese,32,800,503,"#FFF6E4",true);
                d.Pop();d.Pop();d.Pop();
            }
            Air(d,t,true);
        }
        public static void Timeline(DrawingContext d,double time,bool controls,bool muted) {
            Prepare();double t=Math.Min(Duration,Math.Max(0,time));
            d.PushClip(new RectangleGeometry(Frame));
            d.DrawRectangle(B("#071221"),null,Frame);
            if(t<3.32)First(d,t);
            if(t>=2.89 && t<7.38) {
                d.PushOpacity(S(2.89,3.32,t)); Write(d,t);d.Pop();
            }
            if(t>=6.95) {
                d.PushOpacity(S(6.95,7.38,t));Evening(d,t);d.Pop();
            }
            double flare=Math.Max(1-Math.Abs(t-3.11)/.35,1-Math.Abs(t-7.16)/.42);
            if(flare>0) {
                d.PushOpacity(flare*.86);
                d.DrawRectangle(Wash("#FFEDC1","#FFF8E6",24),null,Frame);d.Pop();
            }
            if(controls) {
                d.DrawRectangle(Wash("#00132340","#99121A2C",90),null,new Rect(0,793,W,107));
                Text(d,muted?"M   开启声音":"M   静音","Microsoft YaHei UI",16,42,856,"#FEEBD2",false);
                Text(d,"Esc   跳过","Microsoft YaHei UI",16,1512,856,"#FEEBD2",true);
                Line(d,B("#86FEE2B0"),1,645,857,955,857);
                double pos=645+310*t/Duration;
                Line(d,B("#FFF3C0"),2,645,857,pos,857);
                Shape(d,B("#FFF4D5"),null,new Point(pos-5,857),new Point(pos,853),new Point(pos+5,857),new Point(pos,861));
            }
            if(t>14.5){ d.PushOpacity(S(14.5,15,t));d.DrawRectangle(B("#0E1930"),null,Frame);d.Pop(); }
            d.Pop();
        }
    }

    sealed class Film : FrameworkElement {
        public double Time=0; public bool Muted=false;
        protected override void OnRender(DrawingContext d) {
            d.DrawRectangle(Art.B("#071221"),null,new Rect(RenderSize));
            double s=Math.Min(ActualWidth/Art.W,ActualHeight/Art.H);
            if(s<=0)return;
            d.PushTransform(new TranslateTransform((ActualWidth-Art.W*s)/2,(ActualHeight-Art.H*s)/2));
            d.PushTransform(new ScaleTransform(s,s));
            Art.Timeline(d,Time,false,Muted);
            d.Pop();d.Pop();
#if TEST
            if(Checks.Measure)Checks.Frames.Add(System.Diagnostics.Stopwatch.GetTimestamp());
#endif
        }
    }
}
