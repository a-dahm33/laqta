// عناصر واجهة مرسومة يدوياً: بطاقات، أزرار، مفاتيح تبديل، مفاتيح كيبورد، معرض صور

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Laqta
{
    abstract class Widget
    {
        public RectangleF Bounds;
        public bool Hover, Down, Visible = true;
        public virtual bool Interactive { get { return false; } }
        public virtual bool WantsHand(PointF p) { return Interactive; }
        public abstract void Paint(Graphics g);
        public virtual void Click(MouseButtons button, PointF p) { }
        public virtual bool MouseMove(PointF p) { return false; }
        public virtual void MouseLeave() { }
        /// يرجع true لو فيه حركة لسا ما خلصت
        public virtual bool Animate() { return false; }
    }

    // ---------------- بطاقة ----------------
    class CardWidget : Widget
    {
        public string Title;
        public CardWidget(string title) { Title = title; }

        public override void Paint(Graphics g)
        {
            PaintCard(g, Bounds, false, 0);
            if (Title != null)
                Theme.Draw(g, Title, Theme.F(15, true), Theme.Text,
                    new RectangleF(Bounds.X + 18, Bounds.Y + 12, Bounds.Width - 36, 26), StringAlignment.Near);
        }

        public static void PaintCard(Graphics g, RectangleF r, bool highlight, int accentAlpha)
        {
            Theme.FillRound(g, r, 14, highlight ? Theme.Mix(Theme.Card, Theme.CardHi, 0.5f) : Theme.Card);
            Theme.StrokeRound(g, RectangleF.Inflate(r, -0.5f, -0.5f), 14,
                accentAlpha > 0 ? Theme.Alpha(Theme.Accent, accentAlpha) : Theme.Border, accentAlpha > 0 ? 1.5f : 1f);
        }
    }

    // ---------------- بطاقة الاختصار (مفاتيح الكيبورد) ----------------
    class HotkeyHero : Widget
    {
        public List<string> Keys = new List<string>();
        public List<string> PartialKeys = new List<string>();
        public bool Recording, Active = true;
        public string Error;
        public Action Pressed;
        public string Title = "زر التصوير";
        public string Subtitle;      // سطر وصف صغير (للبطاقة المختصرة)
        public bool Compact;         // بطاقة صغيرة: العنوان يمين والمفاتيح يسار
        float hover;
        int tick;

        public override bool Interactive { get { return true; } }

        public override void Click(MouseButtons button, PointF p)
        {
            if (button == MouseButtons.Left && Pressed != null) Pressed();
        }

        public override bool Animate()
        {
            float target = Hover || Recording ? 1f : 0f;
            hover += (target - hover) * 0.25f;
            if (Recording) { tick++; return true; }
            return Math.Abs(target - hover) > 0.01f;
        }

        public override void Paint(Graphics g)
        {
            int ring = 0;
            if (Recording) ring = 110 + (int)(90 * Math.Sin(tick * 0.12));
            else ring = (int)(90 * hover);
            CardWidget.PaintCard(g, Bounds, hover > 0.05f, ring);
            if (Compact) { PaintCompact(g); return; }

            // زوايا العدسة داخل البطاقة
            var vf = RectangleF.Inflate(Bounds, -12, -12);
            Theme.Viewfinder(g, vf, 16, Theme.Alpha(Recording ? Theme.Accent : Theme.Faint, Recording ? 220 : 160), 2f);

            Theme.Draw(g, Title, Theme.F(15, true), Theme.Text,
                new RectangleF(Bounds.X + 30, Bounds.Y + 16, Bounds.Width - 60, 24), StringAlignment.Near);

            float cy = Bounds.Y + Bounds.Height / 2f + 2;
            if (Recording)
            {
                var keys = new List<string>(PartialKeys);
                DrawKeys(g, keys, true, Bounds.X + Bounds.Width / 2f, cy, tick);
            }
            else DrawKeys(g, Keys, false, Bounds.X + Bounds.Width / 2f, cy, 0);

            string hint; Color hc;
            if (Recording) { hint = "اضغط الزر الجديد الآن، أو Esc للإلغاء"; hc = Theme.Accent; }
            else if (Error != null) { hint = Error; hc = Theme.Coral; }
            else if (!Active) { hint = "الزر محجوز من برنامج ثاني. اضغط هنا واختر غيره"; hc = Theme.Coral; }
            else { hint = "اضغط على البطاقة لتغيير الزر"; hc = Theme.Mix(Theme.Muted, Theme.Text, hover * 0.6f); }
            Theme.Draw(g, hint, Theme.F(12.5f), hc,
                new RectangleF(Bounds.X + 30, Bounds.Bottom - 40, Bounds.Width - 60, 22), StringAlignment.Center);
        }

        void PaintCompact(Graphics g)
        {
            float half = Bounds.Width * 0.5f;
            var textR = new RectangleF(Bounds.Right - half - 2, Bounds.Y, half - 18, Bounds.Height);

            string hint; Color hc;
            if (Recording) { hint = "اضغط الزر الجديد، أو Esc للإلغاء"; hc = Theme.Accent; }
            else if (Error != null) { hint = Error; hc = Theme.Coral; }
            else if (!Active) { hint = "الزر محجوز، اضغط هنا واختر غيره"; hc = Theme.Coral; }
            else { hint = Subtitle ?? "اضغط على البطاقة لتغيير الزر"; hc = Theme.Mix(Theme.Muted, Theme.Text, hover * 0.6f); }

            Theme.Draw(g, Title, Theme.F(15, true), Theme.Text,
                new RectangleF(textR.X, Bounds.Y + 18, textR.Width, 24), StringAlignment.Near);
            Theme.Draw(g, hint, Theme.F(12.5f), hc,
                new RectangleF(textR.X, Bounds.Y + 46, textR.Width, 22), StringAlignment.Near);

            // مفاتيح أصغر شوي عشان تناسب البطاقة
            float cx = Bounds.X + 18 + (half - 18) / 2f, cy = Bounds.Y + Bounds.Height / 2f + 2;
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(0.8f, 0.8f);
            if (Recording) DrawKeys(g, new List<string>(PartialKeys), true, 0, 0, tick);
            else DrawKeys(g, Keys, false, 0, 0, 0);
            g.Restore(st);
        }

        public static void DrawKeys(Graphics g, List<string> keys, bool ghost, float cx, float cy, int tick)
        {
            Font f = Theme.F(17, true);
            const float h = 46, plus = 26, minW = 52;
            var widths = new List<float>();
            foreach (string k in keys) widths.Add(Math.Max(minW, Theme.Measure(g, k, f).Width + 30));
            if (ghost) widths.Add(minW);
            float total = 0;
            for (int i = 0; i < widths.Count; i++) total += widths[i] + (i > 0 ? plus : 0);

            float x = cx - total / 2f;
            for (int i = 0; i < widths.Count; i++)
            {
                if (i > 0)
                {
                    Theme.Draw(g, "+", Theme.F(17, true), Theme.Faint,
                        new RectangleF(x, cy - h / 2, plus, h), StringAlignment.Center, false, StringTrimming.None);
                    x += plus;
                }
                var r = new RectangleF(x, cy - h / 2 - 2, widths[i], h);
                bool isGhost = ghost && i == widths.Count - 1;
                if (isGhost)
                {
                    int a = 120 + (int)(100 * Math.Sin(tick * 0.15));
                    using (var path = Theme.Round(r, 10))
                    using (var pen = new Pen(Theme.Alpha(Theme.Accent, a), 1.6f))
                    {
                        pen.DashStyle = DashStyle.Dash;
                        g.DrawPath(pen, path);
                    }
                    Theme.Draw(g, "?", f, Theme.Alpha(Theme.Accent, a), r, StringAlignment.Center, false, StringTrimming.None);
                }
                else DrawKeycap(g, r, keys[i], f);
                x += widths[i];
            }
        }

        static void DrawKeycap(Graphics g, RectangleF r, string label, Font f)
        {
            var shadow = r; shadow.Offset(0, 5);
            Theme.FillRound(g, shadow, 10, Theme.KeyShadow);
            using (var path = Theme.Round(r, 10))
            using (var b = new LinearGradientBrush(r, Theme.KeyTop, Theme.KeyBottom, 90f))
                g.FillPath(b, path);
            Theme.StrokeRound(g, RectangleF.Inflate(r, -0.5f, -0.5f), 10, Theme.Alpha(Color.White, 22), 1f);
            var tr = r; tr.Offset(0, -1);
            Theme.Draw(g, label, f, Theme.Text, tr, StringAlignment.Center, false, StringTrimming.None);
        }
    }

    // ---------------- زر ----------------
    class PillButton : Widget
    {
        public string Label;
        public Action Pressed;
        float hover;
        public PillButton(string label, Action pressed) { Label = label; Pressed = pressed; }
        public override bool Interactive { get { return true; } }

        public override void Click(MouseButtons button, PointF p)
        {
            if (button == MouseButtons.Left && Pressed != null) Pressed();
        }

        public override bool Animate()
        {
            float t = Hover ? 1f : 0f;
            hover += (t - hover) * 0.3f;
            return Math.Abs(t - hover) > 0.01f;
        }

        public override void Paint(Graphics g)
        {
            Color bg = Theme.Mix(Theme.CardHi, Theme.Mix(Theme.CardHi, Theme.Accent, 0.18f), hover);
            if (Down) bg = Theme.Mix(bg, Theme.Inset, 0.4f);
            Theme.FillRound(g, Bounds, Bounds.Height / 2f, bg);
            Theme.Draw(g, Label, Theme.F(13, true), Theme.Mix(Theme.Text, Theme.Accent, hover),
                Bounds, StringAlignment.Center);
        }
    }

    // ---------------- رابط نصي ----------------
    class LinkWidget : Widget
    {
        public string Label;
        public Color Color;
        public Action Pressed;
        public StringAlignment Align = StringAlignment.Center;
        public LinkWidget(string label, Color color, Action pressed) { Label = label; Color = color; Pressed = pressed; }
        public override bool Interactive { get { return true; } }

        public override void Click(MouseButtons button, PointF p)
        {
            if (button == MouseButtons.Left && Pressed != null) Pressed();
        }

        public override void Paint(Graphics g)
        {
            Theme.Draw(g, Label, Theme.F(12.5f, Hover), Hover ? Theme.Mix(Color, Color.White, 0.35f) : Color,
                Bounds, Align);
        }
    }

    // ---------------- مسار المجلد ----------------
    class PathChip : Widget
    {
        public string Path = "";
        public Action Pressed;
        public override bool Interactive { get { return true; } }

        public override void Click(MouseButtons button, PointF p)
        {
            if (button == MouseButtons.Left && Pressed != null) Pressed();
        }

        public override void Paint(Graphics g)
        {
            Theme.FillRound(g, Bounds, 10, Theme.Inset);
            Theme.StrokeRound(g, RectangleF.Inflate(Bounds, -0.5f, -0.5f), 10,
                Hover ? Theme.Alpha(Theme.Accent, 120) : Theme.Border, 1f);

            // أيقونة مجلد بسيطة
            float ix = Bounds.X + 14, iy = Bounds.Y + Bounds.Height / 2f - 7;
            using (var b = new SolidBrush(Theme.Alpha(Theme.Accent, 210)))
            {
                g.FillPath(b, Theme.Round(new RectangleF(ix, iy, 8, 4), 1.5f));
                g.FillPath(b, Theme.Round(new RectangleF(ix, iy + 2, 18, 13), 2.5f));
            }
            Theme.Draw(g, Path, Theme.F(13), Theme.Text,
                new RectangleF(Bounds.X + 40, Bounds.Y, Bounds.Width - 52, Bounds.Height),
                StringAlignment.Near, false, StringTrimming.EllipsisPath);
        }
    }

    // ---------------- اختيار PNG / JPG ----------------
    class Segmented : Widget
    {
        public string[] Options;
        public int Selected;
        public Action<int> Changed;
        float pos;
        int hoverIdx = -1;

        public Segmented(params string[] options) { Options = options; }
        public override bool Interactive { get { return true; } }

        int IndexAt(PointF p)
        {
            float w = Bounds.Width / Options.Length;
            int i = (int)((p.X - Bounds.X) / w);
            return Math.Max(0, Math.Min(Options.Length - 1, i));
        }

        public override bool MouseMove(PointF p)
        {
            int i = Hover ? IndexAt(p) : -1;
            bool ch = i != hoverIdx; hoverIdx = i; return ch;
        }

        public override void MouseLeave() { hoverIdx = -1; }

        public override void Click(MouseButtons button, PointF p)
        {
            if (button != MouseButtons.Left) return;
            int i = IndexAt(p);
            if (i != Selected) { Selected = i; if (Changed != null) Changed(i); }
        }

        public void SetInstant(int i) { Selected = i; pos = i; }

        public override bool Animate()
        {
            pos += (Selected - pos) * 0.25f;
            return Math.Abs(Selected - pos) > 0.005f;
        }

        public override void Paint(Graphics g)
        {
            Theme.FillRound(g, Bounds, Bounds.Height / 2f, Theme.Inset);
            float w = Bounds.Width / Options.Length;
            var knob = new RectangleF(Bounds.X + pos * w + 3, Bounds.Y + 3, w - 6, Bounds.Height - 6);
            using (var path = Theme.Round(knob, knob.Height / 2f))
            using (var b = new LinearGradientBrush(knob, Theme.Accent, Theme.Mix(Theme.Accent, Theme.Accent2, 0.5f), 0f))
                g.FillPath(b, path);
            for (int i = 0; i < Options.Length; i++)
            {
                var r = new RectangleF(Bounds.X + i * w, Bounds.Y, w, Bounds.Height);
                Color c = i == Selected ? Theme.OnAccent : (i == hoverIdx ? Theme.Text : Theme.Muted);
                Theme.Draw(g, Options[i], Theme.F(12.5f, true), c, r, StringAlignment.Center, TextHistory.MostlyArabic(Options[i]), StringTrimming.None);
            }
        }
    }

    // ---------------- صف بمفتاح تشغيل/إيقاف ----------------
    class ToggleRow : Widget
    {
        public string Title;
        public bool Value;
        public bool Separator;
        /// يرجع false لو التغيير مرفوض
        public Func<bool, bool> Changing;
        float pos;

        public ToggleRow(string title) { Title = title; }
        public override bool Interactive { get { return true; } }

        public void SetInstant(bool v) { Value = v; pos = v ? 1f : 0f; }

        public override void Click(MouseButtons button, PointF p)
        {
            if (button != MouseButtons.Left) return;
            bool nv = !Value;
            if (Changing == null || Changing(nv)) Value = nv;
        }

        public override bool Animate()
        {
            float t = Value ? 1f : 0f;
            pos += (t - pos) * 0.28f;
            return Math.Abs(t - pos) > 0.005f;
        }

        public override void Paint(Graphics g)
        {
            if (Separator)
                using (var pen = new Pen(Theme.Border, 1f))
                    g.DrawLine(pen, Bounds.X, Bounds.Y, Bounds.Right, Bounds.Y);

            Theme.Draw(g, Title, Theme.F(13.5f), Hover ? Theme.Text : Theme.Mix(Theme.Text, Theme.Muted, 0.25f),
                new RectangleF(Bounds.X + 60, Bounds.Y, Bounds.Width - 60, Bounds.Height), StringAlignment.Near);

            var track = new RectangleF(Bounds.X, Bounds.Y + (Bounds.Height - 22) / 2f, 40, 22);
            Color tc = Theme.Mix(Theme.TrackOff, Theme.Accent, pos);
            if (Hover) tc = Theme.Mix(tc, Color.White, 0.08f);
            Theme.FillRound(g, track, 11, tc);
            float k = 16;
            float kx = track.Right - 3 - k - pos * (track.Width - k - 6); // عربي: التشغيل = المقبض يسار
            using (var b = new SolidBrush(Theme.Mix(Theme.Muted, Theme.Bg, pos)))
                g.FillEllipse(b, kx, track.Y + 3, k, k);
        }
    }

    // ---------------- حالة البرنامج ----------------
    class StatusPill : Widget
    {
        public string Label = "";
        public bool Ok = true;

        public override void Paint(Graphics g)
        {
            Color c = Ok ? Theme.Accent : Theme.Coral;
            Font f = Theme.F(12.5f, true);
            float w = Theme.Measure(g, Label, f).Width + 46;
            var r = new RectangleF(Bounds.X, Bounds.Y, w, Bounds.Height);
            Theme.FillRound(g, r, r.Height / 2f, Theme.Alpha(c, 28));
            Theme.StrokeRound(g, RectangleF.Inflate(r, -0.5f, -0.5f), r.Height / 2f, Theme.Alpha(c, 60), 1f);
            float d = 8;
            using (var b = new SolidBrush(c))
                g.FillEllipse(b, r.Right - 18 - d / 2, r.Y + (r.Height - d) / 2, d, d);
            Theme.Draw(g, Label, f, c, new RectangleF(r.X + 12, r.Y, r.Width - 36, r.Height), StringAlignment.Near);
        }
    }

    // ---------------- زر التقاط كبير ----------------
    class CaptureButton : Widget
    {
        public string HotkeyText = "";
        public Action Pressed;
        float hover;
        public override bool Interactive { get { return true; } }

        public override void Click(MouseButtons button, PointF p)
        {
            if (button == MouseButtons.Left && Pressed != null) Pressed();
        }

        public override bool Animate()
        {
            float t = Hover ? 1f : 0f;
            hover += (t - hover) * 0.25f;
            return Math.Abs(t - hover) > 0.01f;
        }

        public override void Paint(Graphics g)
        {
            var r = Bounds;
            // توهج خفيف تحت الزر
            if (hover > 0.02f)
            {
                var glow = RectangleF.Inflate(r, 4 * hover, 4 * hover);
                Theme.FillRound(g, glow, glow.Height / 2f, Theme.Alpha(Theme.Accent, (int)(40 * hover)));
            }
            using (var path = Theme.Round(r, r.Height / 2f))
            using (var b = new LinearGradientBrush(r, Theme.Accent, Theme.Accent2, 0f))
            {
                g.FillPath(b, path);
                if (hover > 0.01f)
                    using (var w = new SolidBrush(Theme.Alpha(Color.White, (int)(30 * hover))))
                        g.FillPath(w, path);
                if (Down)
                    using (var d = new SolidBrush(Theme.Alpha(Color.Black, 30)))
                        g.FillPath(d, path);
            }

            // أيقونة العدسة
            var icon = new RectangleF(r.Right - 52, r.Y + (r.Height - 22) / 2f, 22, 22);
            Theme.Viewfinder(g, icon, 7, Theme.OnAccent, 2.2f);
            using (var b = new SolidBrush(Theme.OnAccent))
                g.FillEllipse(b, icon.X + 8, icon.Y + 8, 6, 6);

            Theme.Draw(g, "التقاط الآن", Theme.F(17, true), Theme.OnAccent,
                new RectangleF(r.X, r.Y + 6, r.Width, 26), StringAlignment.Center);
            Theme.Draw(g, "أو اضغط  " + HotkeyText, Theme.F(12), Theme.Alpha(Theme.OnAccent, 170),
                new RectangleF(r.X, r.Y + 30, r.Width, 20), StringAlignment.Center);
        }
    }

    // ---------------- معرض آخر اللقطات ----------------
    class Gallery : Widget
    {
        public class Shot { public string Path; public DateTime Time; public Bitmap Thumb; }

        public List<Shot> Items = new List<Shot>();
        public string HotkeyText = "";
        public Action<string> Open;
        public Action<string> Context;
        public Action<string> Delete;
        public const int Cols = 2, Rows = 3;
        int hoverIdx = -1;
        bool trashHover;

        public override bool Interactive { get { return true; } }
        public override bool WantsHand(PointF p) { return HitIndex(p) >= 0; }

        public RectangleF Grid
        {
            get { return new RectangleF(Bounds.X + 16, Bounds.Y + 54, Bounds.Width - 32, Bounds.Height - 70); }
        }

        public RectangleF Cell(int i)
        {
            RectangleF grid = Grid;
            const float gap = 12;
            float w = (grid.Width - gap * (Cols - 1)) / Cols;
            float h = (grid.Height - gap * (Rows - 1)) / Rows;
            int col = i % Cols, row = i / Cols;
            float x = grid.Right - w - col * (w + gap); // من اليمين لليسار
            return new RectangleF(x, grid.Y + row * (h + gap), w, h);
        }

        /// زر الحذف يطلع بزاوية الصورة لما تمرّر الماوس عليها
        public RectangleF TrashRect(int i)
        {
            RectangleF c = Cell(i);
            return new RectangleF(c.X + 8, c.Y + 8, 30, 30);
        }

        int HitIndex(PointF p)
        {
            for (int i = 0; i < Items.Count && i < Cols * Rows; i++)
                if (Cell(i).Contains(p)) return i;
            return -1;
        }

        public override bool MouseMove(PointF p)
        {
            int i = Hover ? HitIndex(p) : -1;
            bool th = i >= 0 && TrashRect(i).Contains(p);
            bool ch = i != hoverIdx || th != trashHover;
            hoverIdx = i; trashHover = th;
            return ch;
        }

        public override void MouseLeave() { hoverIdx = -1; trashHover = false; }

        public override void Click(MouseButtons button, PointF p)
        {
            int i = HitIndex(p);
            if (i < 0) return;
            if (button == MouseButtons.Left && TrashRect(i).Contains(p))
            {
                if (Delete != null) Delete(Items[i].Path);
                return;
            }
            if (button == MouseButtons.Left && Open != null) Open(Items[i].Path);
            if (button == MouseButtons.Right && Context != null) Context(Items[i].Path);
        }

        public override void Paint(Graphics g)
        {
            CardWidget.PaintCard(g, Bounds, false, 0);

            if (Items.Count == 0) { PaintEmpty(g); return; }

            for (int i = 0; i < Items.Count && i < Cols * Rows; i++)
            {
                RectangleF c = Cell(i);
                Shot s = Items[i];
                using (var path = Theme.Round(c, 10))
                {
                    if (s.Thumb != null)
                    {
                        using (var tb = new TextureBrush(s.Thumb, WrapMode.Clamp))
                        {
                            // الصورة المصغرة مرسومة بحجم البكسل الفعلي عشان تكون حادة
                            float k = c.Width / s.Thumb.Width;
                            tb.TranslateTransform(c.X, c.Y);
                            tb.ScaleTransform(k, k);
                            g.FillPath(tb, path);
                        }
                    }
                    else using (var b = new SolidBrush(Theme.Inset)) g.FillPath(b, path);

                    if (i == hoverIdx)
                    {
                        var band = new RectangleF(c.X, c.Bottom - 34, c.Width, 34);
                        g.SetClip(path);
                        using (var b = new LinearGradientBrush(new RectangleF(band.X, band.Y - 1, band.Width, band.Height + 2),
                            Theme.Alpha(Theme.Bg, 0), Theme.Alpha(Theme.Bg, 230), 90f))
                            g.FillRectangle(b, band);
                        g.ResetClip();
                        Theme.Draw(g, s.Time.ToString("yyyy/MM/dd  HH:mm"), Theme.F(12, true), Theme.Text,
                            new RectangleF(c.X + 10, c.Bottom - 26, c.Width - 20, 20), StringAlignment.Center, false, StringTrimming.None);
                        DrawTrash(g, TrashRect(i), trashHover);
                    }
                    using (var pen = new Pen(i == hoverIdx ? Theme.Alpha(Theme.Accent, 200) : Theme.Alpha(Color.White, 14),
                        i == hoverIdx ? 2f : 1f))
                        g.DrawPath(pen, path);
                }
            }
        }

        public static void DrawTrash(Graphics g, RectangleF r, bool hot)
        {
            using (var b = new SolidBrush(hot ? Theme.Coral : Theme.Alpha(Theme.Bg, 215)))
                g.FillEllipse(b, r);
            if (!hot)
                using (var pen = new Pen(Theme.Alpha(Color.White, 30), 1f)) g.DrawEllipse(pen, r);

            Color c = hot ? Theme.Bg : Theme.Coral;
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (var pen = new Pen(c, 1.6f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - 6, cy - 4.5f, cx + 6, cy - 4.5f);        // الغطاء
                g.DrawLine(pen, cx - 2, cy - 7, cx + 2, cy - 7);              // المقبض
                using (var body = Theme.Round(new RectangleF(cx - 4.5f, cy - 2.5f, 9, 10), 2f))
                    g.DrawPath(pen, body);                                    // السلة
                g.DrawLine(pen, cx - 1.5f, cy, cx - 1.5f, cy + 4.5f);
                g.DrawLine(pen, cx + 1.5f, cy, cx + 1.5f, cy + 4.5f);
            }
        }

        void PaintEmpty(Graphics g)
        {
            RectangleF grid = Grid;
            float cx = grid.X + grid.Width / 2f, cy = grid.Y + grid.Height / 2f - 30;
            var frame = new RectangleF(cx - 60, cy - 42, 120, 84);
            Theme.Viewfinder(g, frame, 20, Theme.Alpha(Theme.Accent, 150), 2.5f);
            using (var b = new SolidBrush(Theme.Alpha(Theme.Accent2, 150)))
                g.FillEllipse(b, cx - 7, cy - 7, 14, 14);
            Theme.Draw(g, "ما فيه لقطات للحين", Theme.F(15, true), Theme.Text,
                new RectangleF(grid.X, cy + 60, grid.Width, 24), StringAlignment.Center);
            Theme.Draw(g, "اضغط " + HotkeyText + " وصوّر أول لقطة لك", Theme.F(12.5f), Theme.Muted,
                new RectangleF(grid.X, cy + 86, grid.Width, 22), StringAlignment.Center);
        }
    }
}
