using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace OtoKurulum
{
    /// <summary>
    /// Uygulama logosu: aşağı ok (indirme) + tepsi. Hem pencere ikonu hem arayüz
    /// logosu buradan üretilir (harici görsel dosyası gerekmez).
    /// </summary>
    public static class Logo
    {
        public static Bitmap Render(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);

            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.Transparent);

                Rectangle rect = new Rectangle(0, 0, size, size);
                int radius = Math.Max(2, (int)(size * 0.22f));

                using (GraphicsPath bg = RoundedRect(rect, radius))
                using (LinearGradientBrush brush = new LinearGradientBrush(
                           new Rectangle(0, 0, size, size + 1),
                           Color.FromArgb(96, 165, 250),
                           Color.FromArgb(37, 99, 235),
                           55f))
                {
                    g.FillPath(brush, bg);
                }

                float w = size;

                // Ok gövdesi
                using (SolidBrush white = new SolidBrush(Color.White))
                {
                    RectangleF govde = new RectangleF(w * 0.435f, w * 0.175f, w * 0.13f, w * 0.32f);
                    g.FillRectangle(white, govde);

                    PointF[] uc = new PointF[]
                    {
                        new PointF(w * 0.30f, w * 0.475f),
                        new PointF(w * 0.70f, w * 0.475f),
                        new PointF(w * 0.50f, w * 0.735f)
                    };
                    g.FillPolygon(white, uc);
                }

                // Tepsi (indirme hedefi)
                float kalinlik = Math.Max(1.6f, w * 0.085f);
                using (Pen pen = new Pen(Color.FromArgb(219, 234, 254), kalinlik))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, w * 0.265f, w * 0.845f, w * 0.735f, w * 0.845f);
                }
            }

            return bmp;
        }

        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;

            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
            path.CloseFigure();

            return path;
        }
    }
}
