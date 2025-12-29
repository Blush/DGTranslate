using System;
using System.Runtime.InteropServices;
using System.Threading;
using Core;

namespace DGTranslate.Services;

/// <summary>
/// Эмуляция нажатий клавиш. В MVP нам нужен только Ctrl+C для копирования.
/// </summary>
public sealed class WinInputService : IInputService
{
    // VK_* коды
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_C = 0x43;

    // SendInput constants
    private const int INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    /// <summary>
    /// Нажимает Ctrl+C (Ctrl down -> C down -> C up -> Ctrl up) с маленькими задержками.
    /// </summary>
    public void SendCtrlC()
    {
        // Небольшая защита: если активное окно успело переключиться — микрозадержка.
        // При желании можно убрать/сделать настраиваемой.
        Thread.Sleep(5);

        // Ctrl down
        KeyDown(VK_CONTROL);
        // C down
        KeyDown(VK_C);
        // C up
        KeyUp(VK_C);
        // Ctrl up
        KeyUp(VK_CONTROL);

        // Дадим целевому приложению обработать горячую клавишу
        Thread.Sleep(30);
    }

    // --- низкоуровневые помощники ---

    private static void KeyDown(ushort vk) => SendKey(vk, keyUp: false);
    private static void KeyUp(ushort vk) => SendKey(vk, keyUp: true);

    private static void SendKey(ushort vk, bool keyUp)
    {
        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };

        // На x64 размер структуры INPUT составляет 40 байт, на x86 - 28 байт.
        // Использование Marshal.SizeOf<INPUT>() корректно вычисляет это значение.
        int size = Marshal.SizeOf<INPUT>();
        if (SendInput(1, [input], size) == 0)
        {
            var error = Marshal.GetLastWin32Error();
            throw new System.ComponentModel.Win32Exception(error, $"SendInput failed with error {error}. Size: {size}");
        }
    }

    // --- P/Invoke ---

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public int type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}