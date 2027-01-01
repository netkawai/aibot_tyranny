#requires -Version 5.1
<#
    GameBot — a tiny Windows game-automation engine (window focus, keyboard/mouse
    SendInput, screenshots, JSON script runner) built for Tyranny.

    Design inspired by open-source game automation projects:
      - Pixeler (Python CV/automation framework)       https://github.com/Klobbix/Pixeler
      - Antigravity Computer Use (Windows game engine)  https://github.com/Olegu621/antigravity-computer-use
      - AutoKeyBot (C# Win32 key/mouse automation)      https://github.com/NavehVH/AutoKeyBot
      - GameAgent (image-driven Windows automation)     https://github.com/b200077/gameAgent

    Implemented from scratch in PowerShell + C# (Add-Type), no external runtime
    (Python/Node/Java) required on Windows 10/11.
#>

$script:BotRoot = $PSScriptRoot

if (-not ('GameBot.Native' -as [type])) {
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    Add-Type -ReferencedAssemblies System.Windows.Forms, System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GameBot
{
    public class WindowInfo
    {
        public IntPtr Handle;
        public string Title;
        public string ClassName;
        public string ProcessName;
        public int ProcessId;
        public int X, Y, Width, Height;
        public bool Visible;
        public override string ToString() { return ProcessName + " | " + Title; }
    }

    public static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT
        {
            public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo;
        }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT
        {
            public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo;
        }
        [StructLayout(LayoutKind.Explicit)] public struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
        }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT
        {
            public uint type; public INPUTUNION u;
        }

        const int INPUT_MOUSE = 0;
        const int INPUT_KEYBOARD = 1;
        const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        const uint KEYEVENTF_KEYUP = 0x0002;
        const uint KEYEVENTF_UNICODE = 0x0004;
        const uint KEYEVENTF_SCANCODE = 0x0008;
        const uint MOUSEEVENTF_MOVE = 0x0001;
        const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        const uint MOUSEEVENTF_LEFTUP = 0x0004;
        const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        const uint MOUSEEVENTF_WHEEL = 0x0800;
        const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
        const int SW_RESTORE = 9;

        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int X, int Y);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint uCode, uint uMapType);
        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        public static void MakeDPIAware() { try { SetProcessDPIAware(); } catch { } }

        // ---------------- windows ----------------

        public static List<WindowInfo> GetWindows()
        {
            List<WindowInfo> list = new List<WindowInfo>();
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!IsWindowVisible(hWnd)) return true;
                StringBuilder title = new StringBuilder(512);
                GetWindowText(hWnd, title, title.Capacity);
                if (title.Length == 0) return true;
                StringBuilder cls = new StringBuilder(256);
                GetClassName(hWnd, cls, cls.Capacity);
                uint pid; GetWindowThreadProcessId(hWnd, out pid);
                string pname = "";
                try { pname = Process.GetProcessById((int)pid).ProcessName; } catch { }
                RECT r; GetWindowRect(hWnd, out r);
                WindowInfo wi = new WindowInfo();
                wi.Handle = hWnd; wi.Title = title.ToString(); wi.ClassName = cls.ToString();
                wi.ProcessName = pname; wi.ProcessId = (int)pid;
                wi.X = r.Left; wi.Y = r.Top; wi.Width = r.Right - r.Left; wi.Height = r.Bottom - r.Top;
                wi.Visible = true;
                list.Add(wi);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static bool Focus(IntPtr hWnd)
        {
            if (IsIconic(hWnd)) ShowWindow(hWnd, SW_RESTORE);
            if (GetForegroundWindow() == hWnd) return true;
            uint fgPid; uint fgThread = GetWindowThreadProcessId(GetForegroundWindow(), out fgPid);
            uint curThread = GetCurrentThreadId();
            bool attached = false;
            if (fgThread != 0 && fgThread != curThread) attached = AttachThreadInput(curThread, fgThread, true);
            bool ok = SetForegroundWindow(hWnd);
            BringWindowToTop(hWnd);
            if (attached) AttachThreadInput(curThread, fgThread, false);
            Thread.Sleep(80);
            if (GetForegroundWindow() != hWnd)
            {
                // Alt-tap trick to release the foreground lock.
                TapScan(0x38, false); // left alt
                Thread.Sleep(60);
                ok = SetForegroundWindow(hWnd);
                Thread.Sleep(80);
            }
            return GetForegroundWindow() == hWnd;
        }

        // ---------------- keys ----------------

        class KeyDef
        {
            public ushort Scan; public bool Extended; public bool Shift;
            public KeyDef(ushort scan, bool extended, bool shift) { Scan = scan; Extended = extended; Shift = shift; }
        }

        static Dictionary<string, KeyDef> _keys;
        static Dictionary<char, KeyDef> _chars;

        static void AddKey(Dictionary<string, KeyDef> d, string name, ushort scan, bool ext, bool shift)
        {
            d[name] = new KeyDef(scan, ext, shift);
        }

        static void BuildMaps()
        {
            if (_keys != null) return;
            Dictionary<string, KeyDef> k = new Dictionary<string, KeyDef>();
            AddKey(k, "esc", 0x01, false, false); AddKey(k, "escape", 0x01, false, false);
            AddKey(k, "1", 0x02, false, false); AddKey(k, "2", 0x03, false, false); AddKey(k, "3", 0x04, false, false);
            AddKey(k, "4", 0x05, false, false); AddKey(k, "5", 0x06, false, false); AddKey(k, "6", 0x07, false, false);
            AddKey(k, "7", 0x08, false, false); AddKey(k, "8", 0x09, false, false); AddKey(k, "9", 0x0A, false, false);
            AddKey(k, "0", 0x0B, false, false);
            AddKey(k, "-", 0x0C, false, false); AddKey(k, "minus", 0x0C, false, false);
            AddKey(k, "=", 0x0D, false, false); AddKey(k, "equals", 0x0D, false, false);
            AddKey(k, "backspace", 0x0E, false, false); AddKey(k, "tab", 0x0F, false, false);
            AddKey(k, "q", 0x10, false, false); AddKey(k, "w", 0x11, false, false); AddKey(k, "e", 0x12, false, false);
            AddKey(k, "r", 0x13, false, false); AddKey(k, "t", 0x14, false, false); AddKey(k, "y", 0x15, false, false);
            AddKey(k, "u", 0x16, false, false); AddKey(k, "i", 0x17, false, false); AddKey(k, "o", 0x18, false, false);
            AddKey(k, "p", 0x19, false, false);
            AddKey(k, "[", 0x1A, false, false); AddKey(k, "bracketleft", 0x1A, false, false);
            AddKey(k, "]", 0x1B, false, false); AddKey(k, "bracketright", 0x1B, false, false);
            AddKey(k, "enter", 0x1C, false, false); AddKey(k, "return", 0x1C, false, false);
            AddKey(k, "ctrl", 0x1D, false, false); AddKey(k, "control", 0x1D, false, false);
            AddKey(k, "a", 0x1E, false, false); AddKey(k, "s", 0x1F, false, false); AddKey(k, "d", 0x20, false, false);
            AddKey(k, "f", 0x21, false, false); AddKey(k, "g", 0x22, false, false); AddKey(k, "h", 0x23, false, false);
            AddKey(k, "j", 0x24, false, false); AddKey(k, "k", 0x25, false, false); AddKey(k, "l", 0x26, false, false);
            AddKey(k, ";", 0x27, false, false); AddKey(k, "semicolon", 0x27, false, false);
            AddKey(k, "'", 0x28, false, false); AddKey(k, "apostrophe", 0x28, false, false);
            AddKey(k, "`", 0x29, false, false); AddKey(k, "~", 0x29, false, false);
            AddKey(k, "grave", 0x29, false, false); AddKey(k, "tilde", 0x29, false, false);
            AddKey(k, "shift", 0x2A, false, false); AddKey(k, "lshift", 0x2A, false, false);
            AddKey(k, "\\", 0x2B, false, false); AddKey(k, "backslash", 0x2B, false, false);
            AddKey(k, "z", 0x2C, false, false); AddKey(k, "x", 0x2D, false, false); AddKey(k, "c", 0x2E, false, false);
            AddKey(k, "v", 0x2F, false, false); AddKey(k, "b", 0x30, false, false); AddKey(k, "n", 0x31, false, false);
            AddKey(k, "m", 0x32, false, false);
            AddKey(k, ",", 0x33, false, false); AddKey(k, "comma", 0x33, false, false);
            AddKey(k, ".", 0x34, false, false); AddKey(k, "period", 0x34, false, false);
            AddKey(k, "/", 0x35, false, false); AddKey(k, "slash", 0x35, false, false);
            AddKey(k, "rshift", 0x36, false, false);
            AddKey(k, "alt", 0x38, false, false); AddKey(k, "lalt", 0x38, false, false);
            AddKey(k, "space", 0x39, false, false);
            AddKey(k, "capslock", 0x3A, false, false);
            AddKey(k, "f1", 0x3B, false, false); AddKey(k, "f2", 0x3C, false, false); AddKey(k, "f3", 0x3D, false, false);
            AddKey(k, "f4", 0x3E, false, false); AddKey(k, "f5", 0x3F, false, false); AddKey(k, "f6", 0x40, false, false);
            AddKey(k, "f7", 0x41, false, false); AddKey(k, "f8", 0x42, false, false); AddKey(k, "f9", 0x43, false, false);
            AddKey(k, "f10", 0x44, false, false); AddKey(k, "f11", 0x57, false, false); AddKey(k, "f12", 0x58, false, false);
            AddKey(k, "numlock", 0x45, false, false); AddKey(k, "scrolllock", 0x46, false, false);
            AddKey(k, "numpad7", 0x47, false, false); AddKey(k, "numpad8", 0x48, false, false); AddKey(k, "numpad9", 0x49, false, false);
            AddKey(k, "numpad-", 0x4A, false, false); AddKey(k, "numpad4", 0x4B, false, false); AddKey(k, "numpad5", 0x4C, false, false);
            AddKey(k, "numpad6", 0x4D, false, false); AddKey(k, "numpad+", 0x4E, false, false); AddKey(k, "numpad1", 0x4F, false, false);
            AddKey(k, "numpad2", 0x50, false, false); AddKey(k, "numpad3", 0x51, false, false); AddKey(k, "numpad0", 0x52, false, false);
            AddKey(k, "numpad.", 0x53, false, false);
            // extended keys
            AddKey(k, "up", 0x48, true, false); AddKey(k, "down", 0x50, true, false);
            AddKey(k, "left", 0x4B, true, false); AddKey(k, "right", 0x4D, true, false);
            AddKey(k, "insert", 0x52, true, false); AddKey(k, "delete", 0x53, true, false);
            AddKey(k, "home", 0x47, true, false); AddKey(k, "end", 0x4F, true, false);
            AddKey(k, "pageup", 0x49, true, false); AddKey(k, "pagedown", 0x51, true, false);
            AddKey(k, "win", 0x5B, true, false); AddKey(k, "lwin", 0x5B, true, false); AddKey(k, "rwin", 0x5C, true, false);
            AddKey(k, "numpadenter", 0x1C, true, false);
            _keys = k;

            Dictionary<char, KeyDef> c = new Dictionary<char, KeyDef>();
            string lower = "abcdefghijklmnopqrstuvwxyz";
            foreach (char ch in lower) { KeyDef d = k[ch.ToString()]; c[ch] = d; c[char.ToUpperInvariant(ch)] = new KeyDef(d.Scan, false, true); }
            string digits = "1234567890"; string shiftedDigits = "!@#$%^&*()";
            for (int i = 0; i < digits.Length; i++) { c[digits[i]] = k[digits[i].ToString()]; c[shiftedDigits[i]] = new KeyDef(k[digits[i].ToString()].Scan, false, true); }
            c[' '] = k["space"]; c['\t'] = k["tab"]; c['\n'] = k["enter"];
            c['-'] = k["-"]; c['_'] = new KeyDef(0x0C, false, true);
            c['='] = k["="]; c['+'] = new KeyDef(0x0D, false, true);
            c['['] = k["["]; c['{'] = new KeyDef(0x1A, false, true);
            c[']'] = k["]"]; c['}'] = new KeyDef(0x1B, false, true);
            c['\\'] = k["\\"]; c['|'] = new KeyDef(0x2B, false, true);
            c[';'] = k[";"]; c[':'] = new KeyDef(0x27, false, true);
            c['\''] = k["'"]; c['"'] = new KeyDef(0x28, false, true);
            c[','] = k[","]; c['<'] = new KeyDef(0x33, false, true);
            c['.'] = k["."]; c['>'] = new KeyDef(0x34, false, true);
            c['/'] = k["/"]; c['?'] = new KeyDef(0x35, false, true);
            c['`'] = k["`"]; c['~'] = new KeyDef(0x29, false, true);
            _chars = c;
        }

        static void TapScan(ushort scan, bool extended)
        {
            INPUT[] a = new INPUT[2];
            a[0].type = INPUT_KEYBOARD; a[0].u.ki.wVk = 0; a[0].u.ki.wScan = scan;
            a[0].u.ki.dwFlags = KEYEVENTF_SCANCODE | (extended ? KEYEVENTF_EXTENDEDKEY : 0);
            a[1] = a[0]; a[1].u.ki.dwFlags |= KEYEVENTF_KEYUP;
            SendInput(2, a, Marshal.SizeOf(typeof(INPUT)));
        }

        static void KeyEvent(KeyDef d, bool down)
        {
            INPUT inp = new INPUT();
            inp.type = INPUT_KEYBOARD;
            inp.u.ki.wVk = 0;
            inp.u.ki.wScan = d.Scan;
            inp.u.ki.dwFlags = KEYEVENTF_SCANCODE | (down ? 0u : KEYEVENTF_KEYUP) | (d.Extended ? KEYEVENTF_EXTENDEDKEY : 0u);
            SendInput(1, new INPUT[] { inp }, Marshal.SizeOf(typeof(INPUT)));
        }

        static KeyDef GetKey(string name)
        {
            BuildMaps();
            string n = name.Trim().ToLowerInvariant();
            KeyDef d;
            if (_keys.TryGetValue(n, out d)) return d;
            if (n.Length == 1)
            {
                KeyDef cd;
                if (_chars.TryGetValue(n[0], out cd)) return cd;
            }
            throw new ArgumentException("Unknown key: " + name);
        }

        public static void PressKey(string name, int holdMs)
        {
            KeyDef d = GetKey(name);
            KeyDef shift = new KeyDef(0x2A, false, false);
            if (d.Shift) { KeyEvent(shift, true); Thread.Sleep(15); }
            KeyEvent(d, true); Thread.Sleep(holdMs); KeyEvent(d, false);
            if (d.Shift) { Thread.Sleep(15); KeyEvent(shift, false); }
            Thread.Sleep(20);
        }

        public static void PressCombo(string combo)
        {
            BuildMaps();
            string[] parts = combo.ToLowerInvariant().Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;
            KeyDef[] defs = new KeyDef[parts.Length];
            for (int i = 0; i < parts.Length; i++) defs[i] = GetKey(parts[i]);
            for (int i = 0; i < defs.Length; i++) { KeyEvent(defs[i], true); Thread.Sleep(25); }
            Thread.Sleep(45);
            for (int i = defs.Length - 1; i >= 0; i--) { KeyEvent(defs[i], false); Thread.Sleep(25); }
            Thread.Sleep(30);
        }

        static void UnicodeEvent(char ch, bool down)
        {
            INPUT inp = new INPUT();
            inp.type = INPUT_KEYBOARD;
            inp.u.ki.wVk = 0;
            inp.u.ki.wScan = ch;
            inp.u.ki.dwFlags = KEYEVENTF_UNICODE | (down ? 0u : KEYEVENTF_KEYUP);
            SendInput(1, new INPUT[] { inp }, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void TypeText(string text, int delayMs)
        {
            BuildMaps();
            KeyDef shift = new KeyDef(0x2A, false, false);
            if (text == null) return;
            foreach (char ch in text)
            {
                if (ch == '\r') continue;
                KeyDef d;
                if (_chars.TryGetValue(ch, out d))
                {
                    if (d.Shift) { KeyEvent(shift, true); Thread.Sleep(10); }
                    KeyEvent(d, true); Thread.Sleep(15); KeyEvent(d, false);
                    if (d.Shift) { Thread.Sleep(10); KeyEvent(shift, false); }
                }
                else
                {
                    UnicodeEvent(ch, true); Thread.Sleep(10); UnicodeEvent(ch, false);
                }
                Thread.Sleep(delayMs);
            }
        }

        // ---------------- mouse ----------------

        public static void MouseMoveAbs(int x, int y)
        {
            int sw = Screen.PrimaryScreen.Bounds.Width;
            int sh = Screen.PrimaryScreen.Bounds.Height;
            int ax = (int)Math.Round(x * 65535.0 / (sw - 1));
            int ay = (int)Math.Round(y * 65535.0 / (sh - 1));
            INPUT inp = new INPUT();
            inp.type = INPUT_MOUSE;
            inp.u.mi.dx = ax; inp.u.mi.dy = ay;
            inp.u.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE;
            SendInput(1, new INPUT[] { inp }, Marshal.SizeOf(typeof(INPUT)));
            SetCursorPos(x, y);
        }

        static void MouseButton(string button, bool down)
        {
            INPUT inp = new INPUT();
            inp.type = INPUT_MOUSE;
            string b = (button ?? "left").ToLowerInvariant();
            if (b == "right") inp.u.mi.dwFlags = down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP;
            else if (b == "middle") inp.u.mi.dwFlags = down ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP;
            else inp.u.mi.dwFlags = down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP;
            SendInput(1, new INPUT[] { inp }, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void Click(int x, int y, string button, int clicks, int holdMs)
        {
            MouseMoveAbs(x, y);
            Thread.Sleep(60);
            for (int i = 0; i < Math.Max(1, clicks); i++)
            {
                MouseButton(button, true); Thread.Sleep(holdMs); MouseButton(button, false);
                Thread.Sleep(70);
            }
        }

        public static void Scroll(int amount)
        {
            INPUT inp = new INPUT();
            inp.type = INPUT_MOUSE;
            inp.u.mi.mouseData = (uint)(amount * 120);
            inp.u.mi.dwFlags = MOUSEEVENTF_WHEEL;
            SendInput(1, new INPUT[] { inp }, Marshal.SizeOf(typeof(INPUT)));
        }

        // ---------------- capture ----------------

        public static string CaptureScreen(int x, int y, int w, int h, string path)
        {
            using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(x, y, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                bmp.Save(path, ImageFormat.Png);
            }
            return path;
        }

        // Captures a window even when it is covered by other windows (PrintWindow, PW_RENDERFULLCONTENT).
        public static bool CaptureWindowPrint(IntPtr hWnd, string path)
        {
            RECT r;
            if (!GetWindowRect(hWnd, out r)) return false;
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            if (w <= 0 || h <= 0) return false;
            bool ok;
            using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IntPtr hdc = g.GetHdc();
                ok = PrintWindow(hWnd, hdc, 2);
                g.ReleaseHdc(hdc);
                bmp.Save(path, ImageFormat.Png);
            }
            return ok;
        }

        // ---- background (window-message) input: no foreground focus, no real cursor movement ----
        // Works only for games that read window messages (many Unity games ignore these).

        static int VkFromName(string name)
        {
            string n = name.Trim().ToLowerInvariant();
            if (n.Length == 1)
            {
                char c = n[0];
                if (c >= 'a' && c <= 'z') return 0x41 + (c - 'a');
                if (c >= '0' && c <= '9') return 0x30 + (c - '0');
            }
            switch (n)
            {
                case "enter": case "return": return 0x0D;
                case "esc": case "escape": return 0x1B;
                case "space": return 0x20;
                case "tab": return 0x09;
                case "backspace": return 0x08;
                case "shift": return 0x10;
                case "ctrl": case "control": return 0x11;
                case "alt": return 0x12;
                case "~": case "`": case "grave": case "tilde": return 0xC0;
                case "up": return 0x26; case "down": return 0x28; case "left": return 0x25; case "right": return 0x27;
                case "home": return 0x24; case "end": return 0x23; case "pageup": return 0x21; case "pagedown": return 0x22;
                case "insert": return 0x2D; case "delete": return 0x2E;
                case "f1": return 0x70; case "f2": return 0x71; case "f3": return 0x72; case "f4": return 0x73;
                case "f5": return 0x74; case "f6": return 0x75; case "f7": return 0x76; case "f8": return 0x77;
                case "f9": return 0x78; case "f10": return 0x79; case "f11": return 0x7A; case "f12": return 0x7B;
                case "-": return 0xBD; case "=": return 0xBB; case "[": return 0xDB; case "]": return 0xDD;
                case "\\": return 0xDC; case ";": return 0xBA; case "'": return 0xDE; case ",": return 0xBC;
                case ".": return 0xBE; case "/": return 0xBF;
            }
            throw new ArgumentException("Unknown key for background input: " + name);
        }

        public static void PostKey(IntPtr hWnd, string keyName)
        {
            const uint WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_CHAR = 0x0102;
            int vk = VkFromName(keyName);
            uint scan = MapVirtualKey((uint)vk, 0);
            IntPtr lpDown = (IntPtr)(1 | ((int)scan << 16));
            IntPtr lpUp = (IntPtr)(1 | ((int)scan << 16) | (1 << 30) | unchecked((int)0x80000000));
            PostMessage(hWnd, WM_KEYDOWN, (IntPtr)vk, lpDown);
            Thread.Sleep(25);
            PostMessage(hWnd, WM_CHAR, (IntPtr)vk, lpDown);
            Thread.Sleep(25);
            PostMessage(hWnd, WM_KEYUP, (IntPtr)vk, lpUp);
            Thread.Sleep(30);
        }

        public static void PostText(IntPtr hWnd, string text, int delayMs)
        {
            const uint WM_CHAR = 0x0102;
            foreach (char ch in text)
            {
                PostMessage(hWnd, WM_CHAR, (IntPtr)ch, (IntPtr)1);
                Thread.Sleep(Math.Max(5, delayMs));
            }
        }

        public static void PostClick(IntPtr hWnd, int clientX, int clientY, bool right)
        {
            const uint WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202;
            const uint WM_RBUTTONDOWN = 0x0204, WM_RBUTTONUP = 0x0205;
            IntPtr lp = (IntPtr)((clientY << 16) | (clientX & 0xFFFF));
            PostMessage(hWnd, WM_MOUSEMOVE, IntPtr.Zero, lp);
            Thread.Sleep(30);
            PostMessage(hWnd, right ? WM_RBUTTONDOWN : WM_LBUTTONDOWN, (IntPtr)1, lp);
            Thread.Sleep(40);
            PostMessage(hWnd, right ? WM_RBUTTONUP : WM_LBUTTONUP, IntPtr.Zero, lp);
        }

        public static bool MoveResize(IntPtr hWnd, int x, int y, int w, int h)
        {
            const uint SWP_NOZORDER = 0x0004;
            const uint SWP_NOACTIVATE = 0x0010;
            uint flags = SWP_NOZORDER | SWP_NOACTIVATE;
            if (w <= 0) flags |= 0x0001; // SWP_NOSIZE
            if (h <= 0) flags |= 0x0001;
            return SetWindowPos(hWnd, IntPtr.Zero, x, y, w, h, flags);
        }

        // ---------------- safety ----------------

        public static bool EmergencyPressed()
        {
            // Ctrl+Alt+Q
            return ((GetAsyncKeyState(0x11) & 0x8000) != 0) && ((GetAsyncKeyState(0x12) & 0x8000) != 0) && ((GetAsyncKeyState(0x51) & 0x8000) != 0);
        }
    }
}
'@
}

[void][GameBot.Native]::MakeDPIAware()

function Get-GBWindow {
    <# Lists visible top-level windows, optionally filtered by process name / title / handle. #>
    param(
        [string]$Process,
        [string]$Title,
        [IntPtr]$Handle = [IntPtr]::Zero
    )
    $wins = [GameBot.Native]::GetWindows()
    foreach ($w in $wins) {
        if ($Handle -ne [IntPtr]::Zero -and $w.Handle -ne $Handle) { continue }
        if ($Process -and ($w.ProcessName -notmatch $Process)) { continue }
        if ($Title -and ($w.Title -notmatch $Title)) { continue }
        $w
    }
}

function Resolve-GBWindow {
    param(
        [string]$Process,
        [string]$Title,
        [IntPtr]$Handle = [IntPtr]::Zero
    )
    $candidates = @(Get-GBWindow -Process $Process -Title $Title -Handle $Handle)
    if ($candidates.Count -eq 0) {
        throw "GameBot: window not found (process='$Process', title='$Title')."
    }
    $candidates | Sort-Object { $_.Width * $_.Height } -Descending | Select-Object -First 1
}

function Focus-GBWindow {
    <# Brings a window to the foreground and returns it. #>
    param(
        [string]$Process = 'Tyranny',
        [string]$Title,
        [IntPtr]$Handle = [IntPtr]::Zero
    )
    $w = Resolve-GBWindow -Process $Process -Title $Title -Handle $Handle
    [void][GameBot.Native]::Focus($w.Handle)
    Start-Sleep -Milliseconds 150
    $w
}

function Send-GBKey {
    <# Sends a key or combo, e.g. 'enter', '~', 'ctrl+shift+esc'. #>
    param([Parameter(Mandatory)][string]$Keys, [int]$HoldMs = 40)
    [GameBot.Native]::PressCombo($Keys)
}

function Send-GBText {
    <# Types text using US scancodes (fallback: unicode events). #>
    param([Parameter(Mandatory)][string]$Text, [int]$DelayMs = 15)
    [GameBot.Native]::TypeText($Text, $DelayMs)
}

function Move-GBMouse {
    param([Parameter(Mandatory)][int]$X, [Parameter(Mandatory)][int]$Y)
    [GameBot.Native]::MouseMoveAbs($X, $Y)
}

function Invoke-GBClick {
    param(
        [Parameter(Mandatory)][int]$X,
        [Parameter(Mandatory)][int]$Y,
        [ValidateSet('left', 'right', 'middle')][string]$Button = 'left',
        [switch]$DoubleClick,
        [int]$HoldMs = 30
    )
    [GameBot.Native]::Click($X, $Y, $Button, [int][bool]$DoubleClick + 1, $HoldMs)
}

function Send-GBScroll {
    param([Parameter(Mandatory)][int]$Amount)
    [GameBot.Native]::Scroll($Amount)
}

function Set-GBWindowRect {
    <# Moves/resizes a window (pass -Width/-Height 0 to keep the current size). #>
    param(
        [string]$Process = 'Tyranny',
        [string]$Title,
        [IntPtr]$Handle = [IntPtr]::Zero,
        [int]$X = 0,
        [int]$Y = 0,
        [int]$Width = 0,
        [int]$Height = 0
    )
    $w = Resolve-GBWindow -Process $Process -Title $Title -Handle $Handle
    [void][GameBot.Native]::MoveResize($w.Handle, $X, $Y, $Width, $Height)
    Start-Sleep -Milliseconds 250
    Resolve-GBWindow -Handle $w.Handle
}

function Save-GBScreenshot {
    <# Captures the primary screen, or a window's rectangle when -Process/-Title is given. -PrintWindow captures occluded windows too. #>
    param(
        [string]$Path,
        [string]$Process,
        [string]$Title,
        [switch]$FullScreen,
        [switch]$PrintWindow
    )
    if (-not $Path) {
        $dir = Join-Path $script:BotRoot 'shots'
        $Path = Join-Path $dir ('shot-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.png')
    }
    $full = [System.IO.Path]::GetFullPath($Path)
    $dir = Split-Path -Parent $full
    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }

    $x = 0; $y = 0; $w = 0; $h = 0
    if ($PrintWindow -and ($Process -or $Title)) {
        $win = Resolve-GBWindow -Process $Process -Title $Title
        [void][GameBot.Native]::CaptureWindowPrint($win.Handle, $full)
        return $full
    }
    if (-not $FullScreen -and ($Process -or $Title)) {
        $win = Resolve-GBWindow -Process $Process -Title $Title
        $x = $win.X; $y = $win.Y; $w = $win.Width; $h = $win.Height
    }
    if ($w -le 0 -or $h -le 0) {
        $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $x = $bounds.X; $y = $bounds.Y; $w = $bounds.Width; $h = $bounds.Height
    }
    [void][GameBot.Native]::CaptureScreen($x, $y, $w, $h, $full)
    return $full
}

function Test-GBEmergencyStop {
    <# True when the user holds Ctrl+Alt+Q or a stop.flag file exists next to the bot. #>
    if ([GameBot.Native]::EmergencyPressed()) { return $true }
    if (Test-Path (Join-Path $script:BotRoot 'stop.flag')) { return $true }
    return $false
}

function Get-GBSteamExe {
    $candidates = @()
    try {
        $reg = Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue
        if ($reg -and $reg.SteamExe) { $candidates += ($reg.SteamExe -replace '/', '\') }
        if ($reg -and $reg.SteamPath) { $candidates += (Join-Path ($reg.SteamPath -replace '/', '\') 'steam.exe') }
    } catch { }
    $candidates += (Join-Path $env:LOCALAPPDATA 'Programs\Steam\steam.exe')
    $candidates += 'C:\Program Files (x86)\Steam\steam.exe'
    $candidates += 'C:\Program Files\Steam\steam.exe'
    foreach ($c in $candidates) { if ($c -and (Test-Path $c)) { return $c } }
    $cmd = Get-Command steam.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    throw 'GameBot: steam.exe not found.'
}

function Send-GBBackgroundKey {
    <# Experimental: posts WM_KEYDOWN/UP + WM_CHAR directly to a window (no focus, no real keyboard). #>
    param([string]$Process = 'Tyranny', [string]$Title, [IntPtr]$Handle = [IntPtr]::Zero, [Parameter(Mandatory)][string]$Keys)
    $w = Resolve-GBWindow -Process $Process -Title $Title -Handle $Handle
    [GameBot.Native]::PostKey($w.Handle, $Keys)
}

function Send-GBBackgroundText {
    <# Experimental: posts WM_CHAR for every character directly to a window. #>
    param([string]$Process = 'Tyranny', [string]$Title, [IntPtr]$Handle = [IntPtr]::Zero, [Parameter(Mandatory)][string]$Text, [int]$DelayMs = 20)
    $w = Resolve-GBWindow -Process $Process -Title $Title -Handle $Handle
    [GameBot.Native]::PostText($w.Handle, $Text, $DelayMs)
}

function Invoke-GBBackgroundClick {
    <# Experimental: posts mouse messages (client coordinates) directly to a window. #>
    param([string]$Process = 'Tyranny', [string]$Title, [IntPtr]$Handle = [IntPtr]::Zero, [Parameter(Mandatory)][int]$X, [Parameter(Mandatory)][int]$Y, [switch]$Right)
    $w = Resolve-GBWindow -Process $Process -Title $Title -Handle $Handle
    [GameBot.Native]::PostClick($w.Handle, $X, $Y, [bool]$Right)
}

function Invoke-GBConsoleCommand {
    <# Types a command into an already-open in-game console and presses Enter. #>
    param(
        [Parameter(Mandatory)][string]$Command,
        [int]$DelayMs = 250
    )
    Send-GBText -Text $Command
    Start-Sleep -Milliseconds 120
    Send-GBKey -Keys 'enter'
    Start-Sleep -Milliseconds $DelayMs
}

function Get-GBBridgeDir {
    <# Folder of the TyrannyBotBridge file bridge (BepInEx plugin installed in the game folder). #>
    param([string]$GameDir = 'C:\Users\kawai\AppData\Local\Programs\Steam\steamapps\common\Tyranny')
    Join-Path $GameDir 'BepInEx\plugins\TyrannyBotBridge\bridge'
}

function Invoke-GBBridge {
    <# Sends one command to the in-game TyrannyBotBridge plugin and returns its parsed JSON result. #>
    param(
        [Parameter(Mandatory)][string]$Command,
        [int]$TimeoutMs = 20000,
        [string]$BridgeDir = (Get-GBBridgeDir)
    )
    if (-not (Test-Path $BridgeDir)) { throw "TyrannyBotBridge bridge folder not found: $BridgeDir (is BepInEx + TyrannyBotBridge.dll installed?)" }
    $cmdFile = Join-Path $BridgeDir 'command.txt'
    $resFile = Join-Path $BridgeDir 'result.json'
    if (Test-Path $resFile) { Remove-Item $resFile -Force -ErrorAction SilentlyContinue }
    $tmp = Join-Path $BridgeDir 'command.tmp'
    [System.IO.File]::WriteAllText($tmp, $Command, (New-Object System.Text.UTF8Encoding($false)))
    Move-Item -Path $tmp -Destination $cmdFile -Force
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $TimeoutMs) {
        if (Test-Path $resFile) {
            try {
                $raw = [System.IO.File]::ReadAllText($resFile, [System.Text.Encoding]::UTF8)
                if ($raw.Trim().Length -gt 0) { return ($raw | ConvertFrom-Json) }
            } catch { }
        }
        Start-Sleep -Milliseconds 100
    }
    throw "TyrannyBotBridge timed out after $TimeoutMs ms (command: $Command)"
}

function Invoke-GBScript {
    <# Runs a JSON bot script. See gamebot/README.md for the step reference. #>
    param([Parameter(Mandatory)][string]$Path)

    $resolved = (Resolve-Path $Path).Path
    $scriptDir = Split-Path -Parent $resolved
    $json = Get-Content -Raw -Encoding UTF8 $resolved | ConvertFrom-Json
    $steps = @($json.steps)
    Write-Host "[bot] script: $($json.name) ($($steps.Count) steps)"
    $index = 0
    foreach ($step in $steps) {
        $index++
        if (Test-GBEmergencyStop) {
            Write-Warning "[bot] emergency stop requested (Ctrl+Alt+Q or stop.flag) - aborted at step $index."
            break
        }
        $action = ([string]$step.action).ToLowerInvariant()
        try {
            switch ($action) {
                'log' { Write-Host "[bot] $($step.message)" }
                'sleep' { Start-Sleep -Milliseconds ([int]$step.ms) }
                'launch' {
                    $p = $step.path
                    $a = @($step.args)
                    if (-not $p) { throw 'launch: missing path' }
                    if ($a.Count -gt 0) { Start-Process -FilePath $p -ArgumentList $a } else { Start-Process -FilePath $p }
                    Write-Host "[bot] launched: $p $($a -join ' ')"
                }
                'launch_steam_app' {
                    # steam://rungameid works when the Steam client is already running.
                    Start-Process ("steam://rungameid/" + [string]$step.app_id)
                    Write-Host "[bot] Steam app launched: steam://rungameid/$($step.app_id)"
                }
                'wait_window' {
                    $timeout = if ($step.timeout_ms) { [int]$step.timeout_ms } else { 30000 }
                    $sw = [System.Diagnostics.Stopwatch]::StartNew()
                    $found = $null
                    while ($sw.ElapsedMilliseconds -lt $timeout) {
                        $found = @(Get-GBWindow -Process $step.process -Title $step.title) | Select-Object -First 1
                        if ($found) { break }
                        Start-Sleep -Milliseconds 500
                    }
                    if (-not $found) { throw "wait_window timed out after $timeout ms (process='$($step.process)', title='$($step.title)')" }
                    Write-Host "[bot] window found: $($found.ProcessName) - $($found.Title)"
                }
                'focus' { [void](Focus-GBWindow -Process $step.process -Title $step.title) }
                'key' { Send-GBKey -Keys ([string]$step.keys) }
                'type' {
                    $d = if ($step.delay_ms -ne $null) { [int]$step.delay_ms } else { 15 }
                    Send-GBText -Text ([string]$step.text) -DelayMs $d
                }
                'click' {
                    $btn = if ($step.button) { [string]$step.button } else { 'left' }
                    $dc = ($step.double -eq $true)
                    Invoke-GBClick -X ([int]$step.x) -Y ([int]$step.y) -Button $btn -DoubleClick:$dc
                }
                'move' { Move-GBMouse -X ([int]$step.x) -Y ([int]$step.y) }
                'scroll' { Send-GBScroll -Amount ([int]$step.amount) }
                'screenshot' {
                    $p = if ($step.path) { Join-Path $scriptDir ([string]$step.path) } else { $null }
                    $full = ($step.fullscreen -eq $true)
                    $file = Save-GBScreenshot -Path $p -Process $step.process -Title $step.title -FullScreen:$full
                    Write-Host "[bot] screenshot: $file"
                }
                'open_console' { Send-GBKey -Keys '~'; Start-Sleep -Milliseconds 350 }
                'close_console' { Send-GBKey -Keys '~'; Start-Sleep -Milliseconds 250 }
                'console' { Invoke-GBConsoleCommand -Command ([string]$step.command) }
                'wait' {
                    # wait until a window matching process/title exists (no throw)
                    $timeout = if ($step.timeout_ms) { [int]$step.timeout_ms } else { 30000 }
                    $sw = [System.Diagnostics.Stopwatch]::StartNew()
                    while ($sw.ElapsedMilliseconds -lt $timeout) {
                        $f = @(Get-GBWindow -Process $step.process -Title $step.title) | Select-Object -First 1
                        if ($f) { break }
                        Start-Sleep -Milliseconds 500
                    }
                }
                default { throw "unknown action '$action'" }
            }
        } catch {
            Write-Warning "[bot] step $index ($action) failed: $($_.Exception.Message)"
            throw
        }
    }
    Write-Host "[bot] script finished."
}

Export-ModuleMember -Function *-GB*

