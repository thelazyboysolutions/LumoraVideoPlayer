using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace LumoraVideoPlayer.Services;

/// <summary>Reads lightweight metadata and thumbnails from the Windows Shell.</summary>
internal static class ShellProperties
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SIZE
    {
        public int cx;
        public int cy;
    }

    [Flags]
    private enum SIIGBF : uint
    {
        ResizeToFit = 0x00,
        BiggerSizeOk = 0x01,
        MemoryOnly = 0x02,
        IconOnly = 0x04,
        ThumbnailOnly = 0x08,
        InCacheOnly = 0x10
    }

    [ComImport]
    [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        [PreserveSig]
        int GetImage([In] SIZE size, [In] SIIGBF flags, [Out] out IntPtr phbm);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PROPERTYKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    // PROPVARIANT is 24 bytes on x64 (2-byte VARTYPE + 6 bytes padding + 16-byte union). The explicit
    // Size is essential: with a smaller struct the Shell would write past the local variable.
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PROPVARIANT
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public ulong ulVal;
        [FieldOffset(8)] public long hVal;
        [FieldOffset(8)] public IntPtr ptrVal;
    }

    [ComImport]
    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint cProps);
        [PreserveSig] int GetAt(uint iProp, out PROPERTYKEY pkey);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT pv);
        [PreserveSig] int Commit();
    }

    private const int GPS_DEFAULT = 0;
    private const ushort VT_UI8 = 21;
    private const ushort VT_I8 = 20;
    private const ushort VT_FILETIME = 64;

    private static readonly Guid ShellItemImageFactoryId = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");
    private static readonly Guid PropertyStoreId = new("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99");
    private static readonly Lazy<PROPERTYKEY?> DurationKey = new(() =>
    {
        try
        {
            var hr = PSGetPropertyKeyFromName("System.Media.Duration", out var key);
            return hr >= 0 ? key : null;
        }
        catch
        {
            return null;
        }
    });

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(
        string pszPath, IntPtr pbc, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetPropertyStoreFromParsingName(
        string pszPath, IntPtr pbc, int flags, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IPropertyStore ppv);

    [DllImport("propsys.dll", CharSet = CharSet.Unicode)]
    private static extern int PSGetPropertyKeyFromName(string pszName, out PROPERTYKEY pkey);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PROPVARIANT pvar);

    /// <summary>Returns a Shell-provided thumbnail, or null if one is not available.</summary>
    public static BitmapSource? GetThumbnail(string path, int width = 480, int height = 270)
    {
        IShellItemImageFactory? factory = null;
        IntPtr hBitmap = IntPtr.Zero;
        try
        {
            if (!File.Exists(path)) return null;

            var iid = ShellItemImageFactoryId;
            var hr = SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory);
            if (hr < 0 || factory == null) return null;

            hr = factory.GetImage(new SIZE { cx = width, cy = height },
                SIIGBF.ThumbnailOnly | SIIGBF.BiggerSizeOk, out hBitmap);
            if (hr < 0 || hBitmap == IntPtr.Zero) return null;

            var bitmap = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hBitmap != IntPtr.Zero)
            {
                DeleteObject(hBitmap);
            }

            if (factory != null)
            {
                try { Marshal.FinalReleaseComObject(factory); } catch { /* ignore */ }
            }
        }
    }

    /// <summary>Reads System.Media.Duration through the Shell property store.</summary>
    public static long GetDurationMs(string path)
    {
        IPropertyStore? store = null;
        try
        {
            if (!File.Exists(path)) return 0;
            var key = DurationKey.Value;
            if (key == null) return 0;

            var iid = PropertyStoreId;
            var hr = SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, GPS_DEFAULT, ref iid, out store);
            if (hr < 0 || store == null) return 0;

            var propertyKey = key.Value;
            hr = store.GetValue(ref propertyKey, out var value);
            if (hr < 0) return 0;

            try
            {
                ulong raw;
                switch (value.vt)
                {
                    case VT_UI8:
                        raw = value.ulVal;
                        break;
                    case VT_I8:
                    case VT_FILETIME:
                        raw = unchecked((ulong)value.hVal);
                        break;
                    default:
                        return 0;
                }

                // System.Media.Duration is expressed in 100-nanosecond units.
                var ms = raw / 10_000UL;
                return ms > (ulong)TimeSpan.MaxValue.TotalMilliseconds ? 0 : (long)ms;
            }
            finally
            {
                PropVariantClear(ref value);
            }
        }
        catch
        {
            return 0;
        }
        finally
        {
            if (store != null)
            {
                try { Marshal.FinalReleaseComObject(store); } catch { /* ignore */ }
            }
        }
    }
}
