// قائمة النصوص المنسوخة في الواجهة (جنب معرض اللقطات)

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Laqta
{
    class TextHistory : Widget
    {
        public List<TextLog.Entry> Items = new List<TextLog.Entry>();
        public string HotkeyText = "";
        public Action<TextLog.Entry> Copy;
        public Action<TextLog.Entry> Delete;
        const float RowH = 86, Gap = 10;
        int first;              // أول عنصر ظاهر (للتمرير)
        int hoverIdx = -1;
        bool trashHover;

        public override bool Interactive { get { return true; } }
        public override bool WantsHand(PointF p) { return HitIndex(p) >= 0; }

        RectangleF ListArea
        {
            get { return new RectangleF(Bounds.X + 16, Bounds.Y + 54, Bounds.Width - 32, Bounds.Height - 70); }
        }

        int VisibleCount { get { return Math.Max(1, (int)((ListArea.Height + Gap) / (RowH + Gap))); } }

        RectangleF Row(int slot)
        {
            RectangleF l = ListArea;
            return new RectangleF(l.X + 10, l.Y + slot * (RowH + Gap), l.Width - 10, RowH);
        }

        RectangleF TrashRect(int slot)
        {
            RectangleF r = Row(slot);
            return new RectangleF(r.X + 10, r.Y + 10, 30, 30);
        }

        int HitIndex(PointF p)
        {
            for (int slot = 0; slot < VisibleCount && first + slot < Items.Count; slot++)
                if (Row(slot).Contains(p)) return first + slot;
            return -1;
        }

        public void ResetScroll() { first = 0; }

        void ClampScroll() { first = Math.Max(0, Math.Min(first, Items.Count - VisibleCount)); }

        /// يرجع true لو تغيّر شي
        public bool Wheel(int delta)
        {
            int old = first;
            first -= Math.Sign(delta);
            ClampScroll();
            hoverIdx = -1;
            return old != first;
        }

        public override bool MouseMove(PointF p)
        {
            int i = Hover ? HitIndex(p) : -1;
            bool th = i >= 0 && TrashRect(i - first).Contains(p);
            bool ch = i != hoverIdx || th != trashHover;
            hoverIdx = i; trashHover = th;
            return ch;
        }

        public override void MouseLeave() { hoverIdx = -1; trashHover = false; }

        public override void Click(MouseButtons button, PointF p)
        {
            int i = HitIndex(p);
            if (i < 0 || button != MouseButtons.Left) return;
            TextLog.Entry e = Items[i];
            if (TrashRect(i - first).Contains(p)) { if (Delete != null) Delete(e); }
            else if (Copy != null) Copy(e);
        }

        public static bool MostlyArabic(string t)
        {
            int ar = 0, lat = 0;
            foreach (char c in t)
            {
                if (c >= 0x0600 && c <= 0x06FF) ar++;
                else if (char.IsLetter(c)) lat++;
            }
            return ar >= lat;
        }

        public override void Paint(Graphics g)
        {
            CardWidget.PaintCard(g, Bounds, false, 0);
            ClampScroll();
            if (Items.Count == 0) { PaintEmpty(g); return; }

            for (int slot = 0; slot < VisibleCount && first + slot < Items.Count; slot++)
            {
                int i = first + slot;
                TextLog.Entry e = Items[i];
                RectangleF r = Row(slot);
                bool hot = i == hoverIdx;
                Theme.FillRound(g, r, 10, hot ? Theme.CardHi : Theme.Inset);
                Theme.StrokeRound(g, RectangleF.Inflate(r, -0.5f, -0.5f), 10,
                    hot ? Theme.Alpha(Theme.Accent, 170) : Theme.Alpha(Color.White, 10), hot ? 1.5f : 1f);

                // شريط ملون صغير على اليمين
                Theme.FillRound(g, new RectangleF(r.Right - 5, r.Y + 16, 3, r.Height - 32), 1.5f, Theme.Alpha(Theme.Accent2, 150));

                // النص (سطرين بالكثير)، والأسطر الجديدة تصير فواصل
                string text = e.Text.Replace("\r\n", "  /  ").Replace("\n", "  /  ");
                bool rtl = MostlyArabic(text);
                var tr = new RectangleF(r.X + 14, r.Y + 10, r.Width - 30, 42);
                if (hot) { tr.X += 36; tr.Width -= 36; }
                using (var sf = new StringFormat(StringFormatFlags.LineLimit | (rtl ? StringFormatFlags.DirectionRightToLeft : 0)))
                using (var b = new SolidBrush(Theme.Text))
                {
                    sf.Trimming = StringTrimming.EllipsisWord;
                    g.DrawString(text, Theme.F(13), b, tr, sf);
                }

                // السطر السفلي: الوقت + عدد الحروف، وتلميح وقت التمرير
                string meta = Ago(e.Time) + "   •   " + e.Text.Length + " حرف";
                Theme.Draw(g, meta, Theme.F(11.5f), Theme.Faint,
                    new RectangleF(r.X + 14, r.Bottom - 28, r.Width - 30, 20), StringAlignment.Near);
                if (hot)
                {
                    Theme.Draw(g, trashHover ? "حذف" : "اضغط للنسخ", Theme.F(11.5f, true),
                        trashHover ? Theme.Coral : Theme.Accent,
                        new RectangleF(r.X + 14, r.Bottom - 28, 120, 20), StringAlignment.Far);
                    Gallery.DrawTrash(g, TrashRect(slot), trashHover);
                }
            }

            // مؤشر التمرير على اليسار
            if (Items.Count > VisibleCount)
            {
                RectangleF l = ListArea;
                var track = new RectangleF(l.X, l.Y, 3, l.Height - Gap);
                Theme.FillRound(g, track, 1.5f, Theme.Alpha(Color.White, 12));
                float h = Math.Max(30, track.Height * VisibleCount / Items.Count);
                float y = track.Y + (track.Height - h) * first / Math.Max(1, Items.Count - VisibleCount);
                Theme.FillRound(g, new RectangleF(track.X, y, 3, h), 1.5f, Theme.Alpha(Theme.Accent, 160));
            }
        }

        static string Ago(DateTime t)
        {
            TimeSpan d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "الحين";
            if (d.TotalHours < 1) return "قبل " + (int)d.TotalMinutes + " دقيقة";
            if (t.Date == DateTime.Today) return "اليوم " + t.ToString("HH:mm");
            if (t.Date == DateTime.Today.AddDays(-1)) return "أمس " + t.ToString("HH:mm");
            return t.ToString("yyyy/MM/dd  HH:mm");
        }

        void PaintEmpty(Graphics g)
        {
            RectangleF l = ListArea;
            float cx = l.X + l.Width / 2f, cy = l.Y + l.Height / 2f - 30;
            var frame = new RectangleF(cx - 60, cy - 42, 120, 84);
            Theme.Viewfinder(g, frame, 20, Theme.Alpha(Theme.Accent2, 150), 2.5f);
            using (var pen = new Pen(Theme.Alpha(Theme.Accent, 170), 2.5f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - 30, cy - 14, cx + 30, cy - 14);
                g.DrawLine(pen, cx - 30, cy, cx + 30, cy);
                g.DrawLine(pen, cx - 6, cy + 14, cx + 30, cy + 14);
            }
            Theme.Draw(g, "ما فيه نصوص منسوخة للحين", Theme.F(15, true), Theme.Text,
                new RectangleF(l.X, cy + 60, l.Width, 24), StringAlignment.Center);
            Theme.Draw(g, "اضغط " + HotkeyText + " وحدد أي نص على الشاشة", Theme.F(12.5f), Theme.Muted,
                new RectangleF(l.X, cy + 86, l.Width, 22), StringAlignment.Center);
        }
    }
}
