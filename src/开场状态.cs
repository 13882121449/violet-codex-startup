using System;

namespace Leiden {
    // 短暂的系统弹窗不应消耗一次开场。切走时立即隐藏，持续离开才结束放映。
    sealed class FocusGap {
        long awaySince=-1;
        public bool Expired(bool away,long now){
            if(!away){awaySince=-1;return false;}
            if(awaySince<0)awaySince=now;
            return now-awaySince>=350;
        }
    }

    // 每个客户端打开周期只放映一次。最小化、切换应用或虚拟桌面都保留周期。
    sealed class OpeningCycle {
        public IntPtr Window {get;private set;}
        public uint Process {get;private set;}
        public bool Presented {get;private set;}
        public bool Ready {get;private set;}
        long firstFrame=-1;
        public void Retry(){
            // 片头尚未显示，宿主就丢失了前台。下次稳定时重新判断。
            Presented=false;Ready=false;firstFrame=-1;
        }
        public bool Observe(bool stillOpen,IntPtr foreground,uint pid,long now) {
            if(!stillOpen){
                Window=IntPtr.Zero;Process=0;Presented=false;
            }
            Ready=false;
            if(foreground==IntPtr.Zero||pid==0){
                firstFrame=-1;
                return false;
            }
            if(Window!=foreground||Process!=pid){
                // 同一个进程已有主窗口时，切换副窗不必重放。
                if(Process!=pid)Presented=false;
                Window=foreground;Process=pid;firstFrame=-1;
            }
            if(firstFrame<0)firstFrame=now;
            // 避开应用短暂的加载窗，并给前台切换留出时间。
            if(!Presented && now-firstFrame<240)return false;
            Ready=true;
            if(Presented)return false;
            Presented=true;
            return true;
        }
    }
}
