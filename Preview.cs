// معاينة صغيرة تطلع تحت يمين الشاشة بعد التصوير (تقريباً ثانية ونص) عشان تشوف وش صوّرت

using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Laqta
{
    class PreviewPopup : Form
    {
        const int FadeIn = 180, FadeOut = 320;   // بالملي ثانية
        const float CardW = 300, Pad = 14, Shadow = 18;

        static PreviewPopup current;

        readonly Bitmap frame;          // الرسمة كاملة بشفافية حقيقية
        readonly string filePath;
        readonly Timer timer = new Timer();
        readonly Point basePos;
        readonly int Hold = 1500;
        DateTime start;
        bool hovering;
        double pausedAt = -1;

        public static void ShowFor(Bitmap shot, string title, string path)
        {
            if (current != null && !current.IsDisposed) current.Close();
            current = new PreviewPopup(shot, title, path, null, null);
            current.Show();
        }

        /// بعد نسخ النص: نعرض بداية النص اللي انتسخ، أو رسالة الخطأ لو text فاضي
        public static void ShowText(string text, string error)
        {
            if (current != null && !current.IsDisposed) current.Close();
            current = new PreviewPopup(null, null, null, text, error);
            current.Show();
        }

        PreviewPopup(Bitmap shot, string title, string path, string text, string error)
        {
            filePath = path;
            if (shot == null) Hold = text != null ? 2600 : 2200;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Cursor = path != null ? Cursors.Hand : Cursors.Default;

            // نطلعها على الشاشة اللي فيها الماوس، بنفس تكبير تلك الشاشة
            Screen screen = Screen.FromPoint(Cursor.Position);
            float scale = Native.DpiForScreen(screen) / 96f;

            frame = shot != null ? Render(shot, title, scale) : RenderText(text, error, scale);
            Rectangle wa = screen.WorkingArea;
            int margin = (int)(12 * scale);
            basePos = new Point(wa.Right - frame.Width - margin + (int)(Shadow * scale),
                                wa.Bottom - frame.Height - margin + (int)(Shadow * scale));
            Bounds = new Rectangle(basePos, frame.Size);

            timer.Interval = 15;
            timer.Tick += delegate { Step(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000 /*LAYERED*/ | 0x00000080 /*TOOLWINDOW*/ |
                              0x08000000 /*NOACTIVATE*/ | 0x00000008 /*TOPMOST*/;
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            start = DateTime.Now;
            Apply(0, 1f);
            timer.Start();
        }

        void Step()
        {
            double t = (DateTime.Now - start).TotalMilliseconds;
            if (hovering)
            {
                // الماوس فوقها: نوقفها ظاهرة
                if (pausedAt < 0) pausedAt = Math.Max(FadeIn, Math.Min(t, FadeIn + Hold));
                Apply(255, 0f);
                return;
            }
            if (pausedAt >= 0)
            {
                start = DateTime.Now.AddMilliseconds(-pausedAt);
                pausedAt = -1;
                t = (DateTime.Now - start).TotalMilliseconds;
            }

            if (t < FadeIn)
            {
                double k = t / FadeIn;
                double ease = 1 - Math.Pow(1 - k, 3);
                Apply((byte)(255 * ease), (float)(1 - ease));
            }
            else if (t < FadeIn + Hold) Apply(255, 0f);
            else if (t < FadeIn + Hold + FadeOut)
            {
                double k = (t - FadeIn - Hold) / FadeOut;
                Apply((byte)(255 * (1 - k)), 0f);
            }
            else Close();
        }

        /// slide: صفر = مكانها النهائي، واحد = نازلة شوي تحت
        void Apply(int alpha, float slide)
        {
            var pos = new Point(basePos.X, basePos.Y + (int)(18 * slide * (frame.Height / 200f)));
            byte a = (byte)Math.Max(0, Math.Min(255, alpha));
            if (a == lastAlpha && pos == lastPos) return;
            lastAlpha = a; lastPos = pos;
            Native.ShowLayered(Handle, frame, pos, a);
        }

        int lastAlpha = -1;
        Point lastPos;

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovering = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovering = false; }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && filePath != null && File.Exists(filePath))
            {
                try { Process.Start(filePath); } catch { }
            }
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); frame.Dispose(); }
            base.Dispose(disposing);
        }

        // ---------------- الرسم ----------------

        static Bitmap Render(Bitmap shot, string title, float s)
        {
            float imgMaxW = CardW - Pad * 2, imgMaxH = 180, minH = 70;
            float k = Math.Min(imgMaxW / shot.Width, imgMaxH / shot.Height);
            if (k > 1f) k = 1f;                      // الصور الصغيرة تبقى بحجمها
            float iw = Math.Max(24, shot.Width * k), ih = Math.Max(24, shot.Height * k);
            float boxH = Math.Max(minH, ih);
            float cardH = Pad + boxH + 12 + 22 + Pad - 4;

            int bw = (int)Math.Ceiling((CardW + Shadow * 2) * s);
            int bh = (int)Math.Ceiling((cardH + Shadow * 2) * s);
            var bmp = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Theme.Prepare(g);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; // على خلفية شفافة
                g.ScaleTransform(s, s);

                var card = new RectangleF(Shadow, Shadow - 4, CardW, cardH);

                // ظل ناعم
                for (int i = 8; i >= 1; i--)
                {
                    var sr = RectangleF.Inflate(card, i * 1.6f, i * 1.6f);
                    sr.Offset(0, 4);
                    Theme.FillRound(g, sr, 16 + i * 1.6f, Color.FromArgb(7, 0, 0, 0));
                }

                Theme.FillRound(g, card, 16, Theme.Card);
                Theme.StrokeRound(g, RectangleF.Inflate(card, -0.5f, -0.5f), 16, Theme.Alpha(Theme.Accent, 110), 1f);

                // خانة الصورة
                var box = new RectangleF(card.X + Pad, card.Y + Pad, imgMaxW, boxH);
                Theme.FillRound(g, box, 10, Theme.Inset);
                var img = new RectangleF(box.X + (box.Width - iw) / 2f, box.Y + (box.Height - ih) / 2f, iw, ih);

                // نصغّر الصورة بالبكسل الحقيقي عشان تطلع حادة
                int pw = Math.Max(1, (int)Math.Round(iw * s)), ph = Math.Max(1, (int)Math.Round(ih * s));
                using (var small = new Bitmap(pw, ph, PixelFormat.Format32bppArgb))
                {
                    using (Graphics sg = Graphics.FromImage(small))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        sg.DrawImage(shot, 0, 0, pw, ph);
                    }
                    using (var path = Theme.Round(img, 8))
                    using (var tb = new TextureBrush(small, WrapMode.Clamp))
                    {
                        tb.TranslateTransform(img.X, img.Y);
                        tb.ScaleTransform(iw / pw, ih / ph);
                        g.FillPath(tb, path);
                    }
                }
                using (var path = Theme.Round(img, 8))
                using (var pen = new Pen(Theme.Alpha(Color.White, 25), 1f))
                    g.DrawPath(pen, path);

                // السطر السفلي: علامة صح + العنوان + المقاس
                float ty = box.Bottom + 10;
                float d = 20;
                var check = new RectangleF(card.Right - Pad - d, ty + 1, d, d);
                using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, check);
                using (var pen = new Pen(Theme.Bg, 2f))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new[]
                    {
                        new PointF(check.X + 5.5f, check.Y + 10.5f),
                        new PointF(check.X + 8.7f, check.Y + 13.5f),
                        new PointF(check.X + 14.5f, check.Y + 7f)
                    });
                }
                Theme.Draw(g, title, Theme.F(13.5f, true), Theme.Text,
                    new RectangleF(card.X + Pad, ty, CardW - Pad * 2 - d - 8, 22), StringAlignment.Near);
                Theme.Draw(g, shot.Width + " × " + shot.Height, Theme.F(12), Theme.Muted,
                    new RectangleF(card.X + Pad, ty, 120, 22), StringAlignment.Near, false, StringTrimming.None);
            }
            return bmp;
        }

        static bool MostlyArabic(string t)
        {
            int ar = 0, lat = 0;
            foreach (char c in t)
            {
                if (c >= 0x0600 && c <= 0x06FF) ar++;
                else if (char.IsLetter(c)) lat++;
            }
            return ar >= lat;
        }

        static Bitmap RenderText(string text, string error, float s)
        {
            const float W = 340;
            bool ok = text != null;
            string body = ok ? text : error;
            bool rtl = MostlyArabic(body);
            Font bodyFont = Theme.F(13);
            float bodyW = W - Pad * 2 - 20;

            // نقيس النص ونحده بخمس أسطر تقريباً
            float bodyH, lineH;
            using (var tmp = new Bitmap(1, 1))
            using (Graphics mg = Graphics.FromImage(tmp))
            using (var sf = new StringFormat(rtl ? StringFormatFlags.DirectionRightToLeft : 0))
            {
                mg.PageUnit = GraphicsUnit.Pixel;
                bodyH = mg.MeasureString(body, bodyFont, (int)bodyW, sf).Height;
                lineH = bodyFont.GetHeight(mg);
            }
            bodyH = Math.Min(Math.Max(bodyH, lineH), lineH * 5) + 2;   // خمس أسطر كحد أقصى
            float headH = 24, cardH = Pad + headH + 10 + bodyH + 20 + Pad - 2;

            int bw = (int)Math.Ceiling((W + Shadow * 2) * s);
            int bh = (int)Math.Ceiling((cardH + Shadow * 2) * s);
            var bmp = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Theme.Prepare(g);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.ScaleTransform(s, s);

                var card = new RectangleF(Shadow, Shadow - 4, W, cardH);
                for (int i = 8; i >= 1; i--)
                {
                    var sr = RectangleF.Inflate(card, i * 1.6f, i * 1.6f);
                    sr.Offset(0, 4);
                    Theme.FillRound(g, sr, 16 + i * 1.6f, Color.FromArgb(7, 0, 0, 0));
                }
                Color accent = ok ? Theme.Accent : Theme.Coral;
                Theme.FillRound(g, card, 16, Theme.Card);
                Theme.StrokeRound(g, RectangleF.Inflate(card, -0.5f, -0.5f), 16, Theme.Alpha(accent, 110), 1f);

                // العنوان مع الأيقونة على اليمين
                float d = 20, ty = card.Y + Pad;
                var icon = new RectangleF(card.Right - Pad - d, ty + 2, d, d);
                using (var b = new SolidBrush(accent)) g.FillEllipse(b, icon);
                using (var pen = new Pen(Theme.Bg, 2f))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                    if (ok)
                        g.DrawLines(pen, new[]
                        {
                            new PointF(icon.X + 5.5f, icon.Y + 10.5f),
                            new PointF(icon.X + 8.7f, icon.Y + 13.5f),
                            new PointF(icon.X + 14.5f, icon.Y + 7f)
                        });
                    else
                    {
                        g.DrawLine(pen, icon.X + 10, icon.Y + 5.5f, icon.X + 10, icon.Y + 11);
                        g.DrawLine(pen, icon.X + 10, icon.Y + 14.5f, icon.X + 10, icon.Y + 14.6f);
                    }
                }
                Theme.Draw(g, ok ? "تم نسخ النص" : "ما انتسخ شي", Theme.F(13.5f, true), Theme.Text,
                    new RectangleF(card.X + Pad, ty, W - Pad * 2 - d - 8, headH), StringAlignment.Near);
                if (ok)
                    Theme.Draw(g, text.Length + " حرف", Theme.F(12), Theme.Muted,
                        new RectangleF(card.X + Pad, ty, 120, headH), StringAlignment.Far, true, StringTrimming.None);

                // مربع النص
                var box = new RectangleF(card.X + Pad, ty + headH + 10, W - Pad * 2, bodyH + 16);
                Theme.FillRound(g, box, 10, Theme.Inset);
                var tr = RectangleF.Inflate(box, -10, -8);
                using (var sf = new StringFormat(StringFormatFlags.LineLimit | (rtl ? StringFormatFlags.DirectionRightToLeft : 0)))
                using (var b = new SolidBrush(ok ? Theme.Text : Theme.Muted))
                {
                    sf.Trimming = StringTrimming.EllipsisWord;
                    sf.Alignment = StringAlignment.Near;
                    g.DrawString(body, bodyFont, b, tr, sf);
                }
            }
            return bmp;
        }
    }
}
