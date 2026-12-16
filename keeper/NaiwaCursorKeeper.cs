using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Naiwa Cursor Theme Keeper")]
[assembly: AssemblyDescription("Restores the Naiwa Person Select cursor after a Windows theme reload.")]
[assembly: AssemblyVersion("1.0.0.0")]

internal static class NaiwaCursorKeeper
{
    private const string Scheme = "NaiwaCursors";
    private const string CursorRegistry = @"Control Panel\Cursors";
    private const int PollMilliseconds = 1200;
    private const int NormalSelectId = 32512;
    private const int PersonSelectId = 32672;
    private static readonly string ArrowFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "normal_select.cur");
    private static readonly string PersonFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "person_select.cur");

    public static int Main()
    {
        bool created;
        using (var singleInstance = new Mutex(true, @"Local\NaiwaCursorThemeKeeper", out created))
        {
            if (!created)
                return 0;

            Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
            IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero)
                return 1;

            try
            {
                Monitor(dc);
            }
            finally
            {
                Native.DeleteDC(dc);
                singleInstance.ReleaseMutex();
            }
        }
        return 0;
    }

    private static void Monitor(IntPtr dc)
    {
        CursorBitmap reference = null;
        int referenceWidth = 0;
        int referenceHeight = 0;
        DateTime referenceWriteTime = DateTime.MinValue;
        while (true)
        {
            if (NaiwaIsActive())
            {
                CursorBitmap arrow = CursorBitmap.Read(dc, Native.LoadCursorW(IntPtr.Zero, new IntPtr(NormalSelectId)), false);
                int width = arrow == null ? Native.GetSystemMetrics(13) : arrow.Width;
                int height = arrow == null ? Native.GetSystemMetrics(14) : arrow.Height;
                if (width > 0 && height > 0)
                {
                    DateTime writeTime = File.GetLastWriteTimeUtc(PersonFile);
                    if (reference == null || width != referenceWidth || height != referenceHeight || writeTime != referenceWriteTime)
                    {
                        reference = ReadFile(dc, width, height);
                        referenceWidth = width;
                        referenceHeight = height;
                        referenceWriteTime = writeTime;
                    }
                    if (reference != null)
                        RestorePersonIfNeeded(dc, reference, width, height);
                }
            }
            Thread.Sleep(PollMilliseconds);
        }
    }

    private static bool NaiwaIsActive()
    {
        if (!File.Exists(PersonFile))
            return false;
        using (RegistryKey settings = Registry.CurrentUser.OpenSubKey(CursorRegistry, true))
        {
            if (settings == null || !Scheme.Equals(settings.GetValue("") as string, StringComparison.Ordinal) ||
                !ArrowFile.Equals(settings.GetValue("Arrow") as string, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!PersonFile.Equals(settings.GetValue("Person") as string, StringComparison.OrdinalIgnoreCase))
                settings.SetValue("Person", PersonFile, RegistryValueKind.ExpandString);
            return true;
        }
    }

    private static CursorBitmap ReadFile(IntPtr dc, int width, int height)
    {
        IntPtr fileCursor = LoadPersonFile(width, height);
        if (fileCursor == IntPtr.Zero)
            return null;
        try
        {
            return CursorBitmap.Read(dc, fileCursor, true);
        }
        finally
        {
            Native.DestroyCursor(fileCursor);
        }
    }

    private static void RestorePersonIfNeeded(IntPtr dc, CursorBitmap reference, int width, int height)
    {
        CursorBitmap current = CursorBitmap.Read(dc, Native.LoadCursorW(IntPtr.Zero, new IntPtr(PersonSelectId)), true);
        if (current != null && current.LooksLike(reference))
            return;

        IntPtr replacement = LoadPersonFile(width, height);
        if (replacement != IntPtr.Zero && !Native.SetSystemCursor(replacement, PersonSelectId))
            Native.DestroyCursor(replacement);
    }

    private static IntPtr LoadPersonFile(int width, int height)
    {
        return Native.LoadImageW(IntPtr.Zero, PersonFile, 2, width, height, 0x0010);
    }

    private sealed class CursorBitmap
    {
        public readonly int Width;
        public readonly int Height;
        private readonly uint hotX;
        private readonly uint hotY;
        private readonly byte[] pixels;

        private CursorBitmap(int width, int height, uint x, uint y, byte[] pixels)
        {
            Width = width;
            Height = height;
            hotX = x;
            hotY = y;
            this.pixels = pixels;
        }

        public static CursorBitmap Read(IntPtr dc, IntPtr handle, bool includePixels)
        {
            Native.ICONINFO icon;
            if (handle == IntPtr.Zero || !Native.GetIconInfo(handle, out icon))
                return null;

            try
            {
                Native.BITMAP bitmap;
                int structureSize = Marshal.SizeOf(typeof(Native.BITMAP));
                if (icon.Color == IntPtr.Zero || Native.GetObjectW(icon.Color, structureSize, out bitmap) == 0)
                    return null;
                if (bitmap.Width <= 0 || bitmap.Height <= 0 || bitmap.Width > 1024 || bitmap.Height > 1024)
                    return null;
                if (!includePixels)
                    return new CursorBitmap(bitmap.Width, bitmap.Height, icon.X, icon.Y, null);

                var header = new Native.BITMAPINFOHEADER
                {
                    Size = (uint)Marshal.SizeOf(typeof(Native.BITMAPINFOHEADER)),
                    Width = bitmap.Width,
                    Height = -bitmap.Height,
                    Planes = 1,
                    BitCount = 32
                };
                var bgra = new byte[bitmap.Width * bitmap.Height * 4];
                int count = Native.GetDIBits(dc, icon.Color, 0, (uint)bitmap.Height, bgra, ref header, 0);
                return count == bitmap.Height ? new CursorBitmap(bitmap.Width, bitmap.Height, icon.X, icon.Y, bgra) : null;
            }
            finally
            {
                if (icon.Color != IntPtr.Zero)
                    Native.DeleteObject(icon.Color);
                if (icon.Mask != IntPtr.Zero)
                    Native.DeleteObject(icon.Mask);
            }
        }

        public bool LooksLike(CursorBitmap expected)
        {
            if (Width != expected.Width || Height != expected.Height ||
                Math.Abs((long)hotX - expected.hotX) > 1 || Math.Abs((long)hotY - expected.hotY) > 1)
                return false;

            long opacity = 0;
            long opacityDifference = 0;
            long rgbDifference = 0;
            long solidChannels = 0;
            for (int pixel = 0; pixel < pixels.Length; pixel += 4)
            {
                int actualAlpha = pixels[pixel + 3];
                int expectedAlpha = expected.pixels[pixel + 3];
                opacity += expectedAlpha;
                opacityDifference += Math.Abs(actualAlpha - expectedAlpha);
                if (actualAlpha >= 192 && expectedAlpha >= 192)
                {
                    rgbDifference += Math.Abs(pixels[pixel] - expected.pixels[pixel]);
                    rgbDifference += Math.Abs(pixels[pixel + 1] - expected.pixels[pixel + 1]);
                    rgbDifference += Math.Abs(pixels[pixel + 2] - expected.pixels[pixel + 2]);
                    solidChannels += 3;
                }
            }
            // The system's resampling can differ slightly from LoadImageW on edges and in the hotspot.
            return opacity > 0 && opacityDifference * 100 <= opacity * 16 &&
                   solidChannels > 0 && rgbDifference <= solidChannels * 42;
        }
    }

    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct ICONINFO
        {
            public int IsIcon;
            public uint X, Y;
            public IntPtr Mask, Color;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BITMAP
        {
            public int Type, Width, Height, RowBytes;
            public ushort Planes, BitsPerPixel;
            public IntPtr Bits;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BITMAPINFOHEADER
        {
            public uint Size;
            public int Width, Height;
            public ushort Planes, BitCount;
            public uint Compression, ImageSize;
            public int XPelsPerMeter, YPelsPerMeter;
            public uint ColorsUsed, ImportantColors;
        }

        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll", ExactSpelling = true)] internal static extern IntPtr LoadCursorW(IntPtr instance, IntPtr resource);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern IntPtr LoadImageW(IntPtr instance, string name, uint type, int width, int height, uint flags);
        [DllImport("user32.dll")] internal static extern bool DestroyCursor(IntPtr cursor);
        [DllImport("user32.dll")] internal static extern bool SetSystemCursor(IntPtr cursor, uint id);
        [DllImport("user32.dll")] internal static extern bool GetIconInfo(IntPtr cursor, out ICONINFO icon);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr value);
        [DllImport("gdi32.dll", ExactSpelling = true)] internal static extern int GetObjectW(IntPtr value, int size, out BITMAP bitmap);
        [DllImport("gdi32.dll")]
        internal static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint first, uint count,
                                             [Out] byte[] pixels, ref BITMAPINFOHEADER header, uint colors);
    }
}
