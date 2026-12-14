// 只把本地片源交给 Windows Media Foundation，直接输出到主题自己的子窗口。
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfmediaengine.h>
#include <d3d11.h>
#include <d3d10.h>
#include <dxgi1_2.h>
#include <timeapi.h>
#pragma comment(lib,"d3d11.lib")
#pragma comment(lib,"dxgi.lib")
#pragma comment(lib,"winmm.lib")
#include <wrl/client.h>
#include <new>
#include <atomic>
#include <algorithm>
#include <cmath>
using Microsoft::WRL::ComPtr;

class Events final : public IMFMediaEngineNotify {
    std::atomic<ULONG> refs{1};
public:
    std::atomic<LONG> error{0};
    std::atomic<bool> refresh{true},ended{false},ready{false};
    STDMETHODIMP QueryInterface(REFIID id,void** value) override {
        if (!value) return E_POINTER;
        *value=nullptr;
        if (id!=IID_IUnknown && id!=__uuidof(IMFMediaEngineNotify)) return E_NOINTERFACE;
        *value=static_cast<IMFMediaEngineNotify*>(this);
        AddRef();return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override {return ++refs;}
    ULONG STDMETHODCALLTYPE Release() override {
        ULONG n=--refs; if (!n) delete this; return n;
    }
    STDMETHODIMP EventNotify(DWORD event,DWORD_PTR p1,DWORD p2) override {
        switch(event){
            case MF_MEDIA_ENGINE_EVENT_NOTIFYSTABLESTATE:
                if(p1) SetEvent(reinterpret_cast<HANDLE>(p1));break;
            case MF_MEDIA_ENGINE_EVENT_ERROR:error.store(p2?static_cast<LONG>(p2):E_FAIL);break;
            case MF_MEDIA_ENGINE_EVENT_ENDED:ended=true;break;
            case MF_MEDIA_ENGINE_EVENT_LOADEDMETADATA:
            case MF_MEDIA_ENGINE_EVENT_FORMATCHANGE:
            case MF_MEDIA_ENGINE_EVENT_CANPLAY:refresh=true;break;
            case MF_MEDIA_ENGINE_EVENT_FIRSTFRAMEREADY:
            case MF_MEDIA_ENGINE_EVENT_PLAYING:ready=true;refresh=true;break;
        }
        return S_OK;
    }
};

// 原片尺寸的交换链独立于窗口像素大小。换屏时让桌面合成器缩放同一表面，
// 不把已经播放到一半的媒体时钟切给另一块屏幕的自动渲染器。
struct Output {
    ComPtr<ID3D11Device> device;
    ComPtr<IMFDXGIDeviceManager> manager;
    ComPtr<IDXGISwapChain1> chain;
    bool timer=false;
    int submitted=0,gaps=0;
    LONGLONG last=-1;
    ~Output(){if(timer)timeEndPeriod(1);}
    HRESULT create(HWND window,IMFAttributes* attrs){
        HRESULT hr=D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,
            D3D11_CREATE_DEVICE_BGRA_SUPPORT|D3D11_CREATE_DEVICE_VIDEO_SUPPORT,
            nullptr,0,D3D11_SDK_VERSION,&device,nullptr,nullptr);
        if(FAILED(hr))return hr;
        ComPtr<ID3D10Multithread> protect;
        if(FAILED(hr=device.As(&protect)))return hr;
        protect->SetMultithreadProtected(TRUE);
        UINT token=0;
        if(FAILED(hr=MFCreateDXGIDeviceManager(&token,&manager)))return hr;
        if(FAILED(hr=manager->ResetDevice(device.Get(),token)))return hr;
        if(FAILED(hr=attrs->SetUnknown(MF_MEDIA_ENGINE_DXGI_MANAGER,manager.Get())))return hr;
        if(FAILED(hr=attrs->SetUINT32(MF_MEDIA_ENGINE_VIDEO_OUTPUT_FORMAT,DXGI_FORMAT_B8G8R8A8_UNORM)))return hr;
        ComPtr<IDXGIDevice> dx;
        ComPtr<IDXGIAdapter> adapter;
        ComPtr<IDXGIFactory2> factory;
        if(FAILED(hr=device.As(&dx))||FAILED(hr=dx->GetAdapter(&adapter))||
           FAILED(hr=adapter->GetParent(IID_PPV_ARGS(&factory))))return hr;
        DXGI_SWAP_CHAIN_DESC1 d={};
        d.Width=1600;d.Height=900;d.Format=DXGI_FORMAT_B8G8R8A8_UNORM;
        d.SampleDesc.Count=1;d.BufferCount=2;d.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;
        d.Scaling=DXGI_SCALING_STRETCH;d.SwapEffect=DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
        d.AlphaMode=DXGI_ALPHA_MODE_IGNORE;
        if(FAILED(hr=factory->CreateSwapChainForHwnd(device.Get(),window,&d,nullptr,nullptr,&chain)))return hr;
        factory->MakeWindowAssociation(window,DXGI_MWA_NO_ALT_ENTER);
        timer=timeBeginPeriod(1)==TIMERR_NOERROR;
        return S_OK;
    }
    HRESULT present(IMFMediaEngine* player){
        LONGLONG pts=0;
        HRESULT hr=player->OnVideoStreamTick(&pts);
        if(hr!=S_OK||pts==last)return S_FALSE;
        ComPtr<ID3D11Texture2D> frame;
        if(FAILED(hr=chain->GetBuffer(0,IID_PPV_ARGS(&frame))))return hr;
        MFVideoNormalizedRect src={0,0,1,1};
        RECT dst={0,0,1600,900};
        MFARGB bg={33,18,7,255};
        if(FAILED(hr=player->TransferVideoFrame(frame.Get(),&src,&dst,&bg)))return hr;
        if(FAILED(hr=chain->Present(0,0)))return hr;
        // 统计实际提交的不同帧及相邻媒体时间戳间的缺帧，不能当作显示器的扫描次数。
        if(last>=0&&pts>last)gaps+=std::max(0,static_cast<int>(std::llround((pts-last)*60.0/10000000))-1);
        last=pts;submitted++;
        return S_OK;
    }
};

struct Player {
    HWND window=nullptr;
    ComPtr<Events> events;
    ComPtr<IMFMediaEngine> player;
    ComPtr<IMFMediaEngineEx> ex;
    Output output;
    bool direct=false;
    int width=0,height=0;
    ~Player(){
        if(player)player->Shutdown();
        ex.Reset();player.Reset();events.Reset();
    }
    HRESULT start(HWND hwnd,const wchar_t* uri,bool muted,bool useSurface){
        window=hwnd;
        events.Attach(new(std::nothrow) Events());
        if(!events)return E_OUTOFMEMORY;
        ComPtr<IMFAttributes> a;
        HRESULT hr=MFCreateAttributes(&a,3);
        if(FAILED(hr))return hr;
        hr=a->SetUnknown(MF_MEDIA_ENGINE_CALLBACK,events.Get());
        if(FAILED(hr))return hr;
        direct=useSurface;
        hr=direct?output.create(hwnd,a.Get()):a->SetUINT64(MF_MEDIA_ENGINE_PLAYBACK_HWND,reinterpret_cast<UINT_PTR>(hwnd));
        if(FAILED(hr))return hr;
        ComPtr<IMFMediaEngineClassFactory> factory;
        hr=CoCreateInstance(CLSID_MFMediaEngineClassFactory,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&factory));
        if(FAILED(hr))return hr;
        hr=factory->CreateInstance(0,a.Get(),&player);
        if(FAILED(hr))return hr;
        player.As(&ex);
        hr=player->SetMuted(muted);
        if(FAILED(hr))return hr;
        BSTR file=SysAllocString(uri);
        if(!file)return E_OUTOFMEMORY;
        hr=player->SetSource(file);
        SysFreeString(file);
        if(FAILED(hr))return hr;
        return player->Play();
    }
    void position(){
        if(!ex)return;
        RECT area={};
        if(!GetClientRect(window,&area)||area.right<2||area.bottom<2)return;
        if(!events->refresh.exchange(false)&&width==area.right&&height==area.bottom)return;
        width=area.right;height=area.bottom;
        double factor=std::min(width/1600.,height/900.);
        LONG dx=static_cast<LONG>((width-1600*factor)*.5+.5);
        LONG dy=static_cast<LONG>((height-900*factor)*.5+.5);
        RECT dst{dx,dy,width-dx,height-dy};
        MFARGB color{33,18,7,255};
        ex->UpdateVideoStream(nullptr,&dst,&color);
    }
    int stat(MF_MEDIA_ENGINE_STATISTIC key){
        if(!ex)return -1;
        PROPVARIANT v; PropVariantInit(&v);
        int n=-1;
        if(SUCCEEDED(ex->GetStatistics(key,&v))){
            if(v.vt==VT_UI4)n=static_cast<int>(v.ulVal);
            else if(v.vt==VT_I4)n=v.lVal;
            else if(v.vt==VT_UI8)n=static_cast<int>(v.uhVal.QuadPart);
        }
        PropVariantClear(&v); return n;
    }
};
#define API extern "C" __declspec(dllexport)
API HRESULT CinemaStart(HWND hwnd,const wchar_t* uri,int muted,Player** out){
    if(!out||!uri||!IsWindow(hwnd))return E_INVALIDARG;
    *out=nullptr;
    HRESULT hr=MFStartup(MF_VERSION);
    if(FAILED(hr))return hr;
    Player* p=new(std::nothrow) Player();
    hr=p?p->start(hwnd,uri,muted!=0,true):E_OUTOFMEMORY;
    if(FAILED(hr)){
        delete p;
        p=new(std::nothrow) Player();
        hr=p?p->start(hwnd,uri,muted!=0,false):E_OUTOFMEMORY;
    }
    if(FAILED(hr)){delete p;MFShutdown();return hr;}
    *out=p;return S_OK;
}
API int CinemaState(Player* p,double* t){
    if(!p)return E_POINTER;
    LONG error=p->events->error.load();
    if(error)return error<0?error:E_FAIL;
    if(!p->direct)p->position();
    *t=p->player->GetCurrentTime();
    if(p->events->ended||p->player->IsEnded())return 2;
    return p->events->ready?1:0;
}
API int CinemaSurface(Player* p){return p&&p->direct;}
API HRESULT CinemaPresent(Player* p){
    if(!p||!p->direct||!p->events->ready)return S_FALSE;
    return p->output.present(p->player.Get());
}
API void CinemaStats(Player* p,int* drawn,int* dropped){
    if(p->direct){*drawn=p->output.submitted;*dropped=p->output.gaps;return;}
    *drawn=p->stat(MF_MEDIA_ENGINE_STATISTIC_FRAMES_RENDERED);
    *dropped=p->stat(MF_MEDIA_ENGINE_STATISTIC_FRAMES_DROPPED);
}
API void CinemaMute(Player* p,int level){if(p)p->player->SetMuted(level!=0);}
API void CinemaStop(Player* p){if(p){delete p;MFShutdown();}}
