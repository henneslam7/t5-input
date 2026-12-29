// Home edition only: answers the text service (home/T5Tsf.cpp). Each key it
// sends is run through the engine and the text to type goes back.
#if HOME
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace T5InputDesktop
{
    internal struct TipRequest
    {
        public int Type;
        public int Vk;
        public int Mods;
        public Rectangle Caret; // screen pixels; empty when the program did not say
    }

    internal struct TipReply
    {
        public bool Eaten;
        public string Text;
    }

    // The part with no Windows calls, so the self-test can drive it.
    internal class TipHandler
    {
        public const int Key = 1, ShiftTap = 2, Toggle = 3, Reset = 4, Method = 5;
        public const int Ctrl = 1, Alt = 2, Win = 4, Shift = 8, Caps = 16;

        private readonly InputEngine _engine;
        private StringBuilder _reply;

        public TipHandler(InputEngine engine)
        {
            _engine = engine;
        }

        // Takes committed text while a key is being answered. False means the
        // text came from somewhere else, such as a click on a candidate.
        public bool Collect(string text)
        {
            if (_reply == null)
            {
                return false;
            }
            _reply.Append(text);
            return true;
        }

        // bypass: T5's own settings window has the focus.
        public TipReply Handle(TipRequest request, bool bypass)
        {
            StringBuilder outer = _reply;
            _reply = new StringBuilder();
            TipReply reply = new TipReply();
            try
            {
                if (request.Type == Toggle)
                {
                    _engine.ToggleEnabled();
                    reply.Eaten = true;
                }
                else if (request.Type == Reset)
                {
                    _engine.ResetTransientState();
                }
                else if (bypass)
                {
                    return reply;
                }
                else if (request.Type == Method)
                {
                    reply.Eaten = _engine.IsEnabled;
                    _engine.ToggleInputMethod();
                }
                else if (request.Type == ShiftTap)
                {
                    if (_engine.IsEnabled)
                    {
                        _engine.ToggleChineseMode();
                    }
                }
                else if (request.Type == Key)
                {
                    _engine.CapsLockOn = (request.Mods & Caps) != 0;
                    reply.Eaten = _engine.HandleKeyDown(request.Vk, (request.Mods & Ctrl) != 0,
                        (request.Mods & Alt) != 0, (request.Mods & Win) != 0, (request.Mods & Shift) != 0);
                }
                reply.Text = _reply.ToString();
                return reply;
            }
            finally
            {
                _reply = outer;
            }
        }
    }

    // A named pipe for this user's session. Requests are handed to the UI thread
    // with SendMessage, so T5's own text boxes can be typed in too: the thread
    // waiting for the reply still receives sent messages.
    internal class TipServer : NativeWindow, IDisposable
    {
        private const int Magic = 0x314B3554; // "T5K1"
        private const int RequestSize = 32;
        private const int WM_TIP = 0x8000 + 0x55;

        private readonly Func<TipRequest, TipReply> _handle;
        private IntPtr _listening;
        private volatile bool _closed;

        private class Call
        {
            public TipRequest Request;
            public TipReply Reply;
        }

        public TipServer(Func<TipRequest, TipReply> handle)
        {
            _handle = handle;
            CreateHandle(new CreateParams());
        }

        public static string PipeName()
        {
            return @"\\.\pipe\T5InputHome-" + System.Diagnostics.Process.GetCurrentProcess().SessionId;
        }

        // False when another program already owns the pipe name.
        public bool Start()
        {
            _listening = CreateInstance(true);
            if (_listening == InvalidHandle)
            {
                return false;
            }
            Thread accept = new Thread(AcceptLoop);
            accept.IsBackground = true;
            accept.Start();
            return true;
        }

        private void AcceptLoop()
        {
            while (!_closed)
            {
                IntPtr pipe = _listening;
                if (pipe == InvalidHandle)
                {
                    Thread.Sleep(500);
                    _listening = CreateInstance(false);
                    continue;
                }
                bool connected = ConnectNamedPipe(pipe, IntPtr.Zero) || Marshal.GetLastWin32Error() == 535; // already connected
                _listening = CreateInstance(false);
                if (connected)
                {
                    Thread client = new Thread(delegate() { Serve(pipe); });
                    client.IsBackground = true;
                    client.Start();
                }
                else
                {
                    CloseHandle(pipe);
                }
            }
        }

        private void Serve(IntPtr pipe)
        {
            byte[] request = new byte[RequestSize];
            try
            {
                while (!_closed && ReadAll(pipe, request) && BitConverter.ToInt32(request, 0) == Magic)
                {
                    Call call = new Call();
                    call.Request.Type = BitConverter.ToInt32(request, 4);
                    call.Request.Vk = BitConverter.ToInt32(request, 8);
                    call.Request.Mods = BitConverter.ToInt32(request, 12);
                    call.Request.Caret = Rectangle.FromLTRB(BitConverter.ToInt32(request, 16), BitConverter.ToInt32(request, 20),
                        BitConverter.ToInt32(request, 24), BitConverter.ToInt32(request, 28));

                    GCHandle pin = GCHandle.Alloc(call);
                    try
                    {
                        SendMessage(Handle, WM_TIP, GCHandle.ToIntPtr(pin), IntPtr.Zero);
                    }
                    finally
                    {
                        pin.Free();
                    }

                    string text = call.Reply.Text ?? string.Empty;
                    byte[] reply = new byte[8 + text.Length * 2];
                    BitConverter.GetBytes(call.Reply.Eaten ? 1 : 0).CopyTo(reply, 0);
                    BitConverter.GetBytes(text.Length).CopyTo(reply, 4);
                    Encoding.Unicode.GetBytes(text, 0, text.Length, reply, 8);
                    int written;
                    if (!WriteFile(pipe, reply, reply.Length, out written, IntPtr.Zero))
                    {
                        break;
                    }
                }
            }
            finally
            {
                CloseHandle(pipe);
            }
        }

        private static bool ReadAll(IntPtr pipe, byte[] buffer)
        {
            byte[] chunk = new byte[buffer.Length];
            int total = 0;
            while (total < buffer.Length)
            {
                int read;
                if (!ReadFile(pipe, chunk, buffer.Length - total, out read, IntPtr.Zero) || read == 0)
                {
                    return false;
                }
                Array.Copy(chunk, 0, buffer, total, read);
                total += read;
            }
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_TIP)
            {
                Call call = (Call)GCHandle.FromIntPtr(m.WParam).Target;
                try
                {
                    call.Reply = _handle(call.Request);
                }
                catch
                {
                    call.Reply = new TipReply(); // the key goes to the program
                }
                return;
            }
            base.WndProc(ref m);
        }

        // The user has full access. Store apps may read and write but not create
        // instances of the pipe; the low integrity label lets them connect.
        private static IntPtr CreateInstance(bool first)
        {
            string sddl = "D:(A;;GA;;;" + WindowsIdentity.GetCurrent().User.Value + ")(A;;0x12019b;;;AC)S:(ML;;NW;;;LW)";
            IntPtr descriptor;
            if (!ConvertStringSecurityDescriptorToSecurityDescriptor(sddl, 1, out descriptor, IntPtr.Zero))
            {
                return InvalidHandle;
            }
            try
            {
                SECURITY_ATTRIBUTES attributes = new SECURITY_ATTRIBUTES();
                attributes.nLength = Marshal.SizeOf(typeof(SECURITY_ATTRIBUTES));
                attributes.lpSecurityDescriptor = descriptor;
                uint openMode = 3u | (first ? 0x00080000u : 0u); // duplex, first instance
                return CreateNamedPipe(PipeName(), openMode, 8u /* local only */, 255, 4096, 4096, 0, ref attributes);
            }
            finally
            {
                LocalFree(descriptor);
            }
        }

        public void Dispose()
        {
            _closed = true;
            DestroyHandle();
        }

        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct SECURITY_ATTRIBUTES
        {
            public int nLength;
            public IntPtr lpSecurityDescriptor;
            public int bInheritHandle;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateNamedPipe(string name, uint openMode, uint pipeMode, uint maxInstances,
            uint outSize, uint inSize, uint timeout, ref SECURITY_ATTRIBUTES attributes);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ConnectNamedPipe(IntPtr pipe, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(IntPtr handle, byte[] buffer, int toRead, out int read, IntPtr overlapped);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(IntPtr handle, byte[] buffer, int toWrite, out int written, IntPtr overlapped);
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(string sddl, uint revision,
            out IntPtr descriptor, IntPtr size);
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
#endif
