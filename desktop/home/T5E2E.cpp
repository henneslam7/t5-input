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

// Records what reaches the classic edit box, to explain a failure.
static WNDPROC g_editProc = NULL;
static std::string g_trace;

static LRESULT CALLBACK Trace(HWND window, UINT message, WPARAM wParam, LPARAM lParam)
{
    if (message == WM_KEYDOWN || message == WM_CHAR || message == WM_IME_CHAR || message == WM_IME_STARTCOMPOSITION
        || message == WM_IME_COMPOSITION || message == WM_IME_ENDCOMPOSITION)
    {
        char line[64];
        snprintf(line, sizeof(line), " %04X:%llX:%llX", message, static_cast<unsigned long long>(wParam),
            static_cast<unsigned long long>(lParam));
        g_trace += line;
    }
    return CallWindowProcW(g_editProc, window, message, wParam, lParam);
}

static void Watch(HWND box)
{
    g_editProc = reinterpret_cast<WNDPROC>(SetWindowLongPtrW(box, GWLP_WNDPROC, reinterpret_cast<LONG_PTR>(Trace)));
}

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

// An old program: it knows nothing about the Text Services Framework.
static int Classic()
{
    HWND window = CreateWindowExW(0, L"STATIC", L"T5 classic test", WS_OVERLAPPEDWINDOW | WS_VISIBLE, 60, 60, 500, 200, NULL, NULL, NULL, NULL);
    HWND box = CreateWindowExW(0, L"EDIT", L"", WS_CHILD | WS_VISIBLE | WS_BORDER, 10, 10, 460, 30, window, NULL, NULL, NULL);
    Watch(box);
    Focus(window, box);
    Pump(2000);
    printf("classic program: DLL loaded %s, in front %s\n",
        GetModuleHandleW(L"t5tsf64.dll") ? "yes" : "no", GetForegroundWindow() == window ? "yes" : "no");
    Tap('U'); Tap('I'); Tap(VK_SPACE);
    Expect("Separate old program: U I Space types the character for ten", box, std::wstring(1, L'\x5341'));
    printf("messages:%s\n", g_trace.c_str());
    Tap(VK_ESCAPE);
    DestroyWindow(window);
    return g_failed ? 1 : 0;
}

int main(int argc, char** argv)
{
    setvbuf(stdout, NULL, _IONBF, 0);
    if (argc > 1) return Classic();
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

    Tap(VK_ESCAPE);
    Tap(VK_SHIFT);
    Tap('A');
    Expect("Shift tap switches to English", modern, ten + L"a");
    Tap(VK_SHIFT);

    // Alt+Shift+J switches to Jyutping, where "ngo" spells the word for "I".
    SetWindowTextW(modern, L"");
    Focus(window, modern);
    Key(VK_MENU, false); Key(VK_SHIFT, false); Tap('J'); Key(VK_SHIFT, true); Key(VK_MENU, true);
    Pump(500);
    Tap('N'); Tap('G'); Tap('O'); Tap(VK_SPACE);
    Expect("Jyutping: n g o Space types the character for I", modern, std::wstring(1, L'\x6211'));
    Tap(VK_ESCAPE);
    Key(VK_MENU, false); Key(VK_SHIFT, false); Tap('J'); Key(VK_SHIFT, true); Key(VK_MENU, true);
    Pump(500);

    Watch(classic);
    Focus(window, classic);
    Tap('U'); Tap('I'); Tap(VK_SPACE);
    Expect("Classic edit box in a new-style program", classic, ten);
    printf("messages:%s\n", g_trace.c_str());
    g_trace.clear();
    Tap(VK_ESCAPE);

    wchar_t self[MAX_PATH];
    GetModuleFileNameW(NULL, self, MAX_PATH);
    std::wstring command = L"\"" + std::wstring(self) + L"\" classic";
    STARTUPINFOW start = { sizeof(start) };
    PROCESS_INFORMATION child;
    if (CreateProcessW(self, &command[0], NULL, NULL, TRUE, 0, NULL, NULL, &start, &child))
    {
        while (WaitForSingleObject(child.hProcess, 0) == WAIT_TIMEOUT) Pump(100);
        DWORD code = 1;
        GetExitCodeProcess(child.hProcess, &code);
        if (code != 0) g_failed++;
        CloseHandle(child.hThread);
        CloseHandle(child.hProcess);
    }
    else
    {
        g_failed++;
        printf("FAIL: could not start the second program\n");
    }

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
