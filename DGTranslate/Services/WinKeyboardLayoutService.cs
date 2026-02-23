using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;

namespace DGTranslate.Services;

public sealed class WinKeyboardLayoutService : IKeyboardLayoutService
{
    public IReadOnlyList<KeyboardLayoutItem> GetInstalledLayouts()
    {
        int count = GetKeyboardLayoutList(0, null);
        if (count <= 0)
            return Array.Empty<KeyboardLayoutItem>();

        var hkls = new IntPtr[count];
        int filled = GetKeyboardLayoutList(hkls.Length, hkls);
        if (filled <= 0)
            return Array.Empty<KeyboardLayoutItem>();

        var items = new List<KeyboardLayoutItem>(filled);
        for (int i = 0; i < filled; i++)
        {
            string code = NormalizeHkl(hkls[i]);
            string display = BuildDisplayName(hkls[i], code);
            items.Add(new KeyboardLayoutItem(code, display));
        }

        return items
            .GroupBy(i => i.Code, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(i => i.Display, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string FormatHkl(IntPtr hkl)
        => ((uint)hkl.ToInt64()).ToString("X8");

    private static string NormalizeHkl(IntPtr hkl)
    {
        uint value = unchecked((uint)hkl.ToInt64());
        ushort lowLangId = unchecked((ushort)(value & 0xFFFF));
        ushort highLangId = unchecked((ushort)((value >> 16) & 0xFFFF));

        // Prefer the high word when it represents a different language (variant).
        ushort langId = highLangId != 0 && highLangId != lowLangId ? highLangId : lowLangId;
        return "0000" + langId.ToString("X4");
    }

    private static string BuildDisplayName(IntPtr hkl, string code)
    {
        ushort lowLangId = unchecked((ushort)((uint)hkl.ToInt64() & 0xFFFF));
        ushort highLangId = unchecked((ushort)(((uint)hkl.ToInt64() >> 16) & 0xFFFF));

        CultureInfo? culture = TryGetCulture(highLangId) ?? TryGetCulture(lowLangId);
        if (culture != null)
            return $"{culture.DisplayName} - {culture.Name}";

        return $"Unknown - {code}";
    }

    private static CultureInfo? TryGetCulture(ushort langId)
    {
        if (langId == 0) return null;
        try
        {
            return CultureInfo.GetCultureInfo(langId);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }

    [DllImport("user32.dll")]
    private static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[]? lpList);
}
