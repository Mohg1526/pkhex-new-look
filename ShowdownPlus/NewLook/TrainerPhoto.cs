using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using PKHeX.Core;

namespace ShowdownPlus.NewLook;

/// <summary>
/// Your own picture on the trainer card, picked from your computer. It's kept in the plugin's folder
/// (one per trainer) and only shows in PKHeX: the games can't show it.
/// </summary>
internal static class TrainerPictures
{
    public const string Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*";
    private const int MaxSide = 512;

    /// <summary>One picture per trainer: by name and ID, so each save keeps its own.</summary>
    public static string Key(SaveFile sav)
    {
        string name;
        try { name = sav.OT; } catch { name = ""; }
        uint id;
        try { id = sav.ID32; } catch { id = 0; }
        var safe = new string(name.Where(char.IsLetterOrDigit).ToArray());
        return $"{(safe.Length == 0 ? "trainer" : safe)}-{id:X8}";
    }

    private static string PathFor(string folder, string key) => Path.Combine(folder, "pictures", key + ".png");

    public static Image? Load(string folder, string key)
    {
        try
        {
            var file = PathFor(folder, key);
            if (!File.Exists(file))
                return null;
            // Read into memory so the file isn't kept locked.
            using var ms = new MemoryStream(File.ReadAllBytes(file));
            using var img = Image.FromStream(ms);
            return new Bitmap(img);
        }
        catch { return null; }
    }

    /// <summary>Copies the picture in (shrunk to at most 512 pixels a side). Returns the error, or null when it worked.</summary>
    public static string? Store(string folder, string key, string source)
    {
        try
        {
            using var ms = new MemoryStream(File.ReadAllBytes(source));
            using var img = Image.FromStream(ms);
            double scale = Math.Min(1.0, (double)MaxSide / Math.Max(img.Width, img.Height));
            int w = Math.Max(1, (int)(img.Width * scale)), h = Math.Max(1, (int)(img.Height * scale));
            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(img, 0, 0, w, h);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(PathFor(folder, key))!);
            bmp.Save(PathFor(folder, key), ImageFormat.Png);
            return null;
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            return "That file isn't a picture PKHeX can read. Try a PNG or JPG.";
        }
        catch (Exception ex)
        {
            return "Couldn't use that picture: " + ex.Message;
        }
    }

    public static void Remove(string folder, string key)
    {
        try { File.Delete(PathFor(folder, key)); } catch { }
    }
}

/// <summary>The picture frame: your picture cropped to fill it, or a "+ Add your picture" spot. Click it or drop a picture on it.</summary>
internal sealed class TrainerPhotoView : Drawn
{
    private Image? image;
    public event Action<string>? Dropped;

    public TrainerPhotoView()
    {
        Cursor = Cursors.Hand;
        AllowDrop = true;
        AccessibleName = "Your trainer picture";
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
        using var path = Theme.Round(r, 18);
        if (image is null)
        {
            using (var fill = new SolidBrush(Hover ? Theme.Row : Theme.EmptyTile))
                g.FillPath(fill, path);
            using (var pen = new Pen(Theme.PanelEdge, 2) { DashStyle = DashStyle.Dash })
                g.DrawPath(pen, path);
            // A simple person shape.
            float cx = r.X + r.Width / 2, s = Math.Min(r.Width, r.Height);
            using var ink = new SolidBrush(Color.FromArgb(150, Theme.Muted));
            g.FillEllipse(ink, cx - s * 0.13f, r.Y + s * 0.16f, s * 0.26f, s * 0.26f);
            using (var body = Theme.Round(new RectangleF(cx - s * 0.24f, r.Y + s * 0.46f, s * 0.48f, s * 0.24f), s * 0.12f))
                g.FillPath(ink, body);
            Theme.Text(g, "+ Add your picture", Theme.F(13, 2), Color.White, new RectangleF(r.X, r.Bottom - s * 0.26f, r.Width, s * 0.2f), StringAlignment.Center);
            return;
        }
        var state = g.Save();
        g.SetClip(path);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        // Fill the frame, cropping the longer side.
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
