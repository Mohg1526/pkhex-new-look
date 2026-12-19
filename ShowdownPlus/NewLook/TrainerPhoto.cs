using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Scarlet/Violet's trainer card pictures, which live in the save: the big card photo and the small icon.
/// PKHeX can show them (DXT1 textures, 4×4 blocks of 8 bytes in reading order); this also writes new ones.
/// </summary>
internal static class SVPictures
{
    public const string Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*";

    public sealed record Kind(string Name, uint Data, uint Width, uint Height, uint Initial, int FallbackW, int FallbackH);

    // Block keys, the same ones PKHeX uses (SaveBlockAccessor9SV).
    public static readonly Kind Photo = new("card photo", 0x14C5A101, 0xFEAA87DA, 0x5361CEB5, 0xF8B14C88, 1440, 864);
    public static readonly Kind Icon = new("icon", 0xD41F4FC4, 0x8FAB2C4D, 0x0B384C24, 0xBCB6F239, 352, 352);

    /// <summary>The picture's size in pixels, or null when this save's picture isn't the shape we expect.</summary>
    public static Size? SizeOf(SAV9SV sav, Kind k)
    {
        int len;
        try { len = sav.Accessor.GetBlock(k.Data).Data.Length; }
        catch { return null; }
        try
        {
            int w = (int)sav.Accessor.GetBlockValue<uint>(k.Width), h = (int)sav.Accessor.GetBlockValue<uint>(k.Height);
            if (w > 0 && h > 0 && w % 4 == 0 && h % 4 == 0 && w * h / 2 == len)
                return new Size(w, h);
        }
        catch { /* a fresh save has no size written yet */ }
        return k.FallbackW * k.FallbackH / 2 == len ? new Size(k.FallbackW, k.FallbackH) : null;
    }

    public static byte[]? Read(SAV9SV sav, Kind k, bool initial = false)
    {
        try { return sav.Accessor.GetBlock(initial ? k.Initial : k.Data).Data.ToArray(); }
        catch { return null; }
    }

    public static void Write(SAV9SV sav, Kind k, byte[] data)
    {
        var block = sav.Accessor.GetBlock(k.Data);
        if (block.Data.Length != data.Length)
            throw new InvalidOperationException("The picture is the wrong size for this save.");
        data.AsSpan().CopyTo(block.Data);
    }

    /// <summary>Turns save data into a picture to show.</summary>
    public static Bitmap? Decode(byte[]? data, Size size)
    {
        if (data is null || data.Length != size.Width * size.Height / 2)
            return null;
        var pixels = DXT1.Decompress(data, size.Width, size.Height); // B, G, R, A per pixel
        var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        var lockData = bmp.LockBits(new Rectangle(0, 0, size.Width, size.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < size.Height; y++)
                Marshal.Copy(pixels, y * size.Width * 4, lockData.Scan0 + y * lockData.Stride, size.Width * 4);
        }
        finally { bmp.UnlockBits(lockData); }
        return bmp;
    }

    /// <summary>Loads a picture file, crops it to the right shape (from the middle), and makes save data from it.</summary>
    public static byte[] FromFile(string file, Size size)
    {
        using var ms = new MemoryStream(File.ReadAllBytes(file));
        using var src = Image.FromStream(ms);
        using var fitted = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(fitted))
        {
            g.Clear(Color.Black); // see-through parts become black, as the game has no see-through
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float scale = Math.Max((float)size.Width / src.Width, (float)size.Height / src.Height);
            float w = src.Width * scale, h = src.Height * scale;
            g.DrawImage(src, (size.Width - w) / 2, (size.Height - h) / 2, w, h);
        }
        return Encode(fitted);
    }

    /// <summary>DXT1 (BC1) compression: each 4×4 block keeps two colors and two in between.</summary>
    public static byte[] Encode(Bitmap bmp)
    {
        int width = bmp.Width, height = bmp.Height;
        var lockData = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var px = new byte[width * height * 4];
        try
        {
            for (int y = 0; y < height; y++)
                Marshal.Copy(lockData.Scan0 + y * lockData.Stride, px, y * width * 4, width * 4);
        }
        finally { bmp.UnlockBits(lockData); }

        int bx = width / 4, by = height / 4;
        var output = new byte[bx * by * 8];
        Span<int> r = stackalloc int[16], gr = stackalloc int[16], b = stackalloc int[16];
        Span<int> pr = stackalloc int[4], pg = stackalloc int[4], pb = stackalloc int[4];
        for (int y = 0; y < by; y++)
        {
            for (int x = 0; x < bx; x++)
            {
                for (int i = 0; i < 16; i++)
                {
                    int p = (((y * 4) + (i / 4)) * width + (x * 4) + (i % 4)) * 4;
                    b[i] = px[p]; gr[i] = px[p + 1]; r[i] = px[p + 2];
                }
                EncodeBlock(r, gr, b, pr, pg, pb, output.AsSpan(((y * bx) + x) * 8, 8));
            }
        }
        return output;
    }

    private static void EncodeBlock(Span<int> r, Span<int> g, Span<int> b, Span<int> pr, Span<int> pg, Span<int> pb, Span<byte> dest)
    {
        // Pick the two end colors along the block's main color direction (corners of its color box).
        int minR = 255, minG = 255, minB = 255, maxR = 0, maxG = 0, maxB = 0;
        double mr = 0, mg = 0, mb = 0;
        for (int i = 0; i < 16; i++)
        {
            minR = Math.Min(minR, r[i]); maxR = Math.Max(maxR, r[i]);
            minG = Math.Min(minG, g[i]); maxG = Math.Max(maxG, g[i]);
            minB = Math.Min(minB, b[i]); maxB = Math.Max(maxB, b[i]);
            mr += r[i]; mg += g[i]; mb += b[i];
        }
        mr /= 16; mg /= 16; mb /= 16;
        double crg = 0, crb = 0, cgb = 0;
        for (int i = 0; i < 16; i++)
        {
            crg += (r[i] - mr) * (g[i] - mg);
            crb += (r[i] - mr) * (b[i] - mb);
            cgb += (g[i] - mg) * (b[i] - mb);
        }
        // Flip the green/blue ends when they run against red (or, for a red-less block, against each other).
        bool flipG = Math.Abs(crg) + Math.Abs(crb) > 0 ? crg < 0 : false;
        bool flipB = Math.Abs(crg) + Math.Abs(crb) > 0 ? crb < 0 : cgb < 0;
        int r0 = maxR, g0 = flipG ? minG : maxG, b0 = flipB ? minB : maxB;
        int r1 = minR, g1 = flipG ? maxG : minG, b1 = flipB ? maxB : minB;
        // Pull the ends in a little: the result looks closer on average.
        static int In(int a, int z) => a + (z - a) / 16;
        (r0, r1) = (In(r0, r1), In(r1, r0));
        (g0, g1) = (In(g0, g1), In(g1, g0));
        (b0, b1) = (In(b0, b1), In(b1, b0));

        ushort c0 = To565(r0, g0, b0), c1 = To565(r1, g1, b1);
        if (c0 < c1)
            (c0, c1) = (c1, c0);
        uint indices = 0;
        if (c0 != c1)
        {
            From565(c0, out pr[0], out pg[0], out pb[0]);
            From565(c1, out pr[1], out pg[1], out pb[1]);
            // The same in-between colors the decoder makes.
            pr[2] = pr[0] + (int)((pr[1] - pr[0]) / 3f); pg[2] = pg[0] + (int)((pg[1] - pg[0]) / 3f); pb[2] = pb[0] + (int)((pb[1] - pb[0]) / 3f);
            pr[3] = pr[0] + (int)((pr[1] - pr[0]) * 2f / 3f); pg[3] = pg[0] + (int)((pg[1] - pg[0]) * 2f / 3f); pb[3] = pb[0] + (int)((pb[1] - pb[0]) * 2f / 3f);
            for (int i = 0; i < 16; i++)
            {
                int best = 0, bestErr = int.MaxValue;
                for (int c = 0; c < 4; c++)
                {
                    int dr = r[i] - pr[c], dg = g[i] - pg[c], db = b[i] - pb[c];
                    int err = (dr * dr * 3) + (dg * dg * 4) + (db * db * 2);
                    if (err < bestErr) { bestErr = err; best = c; }
                }
                indices |= (uint)best << (i * 2);
            }
        }
        dest[0] = (byte)c0; dest[1] = (byte)(c0 >> 8);
        dest[2] = (byte)c1; dest[3] = (byte)(c1 >> 8);
        dest[4] = (byte)indices; dest[5] = (byte)(indices >> 8); dest[6] = (byte)(indices >> 16); dest[7] = (byte)(indices >> 24);
    }

    private static ushort To565(int r, int g, int b) =>
        (ushort)((Math.Clamp((r * 31 + 127) / 255, 0, 31) << 11) | (Math.Clamp((g * 63 + 127) / 255, 0, 63) << 5) | Math.Clamp((b * 31 + 127) / 255, 0, 31));

    private static void From565(ushort c, out int r, out int g, out int b)
    {
        r = (c >> 11) & 0x1F; g = (c >> 5) & 0x3F; b = c & 0x1F;
        r = (r << 3) | (r >> 2); g = (g << 2) | (g >> 4); b = (b << 3) | (b >> 2);
    }
}

/// <summary>A picture frame: shows the picture (filling the frame), or an empty spot. Click it or drop a picture on it.</summary>
internal sealed class TrainerPhotoView : Drawn
{
    private Image? image;
    public event Action<string>? Dropped;
    public string EmptyText { get; set; } = "+ Add a picture";
    public string? Caption { get; set; }

    public TrainerPhotoView()
    {
        Cursor = Cursors.Hand;
        AllowDrop = true;
    }

    public Image? Image
    {
        get => image;
        set
        {
            var old = image;
            image = value;
            if (!ReferenceEquals(old, value))
                old?.Dispose();
            Invalidate();
        }
    }

    protected override bool IsButton => true;

    protected override void OnDragEnter(DragEventArgs e)
    {
        e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
        base.OnDragEnter(e);
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
            Dropped?.Invoke(files[0]);
        base.OnDragDrop(e);
    }

    protected override void Draw(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 1, Width - 3, Height - 3);
        using var path = Theme.Round(r, 14);
        if (image is null)
        {
            using (var fill = new SolidBrush(Hover ? Theme.Row : Theme.EmptyTile))
                g.FillPath(fill, path);
            using (var pen = new Pen(Theme.PanelEdge, 2) { DashStyle = DashStyle.Dash })
                g.DrawPath(pen, path);
            Theme.Text(g, EmptyText, Theme.F(13, 2), Color.White, r, StringAlignment.Center);
            return;
        }
        var state = g.Save();
        g.SetClip(path);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        float scale = Math.Max(r.Width / image.Width, r.Height / image.Height);
        float w = image.Width * scale, h = image.Height * scale;
        g.DrawImage(image, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        if (Hover)
        {
            using var shade = new SolidBrush(Color.FromArgb(120, 0, 0, 0));
            g.FillRectangle(shade, r);
            Theme.Text(g, "Change picture", Theme.F(14, 2), Color.White, r, StringAlignment.Center);
        }
        g.Restore(state);
        using var edge = new Pen(Theme.PanelEdge, 2);
        g.DrawPath(edge, path);
    }
}
