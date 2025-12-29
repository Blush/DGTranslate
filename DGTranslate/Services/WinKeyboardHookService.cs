using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using Core;
using Core.Input;

namespace DGTranslate.Services;

public sealed class WinKeyboardHookService : IHotkeyService, IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int VK_LCONTROL = 0xA2;
    private const int VK_RCONTROL = 0xA3;
    private const int VK_CONTROL = 0x11;

    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId = IntPtr.Zero;
    private Action? _doubleCtrlCallback;

    private DateTime _lastCtrlPress = DateTime.MinValue;
    private bool _ctrlWaiting = false;

    public WinKeyboardHookService()
    {
        _proc = HookCallback;
        _hookId = SetHook(_proc);
    }

    public void Register(Hotkey key, Action callback)
    {
        // В данной реализации мы игнорируем переданный Hotkey и всегда слушаем Double Ctrl,
        // так как это специфичное требование задачи.
        // В будущем можно сделать более гибко.
        _doubleCtrlCallback = callback;
    }

    public void UnregisterAll()
    {
        _doubleCtrlCallback = null;
    }

    private IntPtr SetHook(LowLevelKeyboardProc proc)
    {
        using (Process curProcess = Process.GetCurrentProcess())
        using (ProcessModule curModule = curProcess.MainModule!)
        {
            return SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(curModule.ModuleName), 0);
        }
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
        {
            // Извлекаем данные о нажатии
            var kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            int vkCode = (int)kbd.vkCode;
            
            // Проверяем, не является ли это автоповтором (флаг LLKHF_INJECTED нам не важен, 
            // а вот бит 30 в обычном lParam важен, но в KBDLLHOOKSTRUCT его нет напрямую, 
            // там есть время и доп. инфо. 
            // В LL хуке автоповтор генерирует новые сообщения.)
            
            bool isCtrl = vkCode == VK_LCONTROL || vkCode == VK_RCONTROL || vkCode == VK_CONTROL;

            if (isCtrl)
            {
                var now = DateTime.UtcNow;
                var diff = (now - _lastCtrlPress).TotalMilliseconds;

                // Для предотвращения срабатывания от автоповтора при долгом зажатии, 
                // мы можем проверять время. Между автоповторами обычно ~30-50мс.
                // Но лучше просто игнорировать, если diff слишком мал (например < 100мс), 
                // хотя человек может быстро нажать.
                
                if (diff > 50 && diff < 500 && _ctrlWaiting)
                {
                    _ctrlWaiting = false;
                    _lastCtrlPress = DateTime.MinValue;

                    if (_doubleCtrlCallback != null)
                    {
                        Dispatcher.UIThread.Post(() => _doubleCtrlCallback());
                    }
                }
                else
                {
                    _ctrlWaiting = true;
                    _lastCtrlPress = now;
                }
            }
            else
            {
                _ctrlWaiting = false;
                _lastCtrlPress = DateTime.MinValue;
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    public void Dispose()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);
}
