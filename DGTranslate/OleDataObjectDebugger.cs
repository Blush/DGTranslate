namespace DGTranslate;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

public static class OleDataObjectDebugger
{
    private const ushort CF_TEXT = 1;
    private const ushort CF_BITMAP = 2;
    private const ushort CF_METAFILEPICT = 3;
    private const ushort CF_SYLK = 4;
    private const ushort CF_DIF = 5;
    private const ushort CF_TIFF = 6;
    private const ushort CF_OEMTEXT = 7;
    private const ushort CF_DIB = 8;
    private const ushort CF_PALETTE = 9;
    private const ushort CF_PENDATA = 10;
    private const ushort CF_RIFF = 11;
    private const ushort CF_WAVE = 12;
    private const ushort CF_UNICODETEXT = 13;
    private const ushort CF_ENHMETAFILE = 14;
    private const ushort CF_HDROP = 15;
    private const ushort CF_LOCALE = 16;
    private const ushort CF_DIBV5 = 17;

    private const int S_OK = 0;
    public static void Dump(IDataObject dataObject, string mark, bool tryReadPayload = true)
    {
        if (dataObject == null)
            throw new ArgumentNullException(nameof(dataObject));

        Console.WriteLine($"=== IDataObject dump `{mark}` begin ===");
        Console.WriteLine($"RCW type: {dataObject.GetType().FullName}");
        Console.WriteLine();
 
        DumpFormats(dataObject, tryReadPayload);

        Console.WriteLine();
        Console.WriteLine("=== Well-known text probes ===");
        ProbeKnownFormat(dataObject, CF_UNICODETEXT, TYMED.TYMED_HGLOBAL, "CF_UNICODETEXT");
        ProbeKnownFormat(dataObject, CF_TEXT, TYMED.TYMED_HGLOBAL, "CF_TEXT");

        uint htmlFormat = RegisterClipboardFormat("HTML Format");
        if (htmlFormat is > 0 and <= ushort.MaxValue)
            ProbeKnownFormat(dataObject, (ushort)htmlFormat, TYMED.TYMED_HGLOBAL, "HTML Format");

        uint rtfFormat = RegisterClipboardFormat("Rich Text Format");
        if (rtfFormat is > 0 and <= ushort.MaxValue)
            ProbeKnownFormat(dataObject, (ushort)rtfFormat, TYMED.TYMED_HGLOBAL, "Rich Text Format");

        Console.WriteLine($"=== IDataObject dump `{mark}` end ===");
    }

    private static void DumpFormats(IDataObject dataObject, bool tryReadPayload)
    {
        IEnumFORMATETC enumFormatEtc = dataObject.EnumFormatEtc(DATADIR.DATADIR_GET);

        var seen = new HashSet<string>(StringComparer.Ordinal);

        FORMATETC[] buffer = new FORMATETC[1];
        int[] fetched = new int[1];

        Console.WriteLine("=== Formats from EnumFormatEtc(DATADIR_GET) ===");

        while (enumFormatEtc.Next(1, buffer, fetched) == S_OK && fetched[0] == 1)
        {
            var fmt = buffer[0];
            string key = $"{fmt.cfFormat}|{(int)fmt.tymed}|{fmt.dwAspect}|{fmt.lindex}";
            if (!seen.Add(key))
                continue;

            string formatName = GetClipboardFormatDisplayName((ushort)fmt.cfFormat);

            Console.WriteLine($"Format: {formatName} ({fmt.cfFormat})");
            Console.WriteLine($"  tymed   : {fmt.tymed}");
            Console.WriteLine($"  aspect  : {fmt.dwAspect}");
            Console.WriteLine($"  lindex  : {fmt.lindex}");
            Console.WriteLine($"  ptd     : 0x{fmt.ptd.ToInt64():X}");

            try
            {
                int hr = dataObject.QueryGetData(ref fmt);
                Console.WriteLine($"  QueryGetData: 0x{hr:X8} ({DescribeHResult(hr)})");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  QueryGetData threw: {ex.GetType().Name}: {ex.Message}");
            }

            if (tryReadPayload)
            {
                TryDumpPayloadPreview(dataObject, fmt);
            }

            Console.WriteLine();
        }
    }

    private static void TryDumpPayloadPreview(IDataObject dataObject, FORMATETC originalFmt)
    {
        if ((originalFmt.tymed & TYMED.TYMED_HGLOBAL) != 0)
        {
            var fmt = originalFmt;
            fmt.tymed = TYMED.TYMED_HGLOBAL;
            TryReadHGlobalPayload(dataObject, fmt);
            return;
        }

        if ((originalFmt.tymed & TYMED.TYMED_GDI) != 0)
        {
            Console.WriteLine("  Payload preview: GDI object (not decoded by this helper)");
            return;
        }

        if ((originalFmt.tymed & TYMED.TYMED_ENHMF) != 0)
        {
            Console.WriteLine("  Payload preview: ENHMETAFILE (not decoded by this helper)");
            return;
        }

        if ((originalFmt.tymed & TYMED.TYMED_MFPICT) != 0)
        {
            Console.WriteLine("  Payload preview: METAFILEPICT (not decoded by this helper)");
            return;
        }

        if ((originalFmt.tymed & TYMED.TYMED_ISTREAM) != 0)
        {
            Console.WriteLine("  Payload preview: IStream (not decoded by this helper)");
            return;
        }

        if ((originalFmt.tymed & TYMED.TYMED_ISTORAGE) != 0)
        {
            Console.WriteLine("  Payload preview: IStorage (not decoded by this helper)");
            return;
        }

        Console.WriteLine("  Payload preview: unsupported tymed combination");
    }

    private static void TryReadHGlobalPayload(IDataObject dataObject, FORMATETC fmt)
    {
        try
        {
            dataObject.GetData(ref fmt, out STGMEDIUM medium);

            try
            {
                Console.WriteLine($"  GetData tymed: {medium.tymed}");

                if (medium.tymed != TYMED.TYMED_HGLOBAL || medium.unionmember == IntPtr.Zero)
                {
                    Console.WriteLine("  Payload preview: no HGLOBAL data");
                    return;
                }

                IntPtr hGlobal = medium.unionmember;
                nuint size = GlobalSize(hGlobal);
                Console.WriteLine($"  HGLOBAL size: {size} bytes");

                IntPtr ptr = GlobalLock(hGlobal);
                if (ptr == IntPtr.Zero)
                {
                    Console.WriteLine("  GlobalLock failed");
                    return;
                }

                try
                {
                    string formatName = GetClipboardFormatDisplayName((ushort)fmt.cfFormat);

                    if (fmt.cfFormat == unchecked((short)CF_UNICODETEXT))
                    {
                        string? text = Marshal.PtrToStringUni(ptr);
                        Console.WriteLine($"  Text preview: {Preview(text)}");
                    }
                    else if (fmt.cfFormat == unchecked((short)CF_TEXT) || fmt.cfFormat == unchecked((short)CF_OEMTEXT))
                    {
                        string? text = Marshal.PtrToStringAnsi(ptr);
                        Console.WriteLine($"  Text preview: {Preview(text)}");
                    }
                    else if (string.Equals(formatName, "HTML Format", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(formatName, "Rich Text Format", StringComparison.OrdinalIgnoreCase))
                    {
                        int len = size > int.MaxValue ? int.MaxValue : (int)size;
                        byte[] bytes = new byte[len];
                        Marshal.Copy(ptr, bytes, 0, len);
                        string text = Encoding.UTF8.GetString(bytes);
                        text = text.TrimEnd('\0');
                        Console.WriteLine($"  Payload preview: {Preview(text)}");
                    }
                    else if (fmt.cfFormat == unchecked((short)CF_HDROP))
                    {
                        DumpDroppedFiles(hGlobal);
                    }
                    else
                    {
                        int len = size > 64 ? 64 : (int)size;
                        byte[] bytes = new byte[len];
                        Marshal.Copy(ptr, bytes, 0, len);
                        Console.WriteLine($"  First {len} bytes: {BitConverter.ToString(bytes)}");
                    }
                }
                finally
                {
                    GlobalUnlock(hGlobal);
                }
            }
            finally
            {
                ReleaseStgMedium(ref medium);
            }
        }
        catch (COMException ex)
        {
            Console.WriteLine($"  GetData COM error: 0x{ex.HResult:X8} {ex.Message}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  GetData error: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private static void ProbeKnownFormat(IDataObject dataObject, ushort cfFormat, TYMED tymed, string label)
    {
        var fmt = new FORMATETC
        {
            cfFormat = unchecked((short)cfFormat),
            dwAspect = DVASPECT.DVASPECT_CONTENT,
            lindex = -1,
            ptd = IntPtr.Zero,
            tymed = tymed
        };

        Console.WriteLine($"{label}:");

        try
        {
            int hr = dataObject.QueryGetData(ref fmt);
            Console.WriteLine($"  QueryGetData: 0x{hr:X8} ({DescribeHResult(hr)})");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  QueryGetData threw: {ex.GetType().Name}: {ex.Message}");
        }

        TryReadHGlobalPayload(dataObject, fmt);
        Console.WriteLine();
    }

    private static void DumpDroppedFiles(IntPtr hDrop)
    {
        uint count = DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);
        Console.WriteLine($"  CF_HDROP file count: {count}");

        for (uint i = 0; i < count; i++)
        {
            uint len = DragQueryFile(hDrop, i, null, 0);
            var sb = new StringBuilder((int)len + 1);
            DragQueryFile(hDrop, i, sb, (uint)sb.Capacity);
            Console.WriteLine($"    [{i}] {sb}");
        }
    }

    private static string GetClipboardFormatDisplayName(ushort format)
    {
        return format switch
        {
            CF_TEXT => "CF_TEXT",
            CF_BITMAP => "CF_BITMAP",
            CF_METAFILEPICT => "CF_METAFILEPICT",
            CF_SYLK => "CF_SYLK",
            CF_DIF => "CF_DIF",
            CF_TIFF => "CF_TIFF",
            CF_OEMTEXT => "CF_OEMTEXT",
            CF_DIB => "CF_DIB",
            CF_PALETTE => "CF_PALETTE",
            CF_PENDATA => "CF_PENDATA",
            CF_RIFF => "CF_RIFF",
            CF_WAVE => "CF_WAVE",
            CF_UNICODETEXT => "CF_UNICODETEXT",
            CF_ENHMETAFILE => "CF_ENHMETAFILE",
            CF_HDROP => "CF_HDROP",
            CF_LOCALE => "CF_LOCALE",
            CF_DIBV5 => "CF_DIBV5",
            _ => GetRegisteredClipboardFormatName(format) ?? $"Format_{format}"
        };
    }

    private static string? GetRegisteredClipboardFormatName(ushort format)
    {
        var sb = new StringBuilder(256);
        int len = GetClipboardFormatName(format, sb, sb.Capacity);
        return len > 0 ? sb.ToString() : null;
    }

    private static string Preview(string? value, int max = 200)
    {
        if (value == null)
            return "<null>";

        value = value.Replace("\r", "\\r").Replace("\n", "\\n");

        if (value.Length <= max)
            return value;

        return value.Substring(0, max) + "...";
    }

    private static string DescribeHResult(int hr)
    {
        return hr switch
        {
            0 => "S_OK",
            1 => "S_FALSE",
            unchecked((int)0x80040064) => "DV_E_FORMATETC",
            unchecked((int)0x80040065) => "DV_E_DVTARGETDEVICE",
            unchecked((int)0x80040068) => "DV_E_TYMED",
            unchecked((int)0x80040069) => "DV_E_CLIPFORMAT",
            unchecked((int)0x8004006B) => "DV_E_LINDEX",
            unchecked((int)0x800401D3) => "CLIPBRD_E_BAD_DATA",
            _ => "HRESULT"
        };
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClipboardFormatName(uint format, StringBuilder lpszFormatName, int cchMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterClipboardFormat(string lpszFormat);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nuint GlobalSize(IntPtr hMem);

    [DllImport("ole32.dll")]
    private static extern void ReleaseStgMedium(ref STGMEDIUM pmedium);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder? lpszFile, uint cch);
}
