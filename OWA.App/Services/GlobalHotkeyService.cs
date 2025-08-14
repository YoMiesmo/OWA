// OWA.App/Services/GlobalHotkeyService.cs
#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Interop;

namespace OWA.App.Services
{
    public sealed class GlobalHotkeyService : IDisposable
    {
        private HwndSource? _source;
        private readonly Dictionary<int, (uint modifiers, uint vk)> _registered = new();
        private int _nextId = 1;

        private GlobalHotkeyService() { }

        public static GlobalHotkeyService CreateAndInitialize()
        {
            var svc = new GlobalHotkeyService();
            var parameters = new HwndSourceParameters("OWA_HotkeysHost")
            {
                WindowStyle = 0, // evitar CS0266 (no usamos 0x80000000)
                Width = 0,
                Height = 0,
                PositionX = 0,
                PositionY = 0
            };
            svc._source = new HwndSource(parameters);
            svc._source.AddHook(svc.WndProc);
            return svc;
        }

        public event EventHandler<string>? HotkeyPressed;

        public void RegisterFromString(string chord)
        {
            if (!Regex.IsMatch(chord, @"^Ctrl\+Alt\+[A-Za-z0-9]{1,3}$"))
                throw new ArgumentException("Formato inválido. Ej: Ctrl+Alt+F12", nameof(chord));

            var key = chord.Split('+')[^1].ToUpperInvariant();
            uint vk = key switch { "F9" => 0x78, "F10" => 0x79, "F12" => 0x7B, _ => throw new NotSupportedException("Solo F9/F10/F12") };
            const uint MOD_CONTROL = 0x0002, MOD_ALT = 0x0001;

            var id = _nextId++;
            if (!RegisterHotKey(_source!.Handle, id, MOD_CONTROL | MOD_ALT, vk))
                throw new InvalidOperationException($"No se pudo registrar {chord}");

            _registered[id] = (MOD_CONTROL | MOD_ALT, vk);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (_registered.TryGetValue(id, out var pair))
                {
                    string name = pair.vk switch { 0x78 => "Ctrl+Alt+F9", 0x79 => "Ctrl+Alt+F10", 0x7B => "Ctrl+Alt+F12", _ => "Desconocido" };
                    HotkeyPressed?.Invoke(this, name);
                }
                handled = true;
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            foreach (var kv in _registered)
                UnregisterHotKey(_source!.Handle, kv.Key);
            _registered.Clear();
            _source?.Dispose();
        }

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    }
}
