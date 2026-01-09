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
    private const ushort VK_BACK = 0x08;
    private const ushort VK_C = 0x43;
    private const ushort VK_V = 0x56;
    private const ushort VK_Z = 0x5A;

    // SendInput constants
    private const int INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;

    public void SendCtrlC()
    {
        SendChord(VK_CONTROL, VK_C);
    }

    public void SendCtrlV()
    {
        SendChord(VK_CONTROL, VK_V);
    }

    public void SendBackspace()
    {
        KeyDown(VK_BACK);
        KeyUp(VK_BACK);
    }

    public void SendSelectWord()
    {
        // Ctrl+Shift+Left
        SendChord(VK_CONTROL, VK_SHIFT, VK_LEFT);
    }

    private void SendChord(params ushort[] vks)
    {
        var inputs = new INPUT[vks.Length * 2];
        for (int i = 0; i < vks.Length; i++)
        {
            inputs[i] = CreateInput(vks[i], false);
            inputs[inputs.Length - 1 - i] = CreateInput(vks[i], true);
        }
        SendInputArray(inputs);
    }

    private static INPUT CreateInput(ushort vk, bool keyUp)
    {
        return new INPUT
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
    }

    private static void SendInputArray(INPUT[] inputs)
    {
        int size = Marshal.SizeOf<INPUT>();
        if (SendInput((uint)inputs.Length, inputs, size) == 0)
        {
            var error = Marshal.GetLastWin32Error();
            System.Console.WriteLine($"[DEBUG_LOG] WinInputService: SendInput failed with error {error}");
        }
    }

    public void SendReleaseModifiers()
    {
        KeyUp(VK_CONTROL);
        KeyUp(VK_SHIFT);
        KeyUp(0x12); // ALT
        KeyUp(0x5B); // LWIN
        KeyUp(0x5C); // RWIN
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
        // System.Console.WriteLine($"[DEBUG_LOG] WinInputService: SendKey VK={vk:X2} keyUp={keyUp}");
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

        // Небольшая задержка для стабильности
        Thread.Sleep(10);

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