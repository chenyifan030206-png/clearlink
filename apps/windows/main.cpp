#define UNICODE
#include "../../platform/windows/mf.hpp"
#include <mfplay.h>
#include <shlwapi.h>
#include "clearlink/session.h"
#ifdef __MINGW32__
extern "C" HRESULT WINAPI MFCreateMFByteStreamOnStream(IStream*, IMFByteStream**);
#else
#include <mfidl.h>
#endif
#include <cstdio>

static IMFPMediaPlayer* player;
static HWND video, status;
static cl_owner* owner;
static uint64_t epoch;
static ULONGLONG deadline;
static bool requested, playing;

static void stop() {
    cl_stop_local(owner, CL_VIEW);
    if (player) {
        player->Shutdown();
        player->Release();
        player=nullptr;
    }
    cl_close_local(owner);
    owner=nullptr;
    InvalidateRect(video,nullptr,TRUE);
    SetWindowTextW(status,L"Stopped  /  No active permissions");
}

static bool play(HWND window) {
    stop();
    owner=cl_open_local(1,++epoch);
    cl_operation op{1,sizeof(cl_operation),1,epoch,1,CL_VIEW};
    if (!cl_verified_local(owner,1,epoch) ||
        cl_accept_local(owner,1,epoch,CL_WINDOW,1,1,1)!=1 || !cl_submit(owner,&op)) return false;
    auto r=FindResourceW(nullptr,MAKEINTRESOURCEW(101),RT_RCDATA);
    if (!r) return false;
    auto bytes=static_cast<BYTE*>(LockResource(LoadResource(nullptr,r)));
    if (!bytes) return false;
    IStream* stream=SHCreateMemStream(bytes,SizeofResource(nullptr,r));
    if (!stream) return false;
    IMFByteStream* data=nullptr;
    HRESULT hr=MFCreateMFByteStreamOnStream(stream,&data);
    stream->Release();
    if (FAILED(hr)) return false;
    hr=MFPCreateMediaPlayer(nullptr,FALSE,(MFP_CREATION_OPTIONS)0,nullptr,video,&player);
    IMFPMediaItem* item=nullptr;
    if (SUCCEEDED(hr)) hr=player->CreateMediaItemFromObject(data,TRUE,0,&item);
    data->Release();
    if (FAILED(hr)) return false;
    hr=player->SetMediaItem(item);
    item->Release();
    if (FAILED(hr)) return false;
    // SetMediaItem completes asynchronously. Wait for the loaded item before Play.
    requested=playing=false;
    deadline=GetTickCount64()+5000;
    SetWindowTextW(status,L"Local preview   /   720p30   /   No screen capture");
    return SetTimer(window,1,25,nullptr)!=0;
}

static LRESULT CALLBACK proc(HWND w,UINT m,WPARAM a,LPARAM b) {
    switch(m) {
    case WM_CREATE: {
        auto child=[&](LPCWSTR type,LPCWSTR label,int x,int y,int width,int height,int id) {
            auto h=CreateWindowW(type,label,WS_CHILD|WS_VISIBLE,x,y,width,height,w,
                (HMENU)(INT_PTR)id,nullptr,nullptr);
            SendMessage(h,WM_SETFONT,(WPARAM)GetStockObject(DEFAULT_GUI_FONT),TRUE);
            return h;
        };
        child(L"STATIC",L"CLEARLINK    /    0.3 LAB         Offline    |    Remote access disabled",24,18,630,24,0);
        child(L"STATIC",probe().c_str(),24,46,630,22,0);
        video=child(L"STATIC",L"",24,74,640,360,0);
        status=child(L"STATIC",L"Embedded test pattern only. No network or input.",24,448,640,24,0);
        child(L"BUTTON",L"Play sample",24,480,180,38,1);
        child(L"BUTTON",L"Stop",220,480,120,38,2);
        child(L"BUTTON",L"Exit",546,480,118,38,3);
        return 0;
    }
    case WM_TIMER:
        if (player) {
            MFP_MEDIAPLAYER_STATE state;
            if (FAILED(player->GetState(&state)) || GetTickCount64()>=deadline) {
                stop();
                SetWindowTextW(status,L"Playback timeout or device unavailable");
            } else if (!requested) {
                IMFPMediaItem* loaded=nullptr;
                if (SUCCEEDED(player->GetMediaItem(&loaded)) && loaded) {
                    loaded->Release();
                    requested=true;
                    if (FAILED(player->Play())) {
                        stop();
                        SetWindowTextW(status,L"Playback failed");
                    }
                }
            } else if (state==MFP_MEDIAPLAYER_STATE_PLAYING) {
                playing=true;
            } else if (playing && state==MFP_MEDIAPLAYER_STATE_STOPPED) {
                stop();
            }
        } else KillTimer(w,1);
        return 0;
    case WM_COMMAND:
        if (LOWORD(a)==1 && !play(w)) { stop(); SetWindowTextW(status,L"Playback failed"); }
        if (LOWORD(a)==2) stop();
        if (LOWORD(a)==3) DestroyWindow(w);
        return 0;
    case WM_DESTROY: stop(); PostQuitMessage(0); return 0;
    }
    return DefWindowProc(w,m,a,b);
}

int WINAPI WinMain(HINSTANCE instance,HINSTANCE,LPSTR args,int show) {
    if (std::string(args)=="--probe") {
        auto result=probe();
        std::printf("%ls\n",result.c_str());
        return result.find(L"activated")==std::wstring::npos;
    }
    if (FAILED(CoInitializeEx(nullptr,COINIT_MULTITHREADED))) return 1;
    if (FAILED(MFStartup(MF_VERSION))) return 2;
    WNDCLASSW wc{};
    wc.lpfnWndProc=proc;
    wc.hInstance=instance;
    wc.hbrBackground=(HBRUSH)(COLOR_WINDOW+1);
    wc.hCursor=LoadCursor(nullptr,IDC_ARROW);
    wc.lpszClassName=L"ClearLinkLab";
    RegisterClassW(&wc);
    auto h=CreateWindowW(wc.lpszClassName,L"清联  ClearLink",WS_CAPTION|WS_SYSMENU|WS_MINIMIZEBOX,
        CW_USEDEFAULT,CW_USEDEFAULT,710,595,nullptr,nullptr,instance,nullptr);
    if (!h) return 3;
    if (std::string(args)=="--play-test") {
        bool started=play(h);
        LONGLONG position=0;
        for(int i=0; started && i<260 && position<1000000; ++i) {
            MSG event{};
            while(PeekMessage(&event,nullptr,0,0,PM_REMOVE)) DispatchMessage(&event);
            if (!player) break;
            PROPVARIANT current{};
            if (SUCCEEDED(player->GetPosition(MFP_POSITIONTYPE_100NS,&current)) &&
                (current.vt==VT_I8 || current.vt==VT_UI8)) position=current.hVal.QuadPart;
            PropVariantClear(&current);
            Sleep(20);
        }
        std::printf("MF local sample started=%d position_100ns=%lld\n",int(started),position);
        DestroyWindow(h);
        MFShutdown();
        CoUninitialize();
        return position>=1000000 ? 0 : 4;
    }
    ShowWindow(h,show);
    MSG msg{};
    while(GetMessageW(&msg,nullptr,0,0)>0){TranslateMessage(&msg);DispatchMessageW(&msg);}
    MFShutdown();
    CoUninitialize();
    return 0;
}
