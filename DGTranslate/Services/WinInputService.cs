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
    private const ushort VK_SHIFT = 0x10;
    private const ushort VK_LEFT = 0x25;
    private const ushort VK_RIGHT = 0x27;
    private const ushort VK_HOME = 0x24;
    private const ushort VK_END = 0x23;
    private const ushort VK_INSERT = 0x2D;
    private const ushort VK_BACK = 0x08;
    private const ushort VK_C = 0x43;
    private const ushort VK_V = 0x56;
    private const ushort VK_A = 0x41;
    private const ushort VK_Z = 0x5A;
    private const ushort VK_PAUSE = 0x13;
    private const ushort VK_MENU = 0x12; // Alt
    private const ushort VK_LWIN = 0x5B;
    private const ushort VK_RWIN = 0x5C;
    private const ushort VK_DELETE = 0x2E;
    private const ushort VK_PRIOR = 0x21; // Page Up
    private const ushort VK_NEXT = 0x22; // Page Down
    private const ushort VK_SNAPSHOT = 0x2C; // Print Screen
    private const ushort VK_NUMLOCK = 0x90;
    private const ushort VK_DIVIDE = 0x6F; // Numpad /

    // SendInput constants
    private const int INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;

    public void SendCtrlC()
    {
        KeyDown(VK_CONTROL);
        KeyDown(VK_C);
        KeyUp(VK_C);
        KeyUp(VK_CONTROL);
    }

    public void SendCtrlV()
    {
        KeyDown(VK_CONTROL);
        KeyDown(VK_V);
        KeyUp(VK_V);
        KeyUp(VK_CONTROL);
    }

    public void SendBackspace()
    {
        KeyDown(VK_BACK);
        KeyUp(VK_BACK);
    }

    public void SendBackspace(int count)
    {
        for (int i = 0; i < count; i++)
        {
            SendBackspace();
        }
    }

    public void SendSelectWord()
    {
        // Ctrl+Shift+Left
        KeyDown(VK_CONTROL);
        KeyDown(VK_SHIFT);
        KeyDown(VK_LEFT);
        KeyUp(VK_LEFT);
        KeyUp(VK_SHIFT);
        KeyUp(VK_CONTROL);
    }

    public void SendSelectToHome()
    {
        // Shift+Home
        KeyDown(VK_SHIFT);
        KeyDown(VK_HOME);
        KeyUp(VK_HOME);
        KeyUp(VK_SHIFT);
    }

    public void SendRight()
    {
        KeyDown(VK_RIGHT);
        KeyUp(VK_RIGHT);
    }

    public void SendReleaseModifiers()
    {
        KeyUp(VK_CONTROL);
        KeyUp(VK_SHIFT);
        KeyUp(VK_PAUSE);
        KeyUp(VK_MENU);
        KeyUp(VK_LWIN);
        KeyUp(VK_RWIN);
    }

    public void SendText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        foreach (char ch in text)
        {
            SendUnicode(ch);
        }
    }

    private static void SendUnicode(char ch)
    {
        var inputDown = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = 0,
                    wScan = ch,
                    dwFlags = KEYEVENTF_UNICODE,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };

        var inputUp = inputDown;
        inputUp.U.ki.dwFlags |= KEYEVENTF_KEYUP;

        SendInput(2, new[] { inputDown, inputUp }, Marshal.SizeOf<INPUT>());
    }

    // --- низкоуровневые помощники ---

    private static void KeyDown(ushort vk) => SendKey(vk, keyUp: false);
    private static void KeyUp(ushort vk) => SendKey(vk, keyUp: true);

    private static void SendKey(ushort vk, bool keyUp)
    {
        uint flags = keyUp ? KEYEVENTF_KEYUP : 0;
        if (IsExtendedKey(vk)) flags |= KEYEVENTF_EXTENDEDKEY;

        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };

        // Небольшая задержка для стабильности
        Thread.Sleep(1);

        int size = Marshal.SizeOf<INPUT>();
        if (SendInput(1, [input], size) == 0)
        {
            var error = Marshal.GetLastWin32Error();
            throw new System.ComponentModel.Win32Exception(error, $"SendInput failed with error {error}. Size: {size}");
        }
    }

    private static bool IsExtendedKey(ushort vk)
    {
        return vk switch
        {
            VK_HOME or VK_END or VK_LEFT or VK_RIGHT or 
            VK_INSERT or VK_PAUSE or VK_LWIN or VK_RWIN or
            VK_DELETE or VK_PRIOR or VK_NEXT or
            VK_SNAPSHOT or VK_NUMLOCK or VK_DIVIDE => true,
            _ => false
        };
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