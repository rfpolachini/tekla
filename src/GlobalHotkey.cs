using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Tekla
{
    public class GlobalHotkey : IDisposable
    {
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_SPACE = 0x20;

        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 0x544B; // "TK"

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private IntPtr _hwnd;
        private HwndSource _source;
        private bool _registered;
        private Action _callback;

        public bool IsRegistered { get { return _registered; } }

        public bool Register(Window window, uint modifiers, uint virtualKey, Action onPressed)
        {
            Unregister();
            _callback = onPressed;

            WindowInteropHelper helper = new WindowInteropHelper(window);
            _hwnd = helper.EnsureHandle();
            _source = HwndSource.FromHwnd(_hwnd);
            if (_source != null)
            {
                _source.AddHook(WndProc);
            }

            _registered = RegisterHotKey(_hwnd, HOTKEY_ID, modifiers | MOD_NOREPEAT, virtualKey);
            return _registered;
        }

        public void Unregister()
        {
            if (_registered && _hwnd != IntPtr.Zero)
            {
                UnregisterHotKey(_hwnd, HOTKEY_ID);
                _registered = false;
            }
            if (_source != null)
            {
                _source.RemoveHook(WndProc);
                _source = null;
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                handled = true;
                if (_callback != null)
                {
                    _callback();
                }
            }
            return IntPtr.Zero;
        }

        public static string FormatHotkey(uint modifiers, uint vk)
        {
            List<string> parts = new List<string>();
            if ((modifiers & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((modifiers & MOD_ALT) != 0) parts.Add("Alt");
            if ((modifiers & MOD_SHIFT) != 0) parts.Add("Shift");
            if ((modifiers & MOD_WIN) != 0) parts.Add("Win");

            Key key = KeyInterop.KeyFromVirtualKey((int)vk);
            parts.Add(FormatKeyName(key));
            return string.Join(" + ", parts.ToArray());
        }

        private static string FormatKeyName(Key key)
        {
            if (key == Key.Space) return "Espaço";
            if (key == Key.Return) return "Enter";
            if (key == Key.Tab) return "Tab";
            if (key == Key.Back) return "Backspace";
            if (key == Key.Oem3) return "'";
            if (key >= Key.D0 && key <= Key.D9) return ((int)(key - Key.D0)).ToString();
            return key.ToString();
        }

        public void Dispose()
        {
            Unregister();
        }
    }
}
