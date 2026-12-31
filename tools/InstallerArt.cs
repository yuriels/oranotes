using System.Drawing;
using System.Drawing.Imaging;
using OraNotes;
class InstallerArt
{
    static void Main(string[] args)
    {
        using (Bitmap b = new Bitmap(328, 628, PixelFormat.Format24bppRgb))
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(Color.FromArgb(33,37,59));
            BrandMark.Draw(g, new RectangleF(68, 100, 192, 192), true, Color.White);
            using(Font f = new Font("Segoe UI", 34, FontStyle.Bold, GraphicsUnit.Pixel))
            using(SolidBrush w = new SolidBrush(Color.White))
                g.DrawString("OraNotes", f, w, 80, 330);
            using(Font f = new Font("Microsoft YaHei UI", 18, FontStyle.Regular, GraphicsUnit.Pixel))
            using(SolidBrush m = new SolidBrush(BrandMark.Mint))
                g.DrawString("随手留住灵感", f, m, 97, 395);
            using(Pen p = new Pen(BrandMark.Mint, 4)) g.DrawLine(p, 145, 465, 183, 465);
            b.Save(args[0], ImageFormat.Bmp);
        }
        using (Bitmap b = new Bitmap(300, 114, PixelFormat.Format24bppRgb))
        using (Graphics g = Graphics.FromImage(b))
        {
            g.Clear(Color.White);
            BrandMark.Draw(g, new RectangleF(208, 15, 84, 84), true, Color.White);
            using(Font f = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel))
            using(SolidBrush w = new SolidBrush(Color.FromArgb(33,37,59))) g.DrawString("OraNotes", f, w, 88, 42);
            b.Save(args[1], ImageFormat.Bmp);
        }
    }
}
