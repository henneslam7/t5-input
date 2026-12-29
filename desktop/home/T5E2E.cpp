// End-to-end check of the installed input method, for the build machine:
// selects the T5 profile, types into real text boxes, reads what arrived.
#include <windows.h>
#include <msctf.h>
#include <richedit.h>
#include <cstdio>
#include <string>
#include "T5Ids.h"

#ifndef TF_IPPMF_FORSESSION // missing from some SDK headers
#define TF_IPPMF_ENABLEPROFILE 0x00000001
#define TF_IPPMF_DONTCARECURRENTINPUTLANGUAGE 0x00000004
#define TF_IPPMF_FORSESSION 0x20000000
#endif

static int g_failed = 0;

static void Pump(DWORD milliseconds)
{
    const DWORD until = GetTickCount() + milliseconds;
    do
    {
        MSG message;
        while (PeekMessageW(&message, NULL, 0, 0, PM_REMOVE))
        {
            TranslateMessage(&message);
            DispatchMessageW(&message);
        }
        Sleep(10);
    } while (GetTickCount() < until);
}

static void Key(WORD vk, bool up)
{
    INPUT input = {};
    input.type = INPUT_KEYBOARD;
    input.ki.wVk = vk;
    input.ki.wScan = static_cast<WORD>(MapVirtualKeyW(vk, MAPVK_VK_TO_VSC));
    input.ki.dwFlags = up ? KEYEVENTF_KEYUP : 0;
    SendInput(1, &input, sizeof(input));
    Pump(60);
}

static void Tap(WORD vk) { Key(vk, false); Key(vk, true); }

static std::wstring Read(HWND box)
{
    wchar_t text[128] = {};
    GetWindowTextW(box, text, 128);
    return text;
}

static void Expect(const char* name, HWND box, const std::wstring& wanted)
{
    Pump(300);
    std::wstring got = Read(box);
    bool ok = got == wanted;
    if (!ok) g_failed++;
    printf("%s %s (got", ok ? "PASS:" : "FAIL:", name);
    for (size_t i = 0; i < got.size(); i++) printf(" U+%04X", got[i]);
    printf(")\n");
}

static void Focus(HWND window, HWND box)
{
    SetForegroundWindow(window);
    SetFocus(box);
    Pump(500);
}

int main()
{
    CoInitialize(NULL);
    LoadLibraryW(L"Msftedit.dll");

    HWND window = CreateWindowExW(0, L"STATIC", L"T5 test", WS_OVERLAPPEDWINDOW | WS_VISIBLE, 40, 40, 500, 300, NULL, NULL, NULL, NULL);
    HWND modern = CreateWindowExW(0, L"RICHEDIT50W", L"", WS_CHILD | WS_VISIBLE | WS_BORDER, 10, 10, 460, 60, window, NULL, NULL, NULL);
    SendMessageW(modern, EM_SETEDITSTYLE, SES_USECTF, SES_USECTF);
    HWND classic = CreateWindowExW(0, L"EDIT", L"", WS_CHILD | WS_VISIBLE | WS_BORDER, 10, 90, 460, 30, window, NULL, NULL, NULL);
    HWND secret = CreateWindowExW(0, L"EDIT", L"", WS_CHILD | WS_VISIBLE | WS_BORDER | ES_PASSWORD, 10, 140, 460, 30, window, NULL, NULL, NULL);

    ITfThreadMgr* threads = NULL;
    TfClientId client = 0;
    HRESULT result = CoCreateInstance(CLSID_TF_ThreadMgr, NULL, CLSCTX_INPROC_SERVER, IID_ITfThreadMgr, (void**)&threads);
    if (SUCCEEDED(result)) result = threads->Activate(&client);
    printf("thread manager 0x%08lX\n", static_cast<unsigned long>(result));

    Focus(window, modern);

    ITfInputProcessorProfiles* profiles = NULL;
    result = CoCreateInstance(CLSID_TF_InputProcessorProfiles, NULL, CLSCTX_INPROC_SERVER, IID_ITfInputProcessorProfiles, (void**)&profiles);
    if (SUCCEEDED(result))
    {
        result = profiles->EnableLanguageProfile(CLSID_T5Service, 0x0C04, GUID_T5Profile, TRUE);
        printf("enable profile 0x%08lX\n", static_cast<unsigned long>(result));
        ITfInputProcessorProfileMgr* manager = NULL;
        if (SUCCEEDED(profiles->QueryInterface(IID_ITfInputProcessorProfileMgr, (void**)&manager)))
        {
            result = manager->ActivateProfile(TF_PROFILETYPE_INPUTPROCESSOR, 0x0C04, CLSID_T5Service, GUID_T5Profile, NULL,
                TF_IPPMF_FORSESSION | TF_IPPMF_ENABLEPROFILE | TF_IPPMF_DONTCARECURRENTINPUTLANGUAGE);
            printf("activate profile 0x%08lX\n", static_cast<unsigned long>(result));
            manager->Release();
        }
    }
    Pump(2000);
    printf("DLL loaded in this program: %s\n", GetModuleHandleW(sizeof(void*) == 8 ? L"t5tsf64.dll" : L"t5tsf32.dll") ? "yes" : "no");
    printf("window in front: %s\n", GetForegroundWindow() == window ? "yes" : "no");

    // 十 is strokes 一 丨 (U I); the first candidate is the exact match.
    const std::wstring ten(1, L'\x5341');
    Focus(window, modern);
    Tap('U'); Tap('I'); Tap(VK_SPACE);
    Expect("RichEdit: U I Space types the character for ten", modern, ten);

    Focus(window, classic);
    Tap('U'); Tap('I'); Tap(VK_SPACE);
    Expect("Classic edit box: the same", classic, ten);

    Tap(VK_ESCAPE);
    Tap(VK_SHIFT);
    Tap('A');
    Expect("Shift tap switches to English", classic, ten + L"a");
    Tap(VK_SHIFT);

    Focus(window, secret);
    Tap('U'); Tap('I');
    Expect("Password box gets the letters", secret, L"ui");

    if (profiles) profiles->Release();
    if (threads)
    {
        threads->Deactivate();
        threads->Release();
    }
    DestroyWindow(window);
    CoUninitialize();
    printf("%d failed\n", g_failed);
    return g_failed ? 1 : 0;
}
