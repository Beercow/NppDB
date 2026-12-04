// Unicode Windows x64 entry points for Notepad++.
#define COBJMACROS
#include <windows.h>
#include <initguid.h>
#include <mscoree.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <wchar.h>

typedef struct { HWND main, first, second; } NppData;
typedef struct {
    int (*setInfo)(NppData);
    void *(*commands)(int *);
    void (*notify)(const NMHDR *);
    LRESULT (*message)(UINT, WPARAM, LPARAM);
} Callbacks;

static Callbacks callbacks;
static HMODULE module;
static bool ready;

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID reserved) {
    if (reason == DLL_PROCESS_ATTACH) module = instance;
    return TRUE;
}

typedef HRESULT (WINAPI *BindRuntime)(LPCWSTR, LPCWSTR, DWORD, REFCLSID, REFIID, void **);
static HRESULT startManaged(void) {
    wchar_t path[32768], address[32];
    const wchar_t suffix[] = L"managed\\NppDB.Plugin.dll";
    DWORD count = GetModuleFileNameW(module, path, ARRAYSIZE(path));
    if (!count || count >= ARRAYSIZE(path)) return E_FAIL;
    wchar_t *name = wcsrchr(path, L'\\');
    if (!name || name + 1 - path + ARRAYSIZE(suffix) > ARRAYSIZE(path)) return E_FAIL;
    wcscpy(name + 1, suffix);
    swprintf(address, ARRAYSIZE(address), L"%llu", (unsigned long long)(uintptr_t)&callbacks);
    HMODULE shim = LoadLibraryExW(L"mscoree.dll", NULL, LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!shim) return HRESULT_FROM_WIN32(GetLastError());
    BindRuntime bind = (BindRuntime)GetProcAddress(shim, "CorBindToRuntimeEx");
    if (!bind) return E_NOINTERFACE;
    ICLRRuntimeHost *host = NULL;
    HRESULT hr = bind(L"v4.0.30319", L"wks", 0, &CLSID_CLRRuntimeHost, &IID_ICLRRuntimeHost, (void **)&host);
    if (FAILED(hr)) return hr;
    hr = ICLRRuntimeHost_Start(host);
    DWORD result = 1;
    if (SUCCEEDED(hr))
        hr = ICLRRuntimeHost_ExecuteInDefaultAppDomain(host, path, L"NppDB.Entry", L"Initialize", address, &result);
    ICLRRuntimeHost_Release(host);
    return SUCCEEDED(hr) && result ? E_FAIL : hr;
}

#define EXPORT __declspec(dllexport)
EXPORT bool isUnicode(void) { return true; }
EXPORT const wchar_t *getName(void) { return L"NppDB"; }
EXPORT void setInfo(NppData data) {
    HRESULT hr = startManaged();
    if (FAILED(hr)) {
        wchar_t detail[256];
        swprintf(detail, ARRAYSIZE(detail), L"Could not load the NppDB managed assemblies (0x%08lX). Check the managed folder and .NET Framework 4.8 installation.", (unsigned long)hr);
        MessageBoxW(data.main, detail, L"NppDB", MB_ICONERROR);
        return;
    }
    ready = callbacks.setInfo(data) != 0;
}
EXPORT void *getFuncsArray(int *count) {
    *count = 0;
    return ready ? callbacks.commands(count) : NULL;
}
EXPORT void beNotified(const NMHDR *header) {
    if (ready && header) callbacks.notify(header);
}
EXPORT LRESULT messageProc(UINT msg, WPARAM wp, LPARAM lp) {
    return ready ? callbacks.message(msg, wp, lp) : 0;
}
