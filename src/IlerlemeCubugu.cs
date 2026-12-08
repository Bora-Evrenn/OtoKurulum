using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OtoKurulum
{
    /// <summary>Koyu temaya uygun ince ilerleme çubuğu (0-100).</summary>
    public sealed class IlerlemeCubugu : Control
    {
        private int _deger;

        public IlerlemeCubugu()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Height = 8;
            BackColor = Color.Transparent;
        }

        public int Deger
        {
            get { return _deger; }
            set
            {
                int yeni = Math.Max(0, Math.Min(100, value));
                if (yeni == _deger) return;
                _deger = yeni;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle iz = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath yol = Theme.RoundedRect(iz, Height / 2))
            using (SolidBrush firca = new SolidBrush(Theme.Input))
                g.FillPath(firca, yol);

            if (_deger > 0)
            {
                int genislik = Math.Max(Height, (int)((Width - 1) * (_deger / 100.0)));
                Rectangle dolgu = new Rectangle(0, 0, genislik, Height - 1);
                using (GraphicsPath yol = Theme.RoundedRect(dolgu, Height / 2))
                using (LinearGradientBrush firca = new LinearGradientBrush(
                           new Rectangle(0, 0, Math.Max(4, genislik), Height),
                           Theme.Accent, Color.FromArgb(96, 165, 250), 0f))
                    g.FillPath(firca, yol);
            }
        }
    }
}
