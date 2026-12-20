using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace BextInstaller;

/// <summary>The artwork at the top of the window, with the title on it.</summary>
public class Banner : Control
{
    private readonly Image art = LoadPicture("Banner.jpg");

    /// <summary>A picture, because the BattleTech font is not on every PC.</summary>
    private readonly Image title = LoadPicture("BannerTitle.png");

    public Banner()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "UBERTIT: Unofficial BattleTech Extended: Tactics Installer Tool";
    }

    private static Image LoadPicture(string name)
    {
        // The stream stays open, because the picture reads from it for as long as it is shown.
        return Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream(name));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width == 0 || Height == 0)
        {
            return; // a gradient cannot be empty
        }
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half; // or the edges blend with the background
        DrawArt(e.Graphics);
        DrawTitle(e.Graphics);
    }

    /// <summary>Fills the whole banner. What does not fit is cut off.</summary>
    private void DrawArt(Graphics graphics)
    {
        var scale = Math.Max(Width / (float)art.Width, Height / (float)art.Height);
        var size = new SizeF(art.Width * scale, art.Height * scale);

        // The 'Mechs are above the middle, so more is cut off at the bottom than at the top.
        var left = (Width - size.Width) * 0.5f;
        var top = (Height - size.Height) * 0.25f;
        graphics.DrawImage(art, left, top, size.Width, size.Height);
    }

    /// <summary>Puts the title at the bottom left, on a shadow that keeps it readable.</summary>
    private void DrawTitle(Graphics graphics)
    {
        var scale = Math.Min(Width * 0.7f / title.Width, Height * 0.6f / title.Height);
        var size = new SizeF(title.Width * scale, title.Height * scale);
        var margin = size.Height * 0.3f;

        var shadowArea = RectangleF.FromLTRB(0, Math.Max(0, Height - size.Height * 2.2f), Width, Height);
        using (var shadow = new LinearGradientBrush(shadowArea, Color.Transparent, Color.FromArgb(200, Color.Black), LinearGradientMode.Vertical))
        {
            shadow.WrapMode = WrapMode.TileFlipXY; // or the first line of the shadow is black
            graphics.FillRectangle(shadow, shadowArea);
        }
        graphics.DrawImage(title, margin, Height - margin - size.Height, size.Width, size.Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            art.Dispose();
            title.Dispose();
        }
        base.Dispose(disposing);
    }
}
