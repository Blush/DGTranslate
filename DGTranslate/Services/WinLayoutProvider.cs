using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Core;

namespace DGTranslate.Services;

public sealed class WinLayoutProvider : ILayoutProvider
{
    private readonly Dictionary<string, IReadOnlyDictionary<char, char>> _cache = new();

    public IReadOnlyDictionary<char, char> GetLayoutMap(string hklString)
    {
        if (_cache.TryGetValue(hklString, out var cached)) return cached;

        var map = GenerateMap(hklString);
        _cache[hklString] = map;
        return map;
    }

    private IReadOnlyDictionary<char, char> GenerateMap(string hklString)
    {
        var map = new Dictionary<char, char>();
        
        // Normalize hklString. Windows expects a KLID (8 chars, usually 0000XXXX)
        // If a full HKL is provided (e.g., 04190419), try using its last 4 digits
        string klid = hklString;
        if (klid.Length > 8) klid = klid.Substring(klid.Length - 8);
        if (klid.Length == 8 && !klid.StartsWith("0000") && klid[0] != 'F') 
        {
            // If it's a format like 04190419, convert to 00000419
            klid = "0000" + klid.Substring(4);
        }

        IntPtr hkl = LoadKeyboardLayout(klid, 1);
        if (hkl == IntPtr.Zero) 
        {
            // Last attempt: use hklString as-is if LoadKeyboardLayout accepts it
            hkl = LoadKeyboardLayout(hklString, 1);
            if (hkl == IntPtr.Zero) return map;
        }

        IntPtr usHkl = LoadKeyboardLayout("00000409", 1);
        if (usHkl == IntPtr.Zero) usHkl = (IntPtr)0x04090409;

        // List of VK codes that usually have printable characters
        var vks = new List<ushort>();
        for (ushort vk = 0x30; vk <= 0x39; vk++) vks.Add(vk); // 0-9
        for (ushort vk = 0x41; vk <= 0x5A; vk++) vks.Add(vk); // A-Z
        
        // Punctuation and other symbols
        vks.AddRange(new ushort[] {
            0xBA, // ;:
            0xBB, // =+
            0xBC, // ,<
            0xBD, // -_
            0xBE, // .>
            0xBF, // /?
            0xC0, // `~
            0xDB, // [{
            0xDC, // \|
            0xDD, // ]}
            0xDE, // '"
        });

        foreach (var vk in vks)
        {
            // Without Shift
            char c = ToUnicode(vk, 0, hkl);
            if (c != '\0')
            {
                char usChar = ToUnicode(vk, 0, usHkl); 
                if (usChar != '\0' && !map.ContainsKey(usChar))
                {
                    map[usChar] = c;
                }
            }

            // With Shift
            char cShift = ToUnicode(vk, 0x80, hkl);
            if (cShift != '\0')
            {
                char usCharShift = ToUnicode(vk, 0x80, usHkl);
                if (usCharShift != '\0' && !map.ContainsKey(usCharShift))
                {
                    map[usCharShift] = cShift;
                }
            }
        }
        
        return map;
    }

    private char ToUnicode(ushort vk, byte shiftState, IntPtr hkl)
    {
        byte[] keyState = new byte[256];
        if (shiftState != 0)
        {
            keyState[0x10] = 0x80; // VK_SHIFT
        }

        StringBuilder sb = new StringBuilder(10);
        // Clear dead-key state before each call,
        // because ToUnicodeEx keeps it inside the system.
        ClearKeyboardState(hkl);

        int result = ToUnicodeEx(vk, 0, keyState, sb, sb.Capacity, 0, hkl);
        if (result > 0) return sb[0];
        
        return '\0';
    }

    private void ClearKeyboardState(IntPtr hkl)
    {
        byte[] keyState = new byte[256];
        StringBuilder sb = new StringBuilder(10);
        // A call with VK_SPACE clears dead-key state
        ToUnicodeEx(0x20, 0, keyState, sb, sb.Capacity, 0, hkl);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags, IntPtr dwhkl);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint Flags);
}
