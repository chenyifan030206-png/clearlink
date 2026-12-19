#pragma once
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mftransform.h>
#include <string>

inline int hardware(bool encode) {
    MFT_REGISTER_TYPE_INFO video{MFMediaType_Video, MFVideoFormat_H264};
    IMFActivate** devices = nullptr;
    UINT32 n = 0;
    HRESULT hr = MFTEnumEx(encode ? MFT_CATEGORY_VIDEO_ENCODER : MFT_CATEGORY_VIDEO_DECODER,
        MFT_ENUM_FLAG_HARDWARE | MFT_ENUM_FLAG_SORTANDFILTER,
        encode ? nullptr : &video, encode ? &video : nullptr, &devices, &n);
    if (FAILED(hr)) return -1;
    int count = 0;
    for (UINT32 i = 0; i < n; ++i) {
        IMFTransform* transform = nullptr;
        if (SUCCEEDED(devices[i]->ActivateObject(IID_PPV_ARGS(&transform)))) {
            ++count;
            transform->Release();
            devices[i]->ShutdownObject();
        }
        devices[i]->Release();
    }
    CoTaskMemFree(devices);
    return count;
}
inline std::wstring probe() {
    if (FAILED(CoInitializeEx(nullptr, COINIT_MULTITHREADED))) return L"COM unavailable";
    std::wstring result = L"Media Foundation unavailable";
    if (SUCCEEDED(MFStartup(MF_VERSION))) {
        result = L"H.264 hardware MFT activated   ENC " + std::to_wstring(hardware(true))
            + L"   DEC " + std::to_wstring(hardware(false));
        MFShutdown();
    }
    CoUninitialize();
    return result;
}
