// ألوان وخطوط ورسومات مشتركة لواجهة لقطة: ثيم داكن هادي بألوان باستيل (نعناعي + لافندر)

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Laqta
{
    static class Theme
    {
        public static readonly Color Bg = C(0x1A1E26);
        public static readonly Color Card = C(0x222733);
        public static readonly Color CardHi = C(0x2B3140);
        public static readonly Color Inset = C(0x191D25);
        public static readonly Color Border = C(0x2E3443);
        public static readonly Color Text = C(0xE4E7EE);
        public static readonly Color Muted = C(0x8C94A6);
        public static readonly Color Faint = C(0x596173);
        public static readonly Color Accent = C(0x86CFB8);   // نعناعي هادي
        public static readonly Color Accent2 = C(0xB2A8E6);  // لافندر
        public static readonly Color Coral = C(0xE8A194);
        public static readonly Color OnAccent = C(0x152019);
        public static readonly Color KeyTop = C(0x394052);
        public static readonly Color KeyBottom = C(0x2C3241);
        public static readonly Color KeyShadow = C(0x10131A);
        public static readonly Color TrackOff = C(0x3A4152);

        static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        public static Color Alpha(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c); }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // ---------- الخطوط (بالبكسل المنطقي، والتكبير يصير بالـ ScaleTransform) ----------
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static Font F(float px) { return F(px, false); }

        public static Font F(float px, bool bold)
        {
            string key = px + "|" + bold;
            Font f;
            if (!fonts.TryGetValue(key, out f))
            {
                f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel);
                fonts[key] = f;
            }
            return f;
        }

        // ---------- رسم النصوص ----------
        public static void Draw(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment align)
        {
            Draw(g, s, f, c, r, align, true, StringTrimming.EllipsisCharacter);
        }

        /// align في النص العربي: Near = يمين، Far = يسار. في النص الإنجليزي: Near = يسار.
        public static void Draw(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment align,
            bool rtl, StringTrimming trim)
        {
            var flags = StringFormatFlags.NoWrap | (rtl ? StringFormatFlags.DirectionRightToLeft : (StringFormatFlags)0);
            using (var sf = new StringFormat(flags))
            using (var b = new SolidBrush(c))
            {
                sf.Alignment = align;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = trim;
                g.DrawString(s, f, b, r, sf);
            }
        }

        public static SizeF Measure(Graphics g, string s, Font f)
        {
            return g.MeasureString(s, f, PointF.Empty, StringFormat.GenericTypographic);
        }

        // ---------- أشكال ----------
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2f);
            if (rad <= 0.5f) { p.AddRectangle(r); return p; }
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Round(r, rad))
            using (var b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, RectangleF r, float rad, Color c, float width)
        {
            using (var p = Round(r, rad))
            using (var pen = new Pen(c, width))
                g.DrawPath(pen, p);
        }

        /// زوايا عدسة الكاميرا: الشكل المميز لهوية لقطة
        public static void Viewfinder(Graphics g, RectangleF r, float len, Color c, float width)
        {
            using (var pen = new Pen(c, width))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[] { new PointF(r.Left, r.Top + len), new PointF(r.Left, r.Top), new PointF(r.Left + len, r.Top) });
                g.DrawLines(pen, new[] { new PointF(r.Right - len, r.Top), new PointF(r.Right, r.Top), new PointF(r.Right, r.Top + len) });
                g.DrawLines(pen, new[] { new PointF(r.Right, r.Bottom - len), new PointF(r.Right, r.Bottom), new PointF(r.Right - len, r.Bottom) });
                g.DrawLines(pen, new[] { new PointF(r.Left + len, r.Bottom), new PointF(r.Left, r.Bottom), new PointF(r.Left, r.Bottom - len) });
            }
        }

        public static void DrawLogo(Graphics g, RectangleF r)
        {
            using (var path = Round(r, r.Width * 0.28f))
            using (var brush = new LinearGradientBrush(r, Accent, Accent2, 45f))
                g.FillPath(brush, path);
            float inset = r.Width * 0.25f;
            var inner = RectangleF.Inflate(r, -inset, -inset);
            Viewfinder(g, inner, r.Width * 0.15f, Bg, Math.Max(1.5f, r.Width * 0.085f));
            float dot = r.Width * 0.15f;
            using (var b = new SolidBrush(Bg))
                g.FillEllipse(b, r.X + (r.Width - dot) / 2, r.Y + (r.Height - dot) / 2, dot, dot);
        }

        public static void Prepare(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        }

        // ---------- القوائم (كليك يمين) بنفس الألوان ----------
        public static ToolStripRenderer MenuRenderer() { return new DarkRenderer(); }

        public static Font MenuFont() { return new Font("Segoe UI", 10f); }

        class DarkColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Card; } }
            public override Color ImageMarginGradientBegin { get { return Card; } }
            public override Color ImageMarginGradientMiddle { get { return Card; } }
            public override Color ImageMarginGradientEnd { get { return Card; } }
            public override Color MenuBorder { get { return Border; } }
            public override Color MenuItemBorder { get { return CardHi; } }
            public override Color MenuItemSelected { get { return CardHi; } }
            public override Color MenuItemSelectedGradientBegin { get { return CardHi; } }
            public override Color MenuItemSelectedGradientEnd { get { return CardHi; } }
            public override Color SeparatorDark { get { return Border; } }
            public override Color SeparatorLight { get { return Card; } }
        }

        class DarkRenderer : ToolStripProfessionalRenderer
        {
            public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Selected ? Accent : Text;
                base.OnRenderItemText(e);
            }
        }
    }
}
