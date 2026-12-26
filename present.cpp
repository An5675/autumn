// autumn_gpu.dll - backend di presentazione GPU per Autumn.
//
// Autumn dipinge i fotogrammi in una DIB premultiplied-alpha (identica a prima, stesso
// blitter, quindi pixel bit-per-bit uguali all'originale). Questa DLL prende i rettangoli
// sporchi dalla DIB, li copia in una texture D3D11 e presenta il fotogramma con
// DirectComposition (swapchain flip-model, alpha premultiplied) invece di
// UpdateLayeredWindowIndirect, che faceva comporre la finestra layered a DWM in software.
//
// ABI C, x64, senza dipendenze runtime (static link).

#define WIN32_LEAN_AND_MEAN
#define _WIN32_WINNT 0x0602
#include <windows.h>
#include <d3d11.h>
#include <dxgi1_2.h>
#include <dxgi1_3.h>
#include <dcomp.h>
#include <cstring>

typedef HRESULT (STDAPICALLTYPE *PFN_DCompositionCreateDevice)(IUnknown* dxgiDevice, REFIID iid, void** dcompDevice);

struct Surface {
    HWND hwnd;
    int w, h;
    IDXGISwapChain1* sc;
    ID3D11Texture2D* content;
    ID3D11RenderTargetView* contentRtv;
    IDCompositionTarget* target;
    IDCompositionVisual* visual;
};

static HINSTANCE g_self = nullptr;
static PFN_DCompositionCreateDevice g_dcompCreate = nullptr;

static ID3D11Device* g_dev = nullptr;
static ID3D11DeviceContext* g_ctx = nullptr;
static IDXGIAdapter* g_adapter = nullptr;
static IDXGIFactory2* g_factory = nullptr;
static IDCompositionDevice* g_dcomp = nullptr;
static wchar_t g_adapterName[256] = L"";
static SRWLOCK g_lock = SRWLOCK_INIT;
struct Lock {
    bool held;
    Lock() { AcquireSRWLockExclusive(&g_lock); held = true; }
    ~Lock() { if (held) ReleaseSRWLockExclusive(&g_lock); }
};

#ifndef DONE
#define TRY(x) do { HRESULT _hr = (x); if (FAILED(_hr)) return _hr; } while (0)
#endif

static HRESULT EnsureDevice() {
    if (g_dev) return S_OK;
    static const D3D_FEATURE_LEVEL levels[] = { D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0, D3D_FEATURE_LEVEL_10_1, D3D_FEATURE_LEVEL_10_0 };
    D3D_FEATURE_LEVEL got = D3D_FEATURE_LEVEL_10_0;
    TRY(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                          levels, 4, D3D11_SDK_VERSION, &g_dev, &got, &g_ctx));
    IDXGIDevice* dxgiDev = nullptr;
    TRY(g_dev->QueryInterface(__uuidof(IDXGIDevice), (void**)&dxgiDev));
    TRY(dxgiDev->GetAdapter(&g_adapter));
    DXGI_ADAPTER_DESC ad = {};
    g_adapter->GetDesc(&ad);
    wcsncpy_s(g_adapterName, 256, ad.Description, _TRUNCATE);
    TRY(g_adapter->GetParent(__uuidof(IDXGIFactory2), (void**)&g_factory));

    if (!g_dcompCreate) {
        g_self = GetModuleHandleW(L"dcomp.dll");
        if (!g_self) g_self = LoadLibraryW(L"dcomp.dll");
        if (g_self) g_dcompCreate = (PFN_DCompositionCreateDevice)GetProcAddress(g_self, "DCompositionCreateDevice");
    }
    if (!g_dcompCreate) return E_FAIL;
    TRY(g_dcompCreate(dxgiDev, __uuidof(IDCompositionDevice), (void**)&g_dcomp));
    dxgiDev->Release();
    return S_OK;
}

extern "C" {

// 1 se la GPU e DirectComposition sono disponibili.
__declspec(dllexport) int __cdecl ag_probe() {
    Lock lk;
    return SUCCEEDED(EnsureDevice()) ? 1 : 0;
}

// Nome dell'adapter usato (per il log). Ritorna 1 se ok.
__declspec(dllexport) int __cdecl ag_adapter(wchar_t* buf, int n) {
    Lock lk;
    if (FAILED(EnsureDevice())) return 0;
    if (!buf || n <= 0) return 0;
    wcsncpy_s(buf, (size_t)n, g_adapterName, _TRUNCATE);
    return 1;
}

// Crea swapchain di composizione + visual per la finestra hwnd (dimensione w x h pixel).
__declspec(dllexport) void* __cdecl ag_create(HWND hwnd, int w, int h) {
    Lock lk;
    if (FAILED(EnsureDevice())) return nullptr;
    if (w <= 0 || h <= 0) return nullptr;

    Surface* s = new Surface{};
    if (!s) return nullptr;
    s->hwnd = hwnd; s->w = w; s->h = h;

    DXGI_SWAP_CHAIN_DESC1 scd = {};
    scd.Width = (UINT)w;
    scd.Height = (UINT)h;
    scd.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
    scd.SampleDesc.Count = 1;
    scd.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    scd.BufferCount = 2;
    scd.Scaling = DXGI_SCALING_STRETCH;
    scd.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
    scd.AlphaMode = DXGI_ALPHA_MODE_PREMULTIPLIED;

    if (FAILED(g_factory->CreateSwapChainForComposition(g_dev, &scd, nullptr, &s->sc))) { delete s; return nullptr; }

    IDXGISwapChain2* sc2 = nullptr;
    if (SUCCEEDED(s->sc->QueryInterface(__uuidof(IDXGISwapChain2), (void**)&sc2))) {
        sc2->SetMaximumFrameLatency(1);
        sc2->Release();
    }

    D3D11_TEXTURE2D_DESC td = {};
    td.Width = (UINT)w;
    td.Height = (UINT)h;
    td.MipLevels = 1;
    td.ArraySize = 1;
    td.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
    td.SampleDesc.Count = 1;
    td.Usage = D3D11_USAGE_DEFAULT;
    td.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_RENDER_TARGET;
    if (FAILED(g_dev->CreateTexture2D(&td, nullptr, &s->content))) { s->sc->Release(); delete s; return nullptr; }
    D3D11_RENDER_TARGET_VIEW_DESC rd = {};
    rd.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
    rd.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2D;
    if (FAILED(g_dev->CreateRenderTargetView(s->content, &rd, &s->contentRtv))) { s->content->Release(); s->sc->Release(); delete s; return nullptr; }
    const float zero[4] = { 0, 0, 0, 0 };
    g_ctx->ClearRenderTargetView(s->contentRtv, zero);

    if (FAILED(g_dcomp->CreateTargetForHwnd(hwnd, TRUE, &s->target)) ||
        FAILED(g_dcomp->CreateVisual(&s->visual)) ||
        FAILED(s->visual->SetContent(s->sc)) ||
        FAILED(s->target->SetRoot(s->visual)) ||
        FAILED(g_dcomp->Commit())) {
        if (s->visual) s->visual->Release();
        if (s->target) s->target->Release();
        s->contentRtv->Release(); s->content->Release(); s->sc->Release(); delete s;
        return nullptr;
    }
    return s;
}

// Copia il rettangolo (x,y,w,h) dalla DIB (premultiplied BGRA, top-down, pitch in byte) nella texture.
__declspec(dllexport) int __cdecl ag_upload(void* p, int x, int y, int w, int h, const void* bits, int pitch) {
    Surface* s = (Surface*)p;
    if (!s || !bits) return 0;
    if (x < 0) { w += x; x = 0; }
    if (y < 0) { h += y; y = 0; }
    if (x + w > s->w) w = s->w - x;
    if (y + h > s->h) h = s->h - y;
    if (w <= 0 || h <= 0) return 0;
    D3D11_BOX box;
    box.left = (UINT)x; box.top = (UINT)y; box.front = 0;
    box.right = (UINT)(x + w); box.bottom = (UINT)(y + h); box.back = 1;
    const unsigned char* src = (const unsigned char*)bits + (size_t)y * (size_t)pitch + (size_t)x * 4;
    Lock lk;
    g_ctx->UpdateSubresource(s->content, 0, &box, src, (UINT)pitch, 0);
    return 1;
}

// Copia la texture di contenuto sul backbuffer e presenta (vsync).
__declspec(dllexport) int __cdecl ag_present(void* p) {
    Surface* s = (Surface*)p;
    if (!s) return 0;
    Lock lk;
    ID3D11Texture2D* bb = nullptr;
    if (FAILED(s->sc->GetBuffer(0, __uuidof(ID3D11Texture2D), (void**)&bb))) return 0;
    g_ctx->CopyResource(bb, s->content);
    bb->Release();
    HRESULT hr = s->sc->Present(1, 0);
    if (hr == DXGI_ERROR_DEVICE_REMOVED || hr == DXGI_ERROR_DEVICE_RESET) return 0;
    return 1;
}

__declspec(dllexport) void __cdecl ag_destroy(void* p) {
    Surface* s = (Surface*)p;
    if (!s) return;
    Lock lk;
    if (s->visual) s->visual->Release();
    if (s->target) s->target->Release();
    if (s->contentRtv) s->contentRtv->Release();
    if (s->content) s->content->Release();
    if (s->sc) s->sc->Release();
    delete s;
}

} // extern "C"
