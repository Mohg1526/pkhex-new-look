using System.Drawing.Drawing2D;
using System.Drawing.Text;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>Colors, fonts and drawing helpers for the new look. Everything is drawn in pixels.</summary>
internal static class Theme
{
    public static readonly Color Bg = C(0x1C1A47);
    public static readonly Color Bar = C(0x15133A);
    public static readonly Color BarLine = C(0x3A3390);
    public static readonly Color Panel = C(0x4B43A6);
    public static readonly Color PanelEdge = C(0x6A62C9);
    public static readonly Color PanelHead = C(0x3A3390);
    public static readonly Color Row = C(0x5C54B8);
    public static readonly Color EmptyTile = C(0x433C9A);
    public static readonly Color Pill = C(0xF3F1FF);
    public static readonly Color PillHover = C(0xFFFFFF);
    public static readonly Color PillDown = C(0xDCD8FA);
    public static readonly Color Ink = C(0x1E1B4B);
    public static readonly Color LabelInk = C(0x4B43A6);
    public static readonly Color Muted = C(0xD6D2FF);
    public static readonly Color Accent = C(0xC5F04A);
    public static readonly Color AccentHover = C(0xD4F76E);
    public static readonly Color AccentGlow = C(0xE8FF9A);
    public static readonly Color Orange = C(0xF7A21B);
    public static readonly Color Track = C(0x2C2775);
    public static readonly Color TrackLight = C(0xCFCAF2);
    public static readonly Color Up = C(0xFF8FA0);
    public static readonly Color Down = C(0x8FC2FF);
    public static readonly Color UpInk = C(0xC0263F);
    public static readonly Color DownInk = C(0x2F5FD0);
    public static readonly Color Deep = C(0x26235E);
    public static readonly Color Good = C(0x6EE7A0);
    public static readonly Color Warn = C(0xFFD08A);
    public static readonly Color WarnInk = C(0x9A3412);
    public static readonly Color Neutral = C(0xCFCAF2);
    /// <summary>The fill of a hold-to-confirm button (Release, Delete).</summary>
    public static readonly Color Danger = C(0xD6455B);

    public static Color C(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    // Type colors in PKHeX's type order: Normal, Fighting, Flying, Poison, Ground, Rock, Bug, Ghost, Steel,
    // Fire, Water, Grass, Electric, Psychic, Ice, Dragon, Dark, Fairy. Dark enough for white text.
    private static readonly int[] TypeRgb =
        [0x6B6B6B, 0xA8321E, 0x4F6BB8, 0x7B2F9E, 0x8B5A2B, 0x7A6A2E, 0x55701A, 0x5B3C88, 0x4F6B7A,
         0xC9381E, 0x2563C9, 0x2E7D32, 0xA16207, 0xC2185B, 0x1F7A8C, 0x4C3FBF, 0x3D3535, 0xB4237A];

    public static Color TypeColor(int type) => (uint)type < TypeRgb.Length ? C(TypeRgb[type]) : C(0x6B6B6B);

    public static string TypeName(int type)
    {
        var list = GameInfo.Strings.types;
        return (uint)type < list.Length ? list[type] : "???";
    }

    private static readonly Dictionary<(float, int), Font> Fonts = [];

    /// <summary>A font sized in pixels. weight: 0 regular, 1 bold, 2 extra bold.</summary>
    public static Font F(float px, int weight = 1)
    {
        if (Fonts.TryGetValue((px, weight), out var f))
            return f;
        f = weight switch
        {
            2 => new Font("Segoe UI Black", px, FontStyle.Regular, GraphicsUnit.Pixel),
            1 => new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel),
            _ => new Font("Segoe UI Semibold", px, FontStyle.Regular, GraphicsUnit.Pixel),
        };
        Fonts[(px, weight)] = f;
        return f;
    }

    public static void Smooth(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 1)
        {
            p.AddRectangle(r);
            return p;
        }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Fill(Graphics g, RectangleF r, float radius, Color c)
    {
        using var p = Round(r, radius);
        using var b = new SolidBrush(c);
        g.FillPath(b, p);
    }

    public static void Stroke(Graphics g, RectangleF r, float radius, Color c, float width)
    {
        using var p = Round(r, radius);
        using var pen = new Pen(c, width);
        g.DrawPath(pen, p);
    }

    /// <summary>The lime "picked" look: a soft outer ring and a lime fill.</summary>
    public static void FillSelected(Graphics g, RectangleF r, float radius)
    {
        var ring = RectangleF.Inflate(r, -1.5f, -1.5f);
        Fill(g, r, radius, AccentGlow);
        Fill(g, RectangleF.Inflate(ring, -1.5f, -1.5f), Math.Max(0, radius - 3), Accent);
    }

    private static readonly Bitmap MeasureBitmap = new(1, 1);
    private static readonly Graphics MeasureGraphics = Graphics.FromImage(MeasureBitmap);

    public static SizeF Measure(string s, Font f)
    {
        lock (MeasureGraphics)
        {
            MeasureGraphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            return MeasureGraphics.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic);
        }
    }

    public static float MeasureWrapped(string s, Font f, float width)
    {
        lock (MeasureGraphics)
        {
            MeasureGraphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            return MeasureGraphics.MeasureString(s, f, (int)Math.Max(1, width)).Height;
        }
    }

    public static void Text(Graphics g, string s, Font f, Color c, RectangleF r,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool wrap = false)
    {
        // Typographic layout, so text takes exactly the width Measure() says (no hidden padding).
        using var sf = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = h,
            LineAlignment = v,
            Trimming = StringTrimming.EllipsisCharacter,
        };
        sf.FormatFlags = (wrap ? 0 : StringFormatFlags.NoWrap) | StringFormatFlags.LineLimit;
        using var b = new SolidBrush(c);
        g.DrawString(s, f, b, r, sf);
    }

    /// <summary>Draws a pixel-art sprite scaled up without blurring.</summary>
    /// <summary>Draws an image see-through (alpha 0 to 1), smoothly scaled. For fades.</summary>
    public static void Faded(Graphics g, Image img, RectangleF dest, float alpha)
    {
        if (alpha <= 0.01f)
            return;
        using var attrs = new System.Drawing.Imaging.ImageAttributes();
        attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Clamp(alpha, 0, 1) });
        var mode = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.DrawImage(img, Rectangle.Round(dest), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attrs);
        g.InterpolationMode = mode;
    }

    /// <summary>A pixel-art sprite, see-through (alpha 0 to 1), for fading pictures in.</summary>
    public static void Sprite(Graphics g, Image? img, RectangleF dest, float alpha)
    {
        if (img is null)
            return;
        if (alpha >= 0.99f)
        {
            Sprite(g, img, dest);
            return;
        }
        using var attrs = new System.Drawing.Imaging.ImageAttributes();
        attrs.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Clamp(alpha, 0, 1) });
        var mode = g.InterpolationMode;
        var offset = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(img, new[] { dest.Location, new PointF(dest.Right, dest.Top), new PointF(dest.Left, dest.Bottom) }, new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, attrs);
        g.InterpolationMode = mode;
        g.PixelOffsetMode = offset;
    }

    public static void Sprite(Graphics g, Image? img, RectangleF dest)
    {
        if (img is null)
            return;
        var mode = g.InterpolationMode;
        var offset = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(img, dest);
        g.InterpolationMode = mode;
        g.PixelOffsetMode = offset;
    }

    /// <summary>A sprite fitted inside a box at the biggest whole-number scale, centered.</summary>
    public static void SpriteFit(Graphics g, Image? img, RectangleF box, int maxScale = 4)
    {
        if (img is null)
            return;
        int scale = Math.Max(1, Math.Min(maxScale, (int)Math.Min(box.Width / img.Width, box.Height / img.Height)));
        float w = img.Width * scale, h = img.Height * scale;
        Sprite(g, img, new RectangleF(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h));
    }

    /// <summary>A small left or right chevron.</summary>
    public static void Chevron(Graphics g, RectangleF r, int direction, Color c, float width = 3)
    {
        using var pen = new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, s = Math.Min(r.Width, r.Height) / 4;
        if (direction < 0)
            g.DrawLines(pen, [new PointF(cx + s / 2, cy - s), new PointF(cx - s / 2, cy), new PointF(cx + s / 2, cy + s)]);
        else
            g.DrawLines(pen, [new PointF(cx - s / 2, cy - s), new PointF(cx + s / 2, cy), new PointF(cx - s / 2, cy + s)]);
    }

    /// <summary>Simple line icons for the six stats, in display order HP, Atk, Def, SpA, SpD, Spe.</summary>
    public static void StatIcon(Graphics g, int stat, RectangleF r, Color c)
    {
        float s = Math.Min(r.Width, r.Height) / 24f;
        var state = g.Save();
        g.TranslateTransform(r.X + (r.Width - 24 * s) / 2, r.Y + (r.Height - 24 * s) / 2);
        g.ScaleTransform(s, s);
        using var pen = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        switch (stat)
        {
            case 0: // heart
                using (var p = new GraphicsPath())
                {
                    p.AddBezier(12, 20, 5, 15.6f, 4, 11, 5, 8.5f);
                    p.AddBezier(5, 8.5f, 6, 5, 10.5f, 4.5f, 12, 7.5f);
                    p.AddBezier(12, 7.5f, 13.5f, 4.5f, 18, 5, 19, 8.5f);
                    p.AddBezier(19, 8.5f, 20, 11, 19, 15.6f, 12, 20);
                    g.DrawPath(pen, p);
                }
                break;
            case 1: // burst
                g.DrawLine(pen, 12, 3, 12, 8); g.DrawLine(pen, 12, 16, 12, 21);
                g.DrawLine(pen, 3, 12, 8, 12); g.DrawLine(pen, 16, 12, 21, 12);
                g.DrawLine(pen, 5.6f, 5.6f, 9.1f, 9.1f); g.DrawLine(pen, 14.9f, 14.9f, 18.4f, 18.4f);
                g.DrawLine(pen, 5.6f, 18.4f, 9.1f, 14.9f); g.DrawLine(pen, 14.9f, 9.1f, 18.4f, 5.6f);
                break;
            case 2: // shield
            case 4: // shield with a dot
                g.DrawPolygon(pen, [new PointF(12, 3), new PointF(19, 6), new PointF(19, 11), new PointF(12, 21), new PointF(5, 11), new PointF(5, 6)]);
                if (stat == 4)
                    g.DrawEllipse(pen, 9.5f, 8.5f, 5, 5);
                break;
            case 3: // target
                g.DrawEllipse(pen, 4, 4, 16, 16);
                g.DrawEllipse(pen, 8, 8, 8, 8);
                break;
            default: // speed lines
                g.DrawLine(pen, 3, 8, 11, 8); g.DrawLine(pen, 1, 12, 12, 12); g.DrawLine(pen, 3, 16, 11, 16);
                g.DrawLines(pen, [new PointF(14, 6), new PointF(20, 12), new PointF(14, 18)]);
                break;
        }
        g.Restore(state);
    }

    /// <summary>The two faint rings drawn behind every screen.</summary>
    public static void Rings(Graphics g, Rectangle area)
    {
        using var thick = new Pen(Color.FromArgb(13, 255, 255, 255), 44);
        using var thin = new Pen(Color.FromArgb(10, 255, 255, 255), 26);
        float cx = area.Right - 180, cy = area.Bottom - 140;
        g.DrawEllipse(thick, cx - 330, cy - 330, 660, 660);
        g.DrawEllipse(thin, cx - 190, cy - 190, 380, 380);
    }
}
