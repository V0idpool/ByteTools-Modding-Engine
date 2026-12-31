#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Core
{
    public sealed class HotkeyManager : IDisposable
    {
        private readonly struct ParsedBinding
        {
            public readonly string Id;
            public readonly int KeyVk;
            public readonly bool NeedCtrl;
            public readonly bool NeedShift;
            public readonly bool NeedAlt;

            public ParsedBinding(string id, int keyVk, bool needCtrl, bool needShift, bool needAlt)
            {
                Id = id;
                KeyVk = keyVk;
                NeedCtrl = needCtrl;
                NeedShift = needShift;
                NeedAlt = needAlt;
            }
        }

        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private readonly object _sync = new();
        private readonly Dictionary<string, bool> _wasPressed = new();
        private readonly Dictionary<string, bool> _globalWasPressed = new();
        private List<ParsedBinding> _bindings = new();
        private List<ParsedBinding> _globalBindings = new();
        private System.Threading.Timer? _timer;
        private int _inPoll;
        private volatile bool _disposed;

        public bool Enabled { get; set; } = true;
        public bool SuspendForCapture { get; set; }

        public event Action<string>? EntryHotkeyPressed;
        public event Action<string>? GlobalActionHotkeyPressed;

        public void Start()
        {
            if (_disposed) return;
            Stop();
            _timer = new System.Threading.Timer(_ => PollKeys(), null, 100, 35);
        }

        public void Stop()
        {
            System.Threading.Timer? tmr = Interlocked.Exchange(ref _timer, null);
            if (tmr is not null)
            {
                using var done = new ManualResetEvent(false);
                if (tmr.Dispose(done))
                    done.WaitOne(500);
            }
        }

        public void UpdateBindings(IEnumerable<WatchEntry> entries)
        {
            var next = new List<ParsedBinding>();
            foreach (WatchEntry e in entries)
            {
                if (string.IsNullOrWhiteSpace(e.Hotkey)) continue;
                if (TryParseHotkey(e.Hotkey, out int vk, out bool ctrl, out bool shift, out bool alt))
                {
                    next.Add(new ParsedBinding(e.Id, vk, ctrl, shift, alt));
                }
            }

            lock (_sync)
            {
                _bindings = next;
                _wasPressed.Clear();
            }
        }

        public void UpdateGlobalBindings(IEnumerable<(string ActionId, string Hotkey)> actions)
        {
            var next = new List<ParsedBinding>();
            foreach (var (actionId, hotkey) in actions)
            {
                if (string.IsNullOrWhiteSpace(actionId) || string.IsNullOrWhiteSpace(hotkey)) continue;
                if (TryParseHotkey(hotkey, out int vk, out bool ctrl, out bool shift, out bool alt))
                {
                    next.Add(new ParsedBinding(actionId, vk, ctrl, shift, alt));
                }
            }

            lock (_sync)
            {
                _globalBindings = next;
                _globalWasPressed.Clear();
            }
        }

        private void PollKeys()
        {
            if (_disposed || !Enabled || SuspendForCapture) return;
            if (Interlocked.CompareExchange(ref _inPoll, 1, 0) != 0) return;
            try { PollKeysCore(); }
            finally { Interlocked.Exchange(ref _inPoll, 0); }
        }

        private void PollKeysCore()
        {

            List<ParsedBinding> entrySnap;
            List<ParsedBinding> globalSnap;
            lock (_sync)
            {
                if (_bindings.Count == 0 && _globalBindings.Count == 0) return;
                entrySnap = _bindings;
                globalSnap = _globalBindings;
            }

            bool ctrlDown = IsKeyDown(VK_CONTROL);
            bool shiftDown = IsKeyDown(VK_SHIFT);
            bool altDown = IsKeyDown(VK_MENU);

            List<string>? firedEntries = null;
            List<string>? firedGlobals = null;

            lock (_sync)
            {
                for (int i = 0; i < entrySnap.Count; i++)
                {
                    ParsedBinding b = entrySnap[i];
                    bool activeNow = IsKeyDown(b.KeyVk) &&
                                     (ctrlDown == b.NeedCtrl) &&
                                     (shiftDown == b.NeedShift) &&
                                     (altDown == b.NeedAlt);

                    _wasPressed.TryGetValue(b.Id, out bool prev);
                    _wasPressed[b.Id] = activeNow;

                    if (activeNow && !prev)
                    {
                        firedEntries ??= new List<string>(2);
                        firedEntries.Add(b.Id);
                    }
                }

                for (int i = 0; i < globalSnap.Count; i++)
                {
                    ParsedBinding b = globalSnap[i];
                    bool activeNow = IsKeyDown(b.KeyVk) &&
                                     (ctrlDown == b.NeedCtrl) &&
                                     (shiftDown == b.NeedShift) &&
                                     (altDown == b.NeedAlt);

                    _globalWasPressed.TryGetValue(b.Id, out bool prev);
                    _globalWasPressed[b.Id] = activeNow;

                    if (activeNow && !prev)
                    {
                        firedGlobals ??= new List<string>(2);
                        firedGlobals.Add(b.Id);
                    }
                }
            }

            if (firedEntries is not null)
            {
                Action<string>? handler = EntryHotkeyPressed;
                if (handler is not null)
                {
                    for (int i = 0; i < firedEntries.Count; i++)
                    {
                        string id = firedEntries[i];
                        ThreadPool.QueueUserWorkItem(_ => { if (!_disposed) handler(id); });
                    }
                }
            }

            if (firedGlobals is not null)
            {
                Action<string>? handler = GlobalActionHotkeyPressed;
                if (handler is not null)
                {
                    for (int i = 0; i < firedGlobals.Count; i++)
                    {
                        string id = firedGlobals[i];
                        ThreadPool.QueueUserWorkItem(_ => { if (!_disposed) handler(id); });
                    }
                }
            }
        }

        private static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        public static string FormatKeyData(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            if (code == Keys.None ||
                code == Keys.ControlKey || code == Keys.LControlKey || code == Keys.RControlKey ||
                code == Keys.ShiftKey || code == Keys.LShiftKey || code == Keys.RShiftKey ||
                code == Keys.Menu || code == Keys.LMenu || code == Keys.RMenu)
            {
                return string.Empty;
            }

            string keyName = KeyCodeToName(code);
            if (string.IsNullOrEmpty(keyName)) return string.Empty;

            var parts = new List<string>(4);
            if ((keyData & Keys.Control) == Keys.Control) parts.Add("Ctrl");
            if ((keyData & Keys.Alt) == Keys.Alt) parts.Add("Alt");
            if ((keyData & Keys.Shift) == Keys.Shift) parts.Add("Shift");
            parts.Add(keyName);
            return string.Join("+", parts);
        }

        public static bool TryParseHotkey(string text, out int vk, out bool ctrl, out bool shift, out bool alt)
        {
            vk = 0;
            ctrl = false;
            shift = false;
            alt = false;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string[] tokens = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (string raw in tokens)
            {
                string tok = raw.ToUpperInvariant();
                if (tok is "CTRL" or "CONTROL") { ctrl = true; continue; }
                if (tok is "SHIFT") { shift = true; continue; }
                if (tok is "ALT") { alt = true; continue; }

                int parsed = NameToVk(tok);
                if (parsed > 0) vk = parsed;
            }

            return vk > 0;
        }

        private static string KeyCodeToName(Keys code) => code switch
        {
            >= Keys.F1 and <= Keys.F12 => $"F{(int)code - (int)Keys.F1 + 1}",
            >= Keys.NumPad0 and <= Keys.NumPad9 => $"Num{(int)code - (int)Keys.NumPad0}",
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + ((int)code - (int)Keys.D0))).ToString(),
            >= Keys.A and <= Keys.Z => code.ToString(),
            Keys.Insert => "Insert",
            Keys.Delete => "Delete",
            Keys.Home => "Home",
            Keys.End => "End",
            Keys.PageUp => "PageUp",
            Keys.PageDown => "PageDown",
            Keys.Add => "Num+",
            Keys.Subtract => "Num-",
            Keys.Multiply => "Num*",
            Keys.Divide => "Num/",
            Keys.Decimal => "Num.",
            Keys.Oemtilde => "Tilde",
            _ => string.Empty
        };

        private static int NameToVk(string token)
        {
            if (token.Length == 1)
            {
                char c = token[0];
                if (c >= 'A' && c <= 'Z') return c;
                if (c >= '0' && c <= '9') return c;
            }

            if (token.StartsWith('F') && int.TryParse(token[1..], out int fNum) && fNum >= 1 && fNum <= 12)
                return 0x6F + fNum;

            if (token.StartsWith("NUM") && token.Length == 4 && char.IsDigit(token[3]))
                return 0x60 + (token[3] - '0');

            return token switch
            {
                "INSERT" or "INS" => 0x2D,
                "DELETE" or "DEL" => 0x2E,
                "HOME" => 0x24,
                "END" => 0x23,
                "PAGEUP" or "PGUP" => 0x21,
                "PAGEDOWN" or "PGDN" => 0x22,
                "NUM+" or "ADD" => 0x6B,
                "NUM-" or "SUBTRACT" => 0x6D,
                "NUM*" or "MULTIPLY" => 0x6A,
                "NUM/" or "DIVIDE" => 0x6F,
                "NUM." or "DECIMAL" => 0x6E,
                "TILDE" or "`" or "~" => 0xC0,
                _ => 0
            };
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
        }
    }
}