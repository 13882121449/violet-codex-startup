using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Leiden {
    struct ControlLayout {
        public Rect Sound,Skip,Track;
        public bool Compact;
        public static ControlLayout Fit(double w,double h){
            double margin=Math.Min(w*.04,Math.Min(44,h*.6));
            double height=Math.Min(34,h*.68);
            double width=Math.Min(w*.36,w<530?74:112);
            double y=(h-height)*.45;
            var a=new ControlLayout();
            a.Sound=new Rect(margin,y,width,height);
            a.Skip=new Rect(w-margin-width,y,width,height);
            a.Compact=width<100;
            double span=Math.Min(346,Math.Max(0,w-2*(margin+width+22)));
            a.Track=new Rect((w-span)/2,y+height*.5-1,span,2);
            return a;
        }
    }

    sealed class FilmControls:FrameworkElement {
        public Action Mute,Skip;
        int hover;
        double progress;
        bool muted;
        public void Update(double t,bool silent){
            progress=Art.Clip(t/Art.Duration);muted=silent;
            InvalidateVisual();
        }
        int Hit(Point point){
            var a=ControlLayout.Fit(ActualWidth,ActualHeight);
            return a.Sound.Contains(point)?1:a.Skip.Contains(point)?2:0;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            int next=Hit(e.GetPosition(this));
            if(hover==next)return;
            hover=next;Cursor=hover==0?Cursors.Arrow:Cursors.Hand;InvalidateVisual();
        }
        protected override void OnMouseLeave(MouseEventArgs e){hover=0;InvalidateVisual();}
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
            int hit=Hit(e.GetPosition(this));
            e.Handled=true;
            if(hit==1)Mute();else if(hit==2)Skip();
        }
        static readonly Geometry Speaker=Geometry.Parse("M 0,5 L 4,5 9,1 9,15 4,11 0,11 Z");
        static readonly Geometry Wave=Geometry.Parse("M 12,5 Q 15,8 12,11 M 14,2 Q 20,8 14,14");
        static readonly Geometry Quiet=Geometry.Parse("M 12,5 L 18,11 M 18,5 L 12,11");
        static readonly Geometry Arrow=Geometry.Parse("M 2,2 L 12,8 2,14 Z M 15,2 L 15,14");
        static void Pill(DrawingContext d,Rect r,bool compact,bool selected,bool skip,bool mute){
            var gold=Art.B(selected?"#FFF3CC":"#F7DEAA");
            double radius=r.Height*.5;
            d.DrawRoundedRectangle(Art.B(selected?"#EC1F4552":"#BC081729"),
                new Pen(Art.B(selected?"#EFFFDB9B":"#87ECD19A"),.85),r,radius,radius);
            double scale=Math.Min(1,Math.Min(r.Width/(compact?66:108),r.Height/30));
            d.PushTransform(new TranslateTransform(r.X+r.Width*.5,r.Y+radius));
            d.PushTransform(new ScaleTransform(scale,scale));
            d.PushTransform(new TranslateTransform(compact?-25:-42,-8));
            var line=new Pen(gold,1.35){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            if(skip)d.DrawGeometry(gold,line,Arrow);
            else{d.DrawGeometry(gold,null,Speaker);d.DrawGeometry(null,line,mute?Quiet:Wave);}
            d.Pop();
            Art.Text(d,skip?"跳过":mute?"开声":"静音","Microsoft YaHei UI",13,compact?12:-5,-.5,"#FFF0D6",true);
            if(!compact){
                Art.Line(d,Art.B("#739F937C"),.8,16,-6,16,6);
                Art.Text(d,skip?"Esc":"M","Segoe UI",11,32,-.4,"#F4D397",true);
            }
            d.Pop();d.Pop();
        }
        public static void Paint(DrawingContext d,double w,double h,double progress,bool muted,int hover){
            var a=ControlLayout.Fit(w,h);
            Pill(d,a.Sound,a.Compact,hover==1,false,muted);
            Pill(d,a.Skip,a.Compact,hover==2,true,muted);
            Rect r=a.Track;
            if(r.Width<32)return;
            double y=r.Y+1,x=r.X+r.Width*progress;
            Art.Line(d,Art.B("#8C10192C"),3,r.X,y,r.Right,y);
            Art.Line(d,Art.B("#A6FCE6BA"),1,r.X,y,r.Right,y);
            var light=Art.B("#FFE4AA");
            Art.Line(d,light,2,r.X,y,x,y);
            Art.Shape(d,light,new Pen(Art.B("#955A411E"),.6),new Point(x-5,y),new Point(x,y-3.5),new Point(x+5,y),new Point(x,y+3.5));
        }
        protected override void OnRender(DrawingContext d){
            Paint(d,ActualWidth,ActualHeight,progress,muted,hover);
        }
    }

    // 视频由原生子窗口直接输出。只在其上方创建一条透明的自有控件浮层。
    sealed class ControlWindow:Window {
        readonly FilmControls controls;
        public IntPtr Handle;
        public ControlWindow(Window parent,Action mute,Action skip){
            ShowActivated=false;ShowInTaskbar=false;WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;
            WindowStartupLocation=WindowStartupLocation.Manual;
            Width=1;Height=1;Left=-24000;Top=-24000;Focusable=false;
            Owner=parent;
            controls=new FilmControls{Mute=mute,Skip=skip};Content=controls;
            SourceInitialized+=delegate{
                Handle=new WindowInteropHelper(this).Handle;
                Native.AllowDisplayBounds(Handle);
                Native.NoFocus(Handle);
            };
            Closed+=delegate{Handle=IntPtr.Zero;};
        }
        public void Align(Native.Box panel,double dpi){
            if(panel.Width<1||panel.Height<1)return;
            if(!IsVisible)Show();
            var box=panel;
            double scale=Math.Min(dpi,Math.Min(panel.Width/190.0,panel.Height/210.0));
            int pad=(int)Math.Round(Math.Min(24*scale,panel.Height*.017));
            box.B-=pad;
            box.T=box.B-Math.Max(1,(int)Math.Round(56*scale));
            Native.Box old;
            if(!Native.GetWindowRect(Handle,out old)||!box.Equals(old))Native.Place(Handle,box);
        }
        public void Draw(double t,bool muted){
            double opacity=1-Art.S(14.1,14.45,t);
            if(Opacity!=opacity)Opacity=opacity;
            controls.Update(t,muted);
        }
    }
}
