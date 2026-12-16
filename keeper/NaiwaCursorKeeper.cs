using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Naiwa Cursor Theme Keeper")]
[assembly: AssemblyDescription("Keeps the Naiwa cursor scheme at the user's chosen visual size.")]
[assembly: AssemblyVersion("1.1.0.0")]

internal static class NaiwaCursorKeeper
{
    private const string Scheme = "NaiwaCursors";
    private const string CursorRegistry = @"Control Panel\Cursors";
    private const int PollMilliseconds = 1200;
    private const int FullCheckEvery = 5;
    private static readonly string CursorDirectory = AppDomain.CurrentDomain.BaseDirectory;
    private static readonly CursorRole[] Roles =
    {
        new CursorRole("Arrow", "normal_select.cur", 32512),
        new CursorRole("IBeam", "text_select.cur", 32513),
        new CursorRole("Hand", "link_select.cur", 32649),
        new CursorRole("AppStarting", "working_in_background.cur", 32650),
        new CursorRole("SizeNS", "vertical_resize.cur", 32645),
        new CursorRole("SizeWE", "horizontal_resize.cur", 32644),
        new CursorRole("SizeNWSE", "diagonal_resize_nwse.cur", 32642),
        new CursorRole("SizeNESW", "diagonal_resize_nesw.cur", 32643),
        new CursorRole("SizeAll", "move.cur", 32646),
        new CursorRole("Help", "help_select.cur", 32651),
        new CursorRole("No", "unavailable.cur", 32648),
        new CursorRole("Wait", "busy.cur", 32514),
        new CursorRole("UpArrow", "alternate_select.cur", 32516),
        new CursorRole("Crosshair", "precision_select.cur", 32515),
        new CursorRole("NWPen", "handwriting.cur", 32631),
        new CursorRole("Pin", "location_select.cur", 32671),
        new CursorRole("Person", "person_select.cur", 32672)
    };
    private static readonly CursorRole Arrow = Roles[0];
    private static readonly CursorRole Person = Roles[Roles.Length - 1];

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
        for (int tick = 0; ; tick = (tick + 1) % FullCheckEvery)
        {
            if (NaiwaIsActive())
            {
                // Use Windows' DPI-aware nominal size as the reference, rather than the
                // already enlarged live cursor. This keeps repeated checks stable.
                int width = (Native.GetSystemMetrics(13) * 9 + 4) / 8;
                int height = (Native.GetSystemMetrics(14) * 9 + 4) / 8;
                if (width > 0 && height > 0)
                {
                    bool arrowRestored = Arrow.RestoreIfNeeded(dc, width, height);
                    bool personRestored = Person.RestoreIfNeeded(dc, width, height);
                    if (tick == 0 || arrowRestored || personRestored)
                        foreach (CursorRole role in Roles)
                            if (role != Arrow && role != Person)
                                role.RestoreIfNeeded(dc, width, height);
                }
            }
            Thread.Sleep(PollMilliseconds);
        }
    }

    private static bool NaiwaIsActive()
    {
        if (!File.Exists(Person.Path))
            return false;
        using (RegistryKey settings = Registry.CurrentUser.OpenSubKey(CursorRegistry, true))
        {
            if (settings == null || !Scheme.Equals(settings.GetValue("") as string, StringComparison.Ordinal) ||
                !Arrow.Path.Equals(settings.GetValue("Arrow") as string, StringComparison.OrdinalIgnoreCase))
                return false;
            if (!Person.Path.Equals(settings.GetValue("Person") as string, StringComparison.OrdinalIgnoreCase))
                settings.SetValue("Person", Person.Path, RegistryValueKind.ExpandString);
            return true;
        }
    }

    private sealed class CursorRole
    {
        public readonly string Name;
        public readonly string Path;
        public readonly int Id;
        private CursorBitmap reference;
        private int referenceWidth;
        private int referenceHeight;
        private DateTime referenceWriteTime;

        public CursorRole(string name, string file, int id)
        {
            Name = name;
            Path = System.IO.Path.Combine(CursorDirectory, file);
            Id = id;
        }

        public bool RestoreIfNeeded(IntPtr dc, int width, int height)
        {
            DateTime writeTime = File.GetLastWriteTimeUtc(Path);
            if (reference == null || width != referenceWidth || height != referenceHeight || writeTime != referenceWriteTime)
            {
                IntPtr fileCursor = LoadFile(width, height);
                if (fileCursor == IntPtr.Zero)
                    return false;
                try
                {
                    reference = CursorBitmap.Read(dc, fileCursor, true);
                    referenceWidth = width;
                    referenceHeight = height;
                    referenceWriteTime = writeTime;
                }
                finally
                {
                    Native.DestroyCursor(fileCursor);
                }
            }
            if (reference == null)
                return false;
            CursorBitmap current = CursorBitmap.Read(dc, Native.LoadCursorW(IntPtr.Zero, new IntPtr(Id)), true);
            if (current != null && current.LooksLike(reference))
                return false;
            IntPtr replacement = LoadFile(width, height);
            if (replacement == IntPtr.Zero)
                return false;
            if (Native.SetSystemCursor(replacement, (uint)Id))
                return true;
            Native.DestroyCursor(replacement);
            return false;
        }

        private IntPtr LoadFile(int width, int height)
        {
            return Native.LoadImageW(IntPtr.Zero, Path, 2, width, height, 0x0010);
        }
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
