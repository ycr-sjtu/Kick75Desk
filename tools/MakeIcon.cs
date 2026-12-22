using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
class MakeIcon
{
    static void Box(Graphics g, string color, int x, int y, int w, int h, int d)
    {
        using (var path = new GraphicsPath()) using (var brush = new SolidBrush(ColorTranslator.FromHtml(color)))
        {
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(brush, path);
        }
    }
    public static void Main()
    {
        using (var fs = File.Create("build/Kick.ico")) using (var writer = new BinaryWriter(fs))
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            foreach (int size in sizes)
            {
                using (var bmp = new Bitmap(size, size)) using (var g = Graphics.FromImage(bmp)) using (
                    var bytes = new MemoryStream())
                {
                    g.ScaleTransform(size / 128f, size / 128f);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Box(g, "#172F32", 2, 2, 124, 124, 54);
                    Box(g, "#5E9F90", 22, 27, 84, 81, 26);
                    Box(g, "#B1EFD9", 22, 21, 84, 73, 26);
                    using (var p = new Pen(ColorTranslator.FromHtml("#172F32"), 10))
                    {
                        g.DrawLine(p, 48, 36, 48, 79);
                        g.DrawLine(p, 49, 62, 78, 34);
                        g.DrawLine(p, 59, 52, 78, 78);
                    }
                    Box(g, "#FF7148", 86, 82, 25, 25, 16);
                    bmp.Save(bytes, System.Drawing.Imaging.ImageFormat.Png);
                    writer.Write((byte)size);
                    writer.Write((byte)size);
                    writer.Write((short)0);
                    writer.Write((short)1);
                    writer.Write((short)32);
                    writer.Write((int)bytes.Length);
                    writer.Write(offset);
                    long dir = fs.Position;
                    fs.Position = offset;
                    writer.Write(bytes.ToArray());
                    offset = (int)fs.Position;
                    fs.Position = dir;
                }
            }
        }
    }
}
