using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using NUnit.Framework;

namespace DGTranslate.Tests;

#nullable enable

[TestFixture]
public class WinClipboardDeepCopyTests
{
    private const int SOk = 0;
    private const int DVEFormatEtc = unchecked((int)0x80040064);

    [Test]
    public void DeepCopiedDataObject_ShouldServe_HGlobal_WhenSourceOnlyProvidesIStream()
    {
        var source = new SourceDataObject(
            cfFormat: unchecked((short)-16098),
            payload: "payload-from-istream");

        var deepCopyType = typeof(DGTranslate.Services.WinClipboardService)
            .GetNestedType("DeepCopiedDataObject", BindingFlags.NonPublic);
        Assert.That(deepCopyType, Is.Not.Null);

        var createFrom = deepCopyType!.GetMethod("CreateFrom", BindingFlags.Public | BindingFlags.Static);
        Assert.That(createFrom, Is.Not.Null);

        var copied = (IDataObject?)createFrom!.Invoke(null, new object?[] { source, null });
        Assert.That(copied, Is.Not.Null);

        var request = new FORMATETC
        {
            cfFormat = unchecked((short)-16098),
            dwAspect = DVASPECT.DVASPECT_CONTENT,
            lindex = -1,
            ptd = IntPtr.Zero,
            tymed = TYMED.TYMED_HGLOBAL
        };

        int qgd = copied!.QueryGetData(ref request);
        Assert.That(qgd, Is.EqualTo(SOk), "QueryGetData should report TYMED_HGLOBAL as available.");

        copied.GetData(ref request, out var medium);
        try
        {
            Assert.That(medium.tymed, Is.EqualTo(TYMED.TYMED_HGLOBAL));
            var bytes = ReadHGlobal(medium.unionmember);
            var text = System.Text.Encoding.UTF8.GetString(bytes);
            Assert.That(text, Is.EqualTo("payload-from-istream"));
        }
        finally
        {
            ReleaseStgMedium(ref medium);
        }
    }

    [Test]
    public void DeepCopiedDataObject_ShouldReturn_FormatEtcError_WhenFormatCouldNotBeMaterialized()
    {
        var source = new SourceDataObject(
            cfFormat: unchecked((short)-16098),
            payload: "preferred-drop-effect",
            failFirstGetData: true);

        var deepCopyType = typeof(DGTranslate.Services.WinClipboardService)
            .GetNestedType("DeepCopiedDataObject", BindingFlags.NonPublic);
        Assert.That(deepCopyType, Is.Not.Null);

        var createFrom = deepCopyType!.GetMethod("CreateFrom", BindingFlags.Public | BindingFlags.Static);
        Assert.That(createFrom, Is.Not.Null);

        var copied = (IDataObject?)createFrom!.Invoke(null, new object?[] { source, null });
        Assert.That(copied, Is.Not.Null);

        var request = new FORMATETC
        {
            cfFormat = unchecked((short)-16098),
            dwAspect = DVASPECT.DVASPECT_CONTENT,
            lindex = -1,
            ptd = IntPtr.Zero,
            tymed = TYMED.TYMED_HGLOBAL
        };

        int qgd = copied!.QueryGetData(ref request);
        Assert.That(qgd, Is.EqualTo(DVEFormatEtc));

        var ex = Assert.Throws<COMException>(() => copied.GetData(ref request, out _));
        Assert.That(ex!.ErrorCode, Is.EqualTo(DVEFormatEtc));
    }

    private static byte[] ReadHGlobal(IntPtr hGlobal)
    {
        Assert.That(hGlobal, Is.Not.EqualTo(IntPtr.Zero));
        IntPtr ptr = GlobalLock(hGlobal);
        Assert.That(ptr, Is.Not.EqualTo(IntPtr.Zero));
        try
        {
            int len = (int)GlobalSize(hGlobal);
            Assert.That(len, Is.GreaterThan(0));
            var data = new byte[len];
            Marshal.Copy(ptr, data, 0, len);
            return data;
        }
        finally
        {
            GlobalUnlock(hGlobal);
        }
    }

    private sealed class SourceDataObject : IDataObject
    {
        private readonly short _format;
        private readonly byte[] _payload;
        private readonly bool _failFirstGetData;
        private int _getDataCalls;

        public SourceDataObject(short cfFormat, string payload, bool failFirstGetData = false)
        {
            _format = cfFormat;
            _payload = System.Text.Encoding.UTF8.GetBytes(payload);
            _failFirstGetData = failFirstGetData;
        }

        public void GetData(ref FORMATETC formatetc, out STGMEDIUM medium)
        {
            if (formatetc.cfFormat != _format ||
                formatetc.dwAspect != DVASPECT.DVASPECT_CONTENT ||
                formatetc.lindex != -1)
            {
                throw new COMException("Unsupported format.", DVEFormatEtc);
            }

            if ((formatetc.tymed & TYMED.TYMED_ISTREAM) == 0)
            {
                throw new COMException("Only TYMED_ISTREAM is supported by source.", DVEFormatEtc);
            }

            _getDataCalls++;
            if (_failFirstGetData && _getDataCalls == 1)
            {
                throw new COMException("Simulated delayed rendering failure on first read.", DVEFormatEtc);
            }

            medium = new STGMEDIUM
            {
                tymed = TYMED.TYMED_ISTREAM,
                unionmember = CreateComStreamFromBytes(_payload),
                pUnkForRelease = IntPtr.Zero
            };
        }

        public int QueryGetData(ref FORMATETC formatetc)
        {
            if (formatetc.cfFormat == _format &&
                formatetc.dwAspect == DVASPECT.DVASPECT_CONTENT &&
                formatetc.lindex == -1 &&
                (formatetc.tymed & TYMED.TYMED_ISTREAM) != 0)
            {
                return SOk;
            }

            return DVEFormatEtc;
        }

        public IEnumFORMATETC EnumFormatEtc(DATADIR direction)
        {
            if (direction != DATADIR.DATADIR_GET)
            {
                throw new COMException("Only DATADIR_GET is supported.", unchecked((int)0x80004001));
            }

            var only = new[]
            {
                new FORMATETC
                {
                    cfFormat = _format,
                    dwAspect = DVASPECT.DVASPECT_CONTENT,
                    lindex = -1,
                    ptd = IntPtr.Zero,
                    tymed = TYMED.TYMED_HGLOBAL | TYMED.TYMED_ISTREAM
                }
            };

            return new FormatEtcEnumerator(only);
        }

        public void GetDataHere(ref FORMATETC formatetc, ref STGMEDIUM medium) => throw new NotImplementedException();
        public int GetCanonicalFormatEtc(ref FORMATETC formatetcIn, out FORMATETC formatetcOut)
        {
            formatetcOut = formatetcIn;
            return unchecked((int)0x80004001);
        }

        public void SetData(ref FORMATETC formatetc, ref STGMEDIUM medium, bool release) => throw new NotImplementedException();
        public int DAdvise(ref FORMATETC pFormatetc, ADVF advf, IAdviseSink adviseSink, out int connection)
        {
            connection = 0;
            return unchecked((int)0x80040003);
        }

        public void DUnadvise(int connection) { }
        public int EnumDAdvise(out IEnumSTATDATA enumAdvise)
        {
            enumAdvise = null!;
            return unchecked((int)0x80040003);
        }
    }

    private sealed class FormatEtcEnumerator : IEnumFORMATETC
    {
        private readonly FORMATETC[] _formats;
        private int _index;

        public FormatEtcEnumerator(FORMATETC[] formats) => _formats = formats;

        public int Next(int celt, FORMATETC[] rgelt, int[] pceltFetched)
        {
            int copied = 0;
            while (copied < celt && _index < _formats.Length)
            {
                rgelt[copied++] = _formats[_index++];
            }

            if (pceltFetched is { Length: > 0 })
            {
                pceltFetched[0] = copied;
            }

            return copied == celt ? 0 : 1;
        }

        public int Skip(int celt)
        {
            _index = Math.Min(_index + celt, _formats.Length);
            return _index >= _formats.Length ? 1 : 0;
        }

        public int Reset()
        {
            _index = 0;
            return 0;
        }

        public void Clone(out IEnumFORMATETC newEnum)
        {
            newEnum = new FormatEtcEnumerator(_formats)
            {
                _index = _index
            };
        }
    }

    private static IntPtr CreateComStreamFromBytes(byte[] bytes)
    {
        int hr = CreateStreamOnHGlobal(IntPtr.Zero, true, out IStream stream);
        if (hr < 0)
        {
            Marshal.ThrowExceptionForHR(hr);
        }

        stream.Write(bytes, bytes.Length, IntPtr.Zero);
        stream.Seek(0, 0, IntPtr.Zero);

        IntPtr punk = Marshal.GetIUnknownForObject(stream);
        if (Marshal.IsComObject(stream))
        {
            Marshal.ReleaseComObject(stream);
        }

        return punk;
    }

    [DllImport("ole32.dll")]
    private static extern int CreateStreamOnHGlobal(IntPtr hGlobal, bool fDeleteOnRelease, out IStream stream);

    [DllImport("ole32.dll")]
    private static extern void ReleaseStgMedium(ref STGMEDIUM pmedium);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr GlobalSize(IntPtr hMem);
}
