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
        
        // Нормализуем hklString. Windows ожидает KLID (8 символов, обычно 0000XXXX)
        // Если пришел полный HKL (например 04190419), пробуем использовать его последние 4 знака
        string klid = hklString;
        if (klid.Length > 8) klid = klid.Substring(klid.Length - 8);
        if (klid.Length == 8 && !klid.StartsWith("0000") && klid[0] != 'F') 
        {
            // Если это формат типа 04190419, превращаем в 00000419
            klid = "0000" + klid.Substring(4);
        }

        IntPtr hkl = LoadKeyboardLayout(klid, 1);
        if (hkl == IntPtr.Zero) 
        {
            // Последняя попытка - использовать hklString как есть, если LoadKeyboardLayout это переварит
            hkl = LoadKeyboardLayout(hklString, 1);
            if (hkl == IntPtr.Zero) return map;
        }

        IntPtr usHkl = LoadKeyboardLayout("00000409", 1);
        if (usHkl == IntPtr.Zero) usHkl = (IntPtr)0x04090409;

        // Список VK кодов, которые обычно имеют символьное представление
        var vks = new List<ushort>();
        for (ushort vk = 0x30; vk <= 0x39; vk++) vks.Add(vk); // 0-9
        for (ushort vk = 0x41; vk <= 0x5A; vk++) vks.Add(vk); // A-Z
        
        // Знаки препинания и прочее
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
            // Без Shift
            char c = ToUnicode(vk, 0, hkl);
            if (c != '\0')
            {
                char usChar = ToUnicode(vk, 0, usHkl); 
                if (usChar != '\0' && !map.ContainsKey(usChar))
                {
                    map[usChar] = c;
                }
            }

            // С Shift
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
        // Очищаем состояние мертвых клавиш перед каждым вызовом, 
        // так как ToUnicodeEx сохраняет его внутри системы.
        ClearKeyboardState(hkl);

        int result = ToUnicodeEx(vk, 0, keyState, sb, sb.Capacity, 0, hkl);
        if (result > 0) return sb[0];
        
        return '\0';
    }

    private void ClearKeyboardState(IntPtr hkl)
    {
        byte[] keyState = new byte[256];
        StringBuilder sb = new StringBuilder(10);
        // Вызов с VK_SPACE очищает состояние мертвых клавиш
        ToUnicodeEx(0x20, 0, keyState, sb, sb.Capacity, 0, hkl);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags, IntPtr dwhkl);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint Flags);
}
