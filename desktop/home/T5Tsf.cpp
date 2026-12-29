// T5 home edition: the part Windows loads as an input method (Text Services
// Framework). It only passes keys to T5Input.exe over a named pipe and types
// what comes back. Strokes, candidates and every screen stay in that app.
//
// It runs inside other programs, so it does as little as possible, and when
// anything goes wrong the key simply goes to the program.
#include <windows.h>
#include <msctf.h>
#include <new>
#include <string>
#include "T5Ids.h"

static const GUID kImmersiveSupport = { 0x13a016df, 0x560b, 0x46cd, { 0x94, 0x7a, 0x4c, 0x3a, 0xf1, 0xe0, 0xe3, 0x5d } };
static const GUID kSystraySupport = { 0x25504fb4, 0x7bab, 0x4bc1, { 0x9c, 0x69, 0xcf, 0x81, 0x89, 0x0f, 0x0e, 0xf5 } };

static const wchar_t* const kName = L"T5 筆畫輸入法";
static const LANGID kLanguages[] = { 0x0C04, 0x0404 }; // Chinese (Hong Kong), (Taiwan)

static HINSTANCE g_instance = NULL;
static LONG g_objects = 0;

// ---------- Talking to T5Input.exe ----------

enum RequestType { kKey = 1, kShiftTap = 2, kToggle = 3, kReset = 4, kMethod = 5 };
enum Modifiers { kCtrl = 1, kAlt = 2, kWin = 4, kShift = 8, kCaps = 16 };

struct Request
{
    INT32 magic, type, vk, mods, left, top, right, bottom;
};

struct Reply
{
    bool eaten;
    std::wstring text;
};

// The folder this DLL was installed in; T5Input.exe sits beside it.
static std::wstring AppPath()
{
    wchar_t path[MAX_PATH];
    DWORD length = GetModuleFileNameW(g_instance, path, MAX_PATH);
    if (length == 0 || length >= MAX_PATH) return L"";
    std::wstring full(path, length);
    size_t slash = full.find_last_of(L'\\');
    return slash == std::wstring::npos ? L"" : full.substr(0, slash + 1) + L"T5Input.exe";
}

static bool TokenFlag(TOKEN_INFORMATION_CLASS what)
{
    HANDLE token;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &token)) return true;
    DWORD value = 0, size = 0;
    BOOL ok = GetTokenInformation(token, what, &value, sizeof(value), &size);
    CloseHandle(token);
    return !ok || value != 0;
}

class Pipe
{
public:
    Pipe() : _pipe(INVALID_HANDLE_VALUE), _event(NULL), _busy(false), _lastLaunch(0) {}
    ~Pipe() { Close(); if (_event) CloseHandle(_event); }

    bool Exchange(const Request& request, Reply& reply)
    {
        // A reply is still being waited for: do not mix two conversations.
        if (_busy) return false;
        _busy = true;
        bool ok = Talk(request, reply);
        if (!ok) Close();
        _busy = false;
        return ok;
    }

    void Close()
    {
        if (_pipe != INVALID_HANDLE_VALUE)
        {
            CloseHandle(_pipe);
            _pipe = INVALID_HANDLE_VALUE;
        }
    }

    bool IsOpen() const { return _pipe != INVALID_HANDLE_VALUE; }

private:
    HANDLE _pipe;
    HANDLE _event;
    bool _busy;
    DWORD _lastLaunch;

    bool Talk(const Request& request, Reply& reply)
    {
        bool fresh = !IsOpen();
        if (fresh && !Open()) return false;
        if (!Io(true, const_cast<Request*>(&request), sizeof(request)))
        {
            // T5 may have restarted. Nothing was sent, so trying again is safe.
            Close();
            if (fresh || !Open() || !Io(true, const_cast<Request*>(&request), sizeof(request))) return false;
        }
        INT32 header[2];
        if (!Io(false, header, sizeof(header)) || header[1] < 0 || header[1] > 1024) return false;
        reply.eaten = header[0] != 0;
        reply.text.assign(static_cast<size_t>(header[1]), L'\0');
        return header[1] == 0 || Io(false, &reply.text[0], static_cast<DWORD>(header[1]) * sizeof(wchar_t));
    }

    bool Open()
    {
        DWORD session = 0;
        ProcessIdToSessionId(GetCurrentProcessId(), &session);
        std::wstring name = L"\\\\.\\pipe\\T5InputHome-" + std::to_wstring(session);
        const DWORD access = GENERIC_READ | FILE_WRITE_DATA;
        const DWORD flags = FILE_FLAG_OVERLAPPED | SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION;
        _pipe = CreateFileW(name.c_str(), access, 0, NULL, OPEN_EXISTING, flags, NULL);
        if (_pipe == INVALID_HANDLE_VALUE && GetLastError() == ERROR_PIPE_BUSY && WaitNamedPipeW(name.c_str(), 200))
        {
            _pipe = CreateFileW(name.c_str(), access, 0, NULL, OPEN_EXISTING, flags, NULL);
        }
        if (_pipe == INVALID_HANDLE_VALUE)
        {
            Launch();
            return false;
        }
        if (!ServerIsOurs())
        {
            Close();
            return false;
        }
        return true;
    }

    // Keys must not go to some other program that took the pipe name.
    bool ServerIsOurs()
    {
        ULONG id = 0;
        if (!GetNamedPipeServerProcessId(_pipe, &id)) return false;
        HANDLE process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, id);
        if (!process) return true; // store apps are not allowed to look
        wchar_t path[MAX_PATH];
        DWORD length = MAX_PATH;
        BOOL ok = QueryFullProcessImageNameW(process, 0, path, &length);
        CloseHandle(process);
        std::wstring expected = AppPath();
        return ok && CompareStringOrdinal(path, -1, expected.c_str(), -1, TRUE) == CSTR_EQUAL;
    }

    // Starts T5 if it was closed. Never from an administrator or sandboxed
    // program, which would pass its own rights on to T5.
    void Launch()
    {
        DWORD now = GetTickCount();
        if (_lastLaunch != 0 && now - _lastLaunch < 15000) return;
        _lastLaunch = now;
        if (TokenFlag(TokenElevation) || TokenFlag(TokenIsAppContainer)) return;
        std::wstring app = AppPath();
        std::wstring command = L"\"" + app + L"\" --background";
        STARTUPINFOW start = { sizeof(start) };
        PROCESS_INFORMATION info;
        if (CreateProcessW(app.c_str(), &command[0], NULL, NULL, FALSE, 0, NULL, NULL, &start, &info))
        {
            CloseHandle(info.hThread);
            CloseHandle(info.hProcess);
        }
    }

    bool Io(bool write, void* data, DWORD size)
    {
        if (!_event && !(_event = CreateEventW(NULL, TRUE, FALSE, NULL))) return false;
        BYTE* bytes = static_cast<BYTE*>(data);
        DWORD done = 0;
        const DWORD started = GetTickCount();
        while (done < size)
        {
            OVERLAPPED overlapped = {};
            overlapped.hEvent = _event;
            ResetEvent(_event);
            DWORD moved = 0;
            BOOL ok = write ? WriteFile(_pipe, bytes + done, size - done, NULL, &overlapped)
                            : ReadFile(_pipe, bytes + done, size - done, NULL, &overlapped);
            if (!ok && GetLastError() != ERROR_IO_PENDING) return false;
            if (!Wait(started))
            {
                CancelIo(_pipe);
                GetOverlappedResult(_pipe, &overlapped, &moved, TRUE);
                return false;
            }
            if (!GetOverlappedResult(_pipe, &overlapped, &moved, FALSE) || moved == 0) return false;
            done += moved;
        }
        return true;
    }

    // Sent messages are still handled while waiting, so that T5 can answer a
    // key typed into one of its own windows.
    bool Wait(DWORD started)
    {
        for (;;)
        {
            DWORD spent = GetTickCount() - started;
            if (spent >= 1000) return false;
            DWORD result = MsgWaitForMultipleObjects(1, &_event, FALSE, 1000 - spent, QS_SENDMESSAGE);
            if (result == WAIT_OBJECT_0) return true;
            if (result != WAIT_OBJECT_0 + 1) return false;
            MSG message;
            PeekMessageW(&message, NULL, 0, 0, PM_NOREMOVE | (QS_SENDMESSAGE << 16));
        }
    }
};

// ---------- Editing the program's text ----------

class EditSession : public ITfEditSession
{
public:
    // With a caret to fill in it reads; otherwise it types the text. It keeps
    // its own copies, because a program may run it later.
    EditSession(ITfContext* context, ITfCompositionSink* sink, const std::wstring& text, RECT* caret)
        : _refs(1), _context(context), _sink(sink), _text(text), _caret(caret)
    {
        _context->AddRef();
        _sink->AddRef();
    }

    STDMETHODIMP QueryInterface(REFIID iid, void** object)
    {
        if (iid == IID_IUnknown || iid == IID_ITfEditSession)
        {
            *object = static_cast<ITfEditSession*>(this);
            AddRef();
            return S_OK;
        }
        *object = NULL;
        return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() { return InterlockedIncrement(&_refs); }
    STDMETHODIMP_(ULONG) Release()
    {
        LONG refs = InterlockedDecrement(&_refs);
        if (refs == 0) delete this;
        return refs;
    }

    STDMETHODIMP DoEditSession(TfEditCookie cookie)
    {
        if (_caret) FindCaret(cookie);
        else Insert(cookie);
        return S_OK;
    }

private:
    LONG _refs;
    ITfContext* _context;
    ITfCompositionSink* _sink;
    const std::wstring _text;
    RECT* _caret;

    virtual ~EditSession()
    {
        _sink->Release();
        _context->Release();
    }

    void MoveCaretToEnd(TfEditCookie cookie, ITfRange* range)
    {
        range->Collapse(cookie, TF_ANCHOR_END);
        TF_SELECTION selection;
        selection.range = range;
        selection.style.ase = TF_AE_NONE;
        selection.style.fInterimChar = FALSE;
        _context->SetSelection(cookie, 1, &selection);
    }

    // A composition that starts and ends at once is what older programs need in
    // order to receive the text at all.
    void Insert(TfEditCookie cookie)
    {
        ITfInsertAtSelection* inserter = NULL;
        if (FAILED(_context->QueryInterface(IID_ITfInsertAtSelection, (void**)&inserter))) return;
        const LONG length = static_cast<LONG>(_text.size());
        ITfRange* range = NULL;
        if (SUCCEEDED(inserter->InsertTextAtSelection(cookie, TF_IAS_QUERYONLY, NULL, 0, &range)) && range)
        {
            ITfContextComposition* compositions = NULL;
            ITfComposition* composition = NULL;
            if (SUCCEEDED(_context->QueryInterface(IID_ITfContextComposition, (void**)&compositions)))
            {
                compositions->StartComposition(cookie, range, _sink, &composition);
                compositions->Release();
            }
            if (composition)
            {
                ITfRange* composed = NULL;
                if (SUCCEEDED(composition->GetRange(&composed)) && composed)
                {
                    composed->SetText(cookie, 0, _text.c_str(), length);
                    MoveCaretToEnd(cookie, composed);
                    composed->Release();
                }
                composition->EndComposition(cookie);
                composition->Release();
            }
            else
            {
                ITfRange* inserted = NULL;
                if (SUCCEEDED(inserter->InsertTextAtSelection(cookie, 0, _text.c_str(), length, &inserted)) && inserted)
                {
                    MoveCaretToEnd(cookie, inserted);
                    inserted->Release();
                }
            }
            range->Release();
        }
        inserter->Release();
    }

    void FindCaret(TfEditCookie cookie)
    {
        TF_SELECTION selection;
        ULONG count = 0;
        if (FAILED(_context->GetSelection(cookie, TF_DEFAULT_SELECTION, 1, &selection, &count)) || count != 1) return;
        ITfContextView* view = NULL;
        if (SUCCEEDED(_context->GetActiveView(&view)) && view)
        {
            RECT rect;
            BOOL clipped;
            if (SUCCEEDED(view->GetTextExt(cookie, selection.range, &rect, &clipped)) && rect.bottom > rect.top)
            {
                // Programs that are not DPI aware report scaled positions.
                HWND window = NULL;
                view->GetWnd(&window);
                if (!window) window = GetFocus();
                POINT top = { rect.left, rect.top };
                POINT bottom = { rect.right, rect.bottom };
                if (window)
                {
                    LogicalToPhysicalPointForPerMonitorDPI(window, &top);
                    LogicalToPhysicalPointForPerMonitorDPI(window, &bottom);
                }
                _caret->left = top.x;
                _caret->top = top.y;
                _caret->right = bottom.x;
                _caret->bottom = bottom.y;
            }
            view->Release();
        }
        selection.range->Release();
    }
};

// ---------- The text service ----------

static bool KeyDown(int vk) { return GetKeyState(vk) < 0; }

static bool MouseUsed()
{
    bool left = GetAsyncKeyState(VK_LBUTTON) != 0;
    bool right = GetAsyncKeyState(VK_RBUTTON) != 0;
    return left || right;
}

static bool CompartmentSet(IUnknown* owner, REFGUID which)
{
    ITfCompartmentMgr* manager = NULL;
    if (FAILED(owner->QueryInterface(IID_ITfCompartmentMgr, (void**)&manager))) return false;
    bool set = false;
    ITfCompartment* compartment = NULL;
    if (SUCCEEDED(manager->GetCompartment(which, &compartment)) && compartment)
    {
        VARIANT value;
        VariantInit(&value);
        if (compartment->GetValue(&value) == S_OK && value.vt == VT_I4) set = value.lVal != 0;
        VariantClear(&value);
        compartment->Release();
    }
    manager->Release();
    return set;
}

// Password boxes and places with no text get the keys untouched.
static bool TypingDisabled(ITfContext* context)
{
    if (!context) return true;
    if (CompartmentSet(context, GUID_COMPARTMENT_KEYBOARD_DISABLED) || CompartmentSet(context, GUID_COMPARTMENT_EMPTYCONTEXT)) return true;
    HWND focus = GetFocus();
    wchar_t name[16];
    return focus && GetClassNameW(focus, name, 16) && lstrcmpiW(name, L"Edit") == 0
        && (GetWindowLongW(focus, GWL_STYLE) & ES_PASSWORD) != 0;
}

class TextService : public ITfTextInputProcessor, public ITfThreadMgrEventSink,
                    public ITfKeyEventSink, public ITfCompositionSink
{
public:
    TextService() : _refs(1), _threads(NULL), _client(0), _sinkCookie(TF_INVALID_COOKIE),
                    _shiftAlone(false), _pendingValid(false), _pendingKey(0), _pendingTime(0)
    {
        InterlockedIncrement(&g_objects);
    }

    STDMETHODIMP QueryInterface(REFIID iid, void** object)
    {
        if (iid == IID_IUnknown || iid == IID_ITfTextInputProcessor) *object = static_cast<ITfTextInputProcessor*>(this);
        else if (iid == IID_ITfThreadMgrEventSink) *object = static_cast<ITfThreadMgrEventSink*>(this);
        else if (iid == IID_ITfKeyEventSink) *object = static_cast<ITfKeyEventSink*>(this);
        else if (iid == IID_ITfCompositionSink) *object = static_cast<ITfCompositionSink*>(this);
        else
        {
            *object = NULL;
            return E_NOINTERFACE;
        }
        AddRef();
        return S_OK;
    }
    STDMETHODIMP_(ULONG) AddRef() { return InterlockedIncrement(&_refs); }
    STDMETHODIMP_(ULONG) Release()
    {
        LONG refs = InterlockedDecrement(&_refs);
        if (refs == 0) delete this;
        return refs;
    }

    STDMETHODIMP Activate(ITfThreadMgr* threads, TfClientId client)
    {
        _threads = threads;
        _threads->AddRef();
        _client = client;

        ITfSource* source = NULL;
        if (SUCCEEDED(_threads->QueryInterface(IID_ITfSource, (void**)&source)))
        {
            source->AdviseSink(IID_ITfThreadMgrEventSink, static_cast<ITfThreadMgrEventSink*>(this), &_sinkCookie);
            source->Release();
        }
        ITfKeystrokeMgr* keys = NULL;
        HRESULT result = _threads->QueryInterface(IID_ITfKeystrokeMgr, (void**)&keys);
        if (SUCCEEDED(result))
        {
            result = keys->AdviseKeyEventSink(_client, static_cast<ITfKeyEventSink*>(this), TRUE);
            TF_PRESERVEDKEY toggle = { 'T', TF_MOD_ALT | TF_MOD_SHIFT };
            keys->PreserveKey(_client, GUID_T5Toggle, &toggle, kName, static_cast<ULONG>(wcslen(kName)));
            TF_PRESERVEDKEY method = { 'J', TF_MOD_ALT | TF_MOD_SHIFT }; // strokes or Jyutping
            keys->PreserveKey(_client, GUID_T5Method, &method, kName, static_cast<ULONG>(wcslen(kName)));
            keys->Release();
        }
        if (FAILED(result))
        {
            Deactivate();
            return result;
        }
        return S_OK;
    }

    STDMETHODIMP Deactivate()
    {
        if (!_threads) return S_OK;
        SendReset();
        _pipe.Close();

        ITfKeystrokeMgr* keys = NULL;
        if (SUCCEEDED(_threads->QueryInterface(IID_ITfKeystrokeMgr, (void**)&keys)))
        {
            TF_PRESERVEDKEY toggle = { 'T', TF_MOD_ALT | TF_MOD_SHIFT };
            keys->UnpreserveKey(GUID_T5Toggle, &toggle);
            TF_PRESERVEDKEY method = { 'J', TF_MOD_ALT | TF_MOD_SHIFT };
            keys->UnpreserveKey(GUID_T5Method, &method);
            keys->UnadviseKeyEventSink(_client);
            keys->Release();
        }
        ITfSource* source = NULL;
        if (_sinkCookie != TF_INVALID_COOKIE && SUCCEEDED(_threads->QueryInterface(IID_ITfSource, (void**)&source)))
        {
            source->UnadviseSink(_sinkCookie);
            source->Release();
        }
        _sinkCookie = TF_INVALID_COOKIE;
        _threads->Release();
        _threads = NULL;
        return S_OK;
    }

    // Focus moved: suggestions for the old place must not linger.
    STDMETHODIMP OnSetFocus(ITfDocumentMgr* now, ITfDocumentMgr* before)
    {
        if (now != before) SendReset();
        return S_OK;
    }
    STDMETHODIMP OnInitDocumentMgr(ITfDocumentMgr*) { return S_OK; }
    STDMETHODIMP OnUninitDocumentMgr(ITfDocumentMgr*) { return S_OK; }
    STDMETHODIMP OnPushContext(ITfContext*) { return S_OK; }
    STDMETHODIMP OnPopContext(ITfContext*) { return S_OK; }

    STDMETHODIMP OnSetFocus(BOOL foreground)
    {
        if (!foreground) SendReset();
        _shiftAlone = false;
        return S_OK;
    }

    // Programs ask first (OnTest...) and then deliver (OnKey...). The app is
    // asked once, at the first of the two, and the answer is kept.
    STDMETHODIMP OnTestKeyDown(ITfContext* context, WPARAM key, LPARAM info, BOOL* eaten)
    {
        *eaten = Ask(context, key, info) ? TRUE : FALSE;
        return S_OK;
    }

    STDMETHODIMP OnKeyDown(ITfContext* context, WPARAM key, LPARAM info, BOOL* eaten)
    {
        // Already answered at the test. Older programs hand over a different
        // lParam and message time here, so only the key is compared.
        bool take = (_pendingValid && key == _pendingKey) ? _pending.eaten : Ask(context, key, info);
        *eaten = take ? TRUE : FALSE;
        if (take)
        {
            if (!_pending.text.empty()) Type(context, _pending.text);
            _pendingValid = false;
        }
        return S_OK;
    }

    STDMETHODIMP OnTestKeyUp(ITfContext*, WPARAM key, LPARAM, BOOL* eaten)
    {
        *eaten = FALSE;
        if (key == _pendingKey) _pendingValid = false;
        if (key == VK_SHIFT && _shiftAlone)
        {
            _shiftAlone = false;
            if (!MouseUsed()) Send(kShiftTap, 0, 0, NULL); // Shift+click selects text
        }
        return S_OK;
    }

    STDMETHODIMP OnKeyUp(ITfContext*, WPARAM, LPARAM, BOOL* eaten)
    {
        *eaten = FALSE;
        return S_OK;
    }

    STDMETHODIMP OnPreservedKey(ITfContext*, REFGUID which, BOOL* eaten)
    {
        *eaten = FALSE;
        if (IsEqualGUID(which, GUID_T5Toggle) || IsEqualGUID(which, GUID_T5Method))
        {
            _shiftAlone = false;
            Reply reply;
            if (Send(IsEqualGUID(which, GUID_T5Toggle) ? kToggle : kMethod, 0, 0, &reply)) *eaten = reply.eaten ? TRUE : FALSE;
        }
        return S_OK;
    }

    STDMETHODIMP OnCompositionTerminated(TfEditCookie, ITfComposition*) { return S_OK; }

private:
    LONG _refs;
    ITfThreadMgr* _threads;
    TfClientId _client;
    DWORD _sinkCookie;
    Pipe _pipe;
    bool _shiftAlone;

    Reply _pending;
    bool _pendingValid;
    WPARAM _pendingKey;
    LONG _pendingTime;

    virtual ~TextService() { InterlockedDecrement(&g_objects); }

    bool Ask(ITfContext* context, WPARAM key, LPARAM info)
    {
        // A second test of a key that is still to be delivered must not reach
        // the app again.
        if (_pendingValid && key == _pendingKey && (_pending.eaten || GetMessageTime() == _pendingTime))
        {
            return _pending.eaten;
        }
        _pendingValid = false;
        if (key == VK_PACKET || key == VK_PROCESSKEY) return false; // text typed by a program

        if (key == VK_SHIFT)
        {
            if (!(info & (1 << 30))) // not auto-repeat
            {
                MouseUsed(); // forget earlier clicks
                _shiftAlone = !KeyDown(VK_CONTROL) && !KeyDown(VK_MENU) && !KeyDown(VK_LWIN) && !KeyDown(VK_RWIN);
            }
            return false;
        }
        _shiftAlone = false;
        if (TypingDisabled(context)) return false;

        int mods = 0;
        if (KeyDown(VK_CONTROL)) mods |= kCtrl;
        if (KeyDown(VK_MENU)) mods |= kAlt;
        if (KeyDown(VK_LWIN) || KeyDown(VK_RWIN)) mods |= kWin;
        if (KeyDown(VK_SHIFT)) mods |= kShift;
        if (GetKeyState(VK_CAPITAL) & 1) mods |= kCaps;

        RECT caret = {};
        FindCaret(context, &caret);

        Reply reply;
        if (!Send(kKey, static_cast<int>(key), mods, &reply, &caret)) return false;
        _pending = reply;
        _pendingKey = key;
        _pendingTime = GetMessageTime();
        _pendingValid = true;
        return reply.eaten;
    }

    void Type(ITfContext* context, const std::wstring& text)
    {
        if (!context) return;
        EditSession* session = new (std::nothrow) EditSession(context, static_cast<ITfCompositionSink*>(this), text, NULL);
        if (!session) return;
        HRESULT result = E_FAIL;
        if (FAILED(context->RequestEditSession(_client, session, TF_ES_SYNC | TF_ES_READWRITE, &result)) || result == TS_E_SYNCHRONOUS)
        {
            context->RequestEditSession(_client, session, TF_ES_ASYNCDONTCARE | TF_ES_READWRITE, &result);
        }
        session->Release();
    }

    // Reading must happen now or not at all: the rectangle is on the stack.
    void FindCaret(ITfContext* context, RECT* caret)
    {
        EditSession* session = new (std::nothrow) EditSession(context, static_cast<ITfCompositionSink*>(this), std::wstring(), caret);
        if (!session) return;
        HRESULT result = E_FAIL;
        context->RequestEditSession(_client, session, TF_ES_SYNC | TF_ES_READ, &result);
        session->Release();
    }

    bool Send(int type, int vk, int mods, Reply* reply, const RECT* caret = NULL)
    {
        Request request = { 0x314B3554, type, vk, mods, 0, 0, 0, 0 };
        if (caret)
        {
            request.left = caret->left;
            request.top = caret->top;
            request.right = caret->right;
            request.bottom = caret->bottom;
        }
        Reply ignored;
        return _pipe.Exchange(request, reply ? *reply : ignored);
    }

    void SendReset()
    {
        _pendingValid = false;
        _shiftAlone = false;
        if (_pipe.IsOpen()) Send(kReset, 0, 0, NULL);
    }
};

// ---------- COM and registration ----------

class Factory : public IClassFactory
{
public:
    STDMETHODIMP QueryInterface(REFIID iid, void** object)
    {
        if (iid == IID_IUnknown || iid == IID_IClassFactory)
        {
            *object = static_cast<IClassFactory*>(this);
            return S_OK;
        }
        *object = NULL;
        return E_NOINTERFACE;
    }
    STDMETHODIMP_(ULONG) AddRef() { return 2; }
    STDMETHODIMP_(ULONG) Release() { return 1; }
    STDMETHODIMP CreateInstance(IUnknown* outer, REFIID iid, void** object)
    {
        *object = NULL;
        if (outer) return CLASS_E_NOAGGREGATION;
        TextService* service = new (std::nothrow) TextService();
        if (!service) return E_OUTOFMEMORY;
        HRESULT result = service->QueryInterface(iid, object);
        service->Release();
        return result;
    }
    STDMETHODIMP LockServer(BOOL lock)
    {
        if (lock) InterlockedIncrement(&g_objects);
        else InterlockedDecrement(&g_objects);
        return S_OK;
    }
};

static Factory g_factory;

BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        g_instance = instance;
        DisableThreadLibraryCalls(instance);
    }
    return TRUE;
}

STDAPI DllGetClassObject(REFCLSID clsid, REFIID iid, void** object)
{
    if (IsEqualCLSID(clsid, CLSID_T5Service)) return g_factory.QueryInterface(iid, object);
    *object = NULL;
    return CLASS_E_CLASSNOTAVAILABLE;
}

STDAPI DllCanUnloadNow()
{
    return g_objects == 0 ? S_OK : S_FALSE;
}

static std::wstring ClassKey()
{
    wchar_t id[40];
    StringFromGUID2(CLSID_T5Service, id, 40);
    return std::wstring(L"Software\\Classes\\CLSID\\") + id;
}

static bool SetValue(const std::wstring& key, const wchar_t* name, const std::wstring& value)
{
    HKEY handle;
    if (RegCreateKeyExW(HKEY_LOCAL_MACHINE, key.c_str(), 0, NULL, 0, KEY_WRITE, NULL, &handle, NULL) != ERROR_SUCCESS) return false;
    LONG result = RegSetValueExW(handle, name, 0, REG_SZ, reinterpret_cast<const BYTE*>(value.c_str()),
        static_cast<DWORD>((value.size() + 1) * sizeof(wchar_t)));
    RegCloseKey(handle);
    return result == ERROR_SUCCESS;
}

static void DeleteClassKeys()
{
    RegDeleteKeyW(HKEY_LOCAL_MACHINE, (ClassKey() + L"\\InprocServer32").c_str());
    RegDeleteKeyW(HKEY_LOCAL_MACHINE, ClassKey().c_str());
}

static HRESULT Register(bool add)
{
    HRESULT started = CoInitialize(NULL);
    ITfInputProcessorProfiles* profiles = NULL;
    ITfCategoryMgr* categories = NULL;
    HRESULT result = CoCreateInstance(CLSID_TF_InputProcessorProfiles, NULL, CLSCTX_INPROC_SERVER,
        IID_ITfInputProcessorProfiles, (void**)&profiles);
    if (SUCCEEDED(result))
    {
        result = CoCreateInstance(CLSID_TF_CategoryMgr, NULL, CLSCTX_INPROC_SERVER, IID_ITfCategoryMgr, (void**)&categories);
    }
    if (SUCCEEDED(result))
    {
        const GUID wanted[] = { GUID_TFCAT_TIP_KEYBOARD, kImmersiveSupport, kSystraySupport };
        if (add)
        {
            std::wstring icon = AppPath();
            result = profiles->Register(CLSID_T5Service);
            for (int i = 0; SUCCEEDED(result) && i < 2; i++)
            {
                result = profiles->AddLanguageProfile(CLSID_T5Service, kLanguages[i], GUID_T5Profile, kName,
                    static_cast<ULONG>(wcslen(kName)), icon.c_str(), static_cast<ULONG>(icon.size()), 0);
            }
            for (int i = 0; SUCCEEDED(result) && i < 3; i++)
            {
                result = categories->RegisterCategory(CLSID_T5Service, wanted[i], CLSID_T5Service);
            }
        }
        else
        {
            for (int i = 0; i < 3; i++) categories->UnregisterCategory(CLSID_T5Service, wanted[i], CLSID_T5Service);
            profiles->Unregister(CLSID_T5Service);
        }
    }
    if (categories) categories->Release();
    if (profiles) profiles->Release();
    if (SUCCEEDED(started)) CoUninitialize();
    return result;
}

STDAPI DllRegisterServer()
{
    wchar_t path[MAX_PATH];
    DWORD length = GetModuleFileNameW(g_instance, path, MAX_PATH);
    if (length == 0 || length >= MAX_PATH) return E_FAIL;
    if (!SetValue(ClassKey(), NULL, kName) || !SetValue(ClassKey() + L"\\InprocServer32", NULL, path)
        || !SetValue(ClassKey() + L"\\InprocServer32", L"ThreadingModel", L"Apartment"))
    {
        return E_ACCESSDENIED;
    }
    HRESULT result = Register(true);
    if (FAILED(result))
    {
        Register(false);
        DeleteClassKeys();
    }
    return result;
}

STDAPI DllUnregisterServer()
{
    Register(false);
    DeleteClassKeys();
    return S_OK;
}
