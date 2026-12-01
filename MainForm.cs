// النافذة الرئيسية لبرنامج لقطة - كل الواجهة مرسومة يدوياً بثيم داكن هادي

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Laqta
{
    class MainForm : Form
    {
        // المقاسات المنطقية للنافذة (تتكبر حسب إعداد الشاشة)
        const int W = 960, H = 816;

        readonly LaqtaApp app;
        readonly Settings settings;
        readonly List<Widget> widgets = new List<Widget>();
        readonly Timer animTimer = new Timer();
        readonly Dictionary<string, Bitmap> thumbCache = new Dictionary<string, Bitmap>();

        float scale = 1f;
        Widget hovered, pressed;

        StatusPill status;
        UpdatePill updatePill;
        HotkeyHero hero, textHero;
        PathChip pathChip;
        Segmented format;
        ToggleRow tSave, tCopy, tNotify, tSound, tAuto;
        Gallery gallery;
        TextHistory texts;
        Segmented tabs;              // اللقطات / النصوص
        LinkWidget headerLink;       // "عرض الكل" أو "مسح الكل"
        DateTime clearArmedUntil;
        CaptureButton captureBtn;

        bool recording;
        HotkeyHero recHero;          // البطاقة اللي نسجل لها الزر الحين
        string toastText;
        DateTime toastUntil;

        public bool AllowClose;
        public event EventHandler HiddenToTray;

        public MainForm(LaqtaApp app)
        {
            this.app = app;
            settings = app.Settings;

            Text = "لقطة";
            Icon = AppIcon.Create();
            RightToLeft = RightToLeft.Yes;       // عنوان النافذة من اليمين (بدون عكس الرسم)
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Theme.Bg;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            ClientSize = new Size(W, H);

            animTimer.Interval = 15;
            animTimer.Tick += delegate { AnimateStep(); };

            BuildWidgets();
        }

        // ---------------- بناء العناصر ----------------

        void BuildWidgets()
        {
            const float right = W - 24, colW = 430, leftX = 24, leftW = 470;
            float rx = right - colW;

            status = new StatusPill();
            status.Bounds = new RectangleF(leftX, 36, 300, 30);
            widgets.Add(status);

            updatePill = new UpdatePill();
            updatePill.Bounds = new RectangleF(leftX + 214, 36, 196, 30);
            updatePill.Visible = false;
            updatePill.Pressed = delegate { app.InstallUpdate(); };
            widgets.Add(updatePill);
            app.UpdateStateChanged += OnUpdateState;

            // ----- العمود الأيمن -----
            hero = new HotkeyHero();
            hero.Bounds = new RectangleF(rx, 100, colW, 164);
            hero.Pressed = delegate { ToggleRecording(hero); };
            widgets.Add(hero);

            textHero = new HotkeyHero();
            textHero.Compact = true;
            textHero.Title = "زر نسخ النص";
            textHero.Subtitle = "حدد نص على الشاشة وينسخ لك";
            textHero.Bounds = new RectangleF(rx, 280, colW, 88);
            textHero.Pressed = delegate { ToggleRecording(textHero); };
            widgets.Add(textHero);

            var folderCard = new CardWidget("مكان الحفظ");
            folderCard.Bounds = new RectangleF(rx, 384, colW, 140);
            widgets.Add(folderCard);

            pathChip = new PathChip();
            pathChip.Bounds = new RectangleF(rx + 18, 424, colW - 36, 38);
            pathChip.Pressed = ChooseFolder;
            widgets.Add(pathChip);

            var change = new PillButton("تغيير المجلد", ChooseFolder);
            change.Bounds = new RectangleF(right - 18 - 112, 476, 112, 32);
            widgets.Add(change);

            var open = new PillButton("فتح", delegate { app.OpenFolder(); });
            open.Bounds = new RectangleF(change.Bounds.X - 10 - 68, 476, 68, 32);
            widgets.Add(open);

            format = new Segmented("PNG", "JPG");
            format.Bounds = new RectangleF(rx + 18, 476, 124, 32);
            format.Changed = delegate(int i)
            {
                settings.Format = i == 1 ? "jpg" : "png";
                settings.Save();
                Toast(i == 1 ? "الصيغة: JPG (حجم أصغر)" : "الصيغة: PNG (جودة كاملة)");
            };
            widgets.Add(format);

            var optCard = new CardWidget("الخيارات");
            optCard.Bounds = new RectangleF(rx, 540, colW, 252);
            widgets.Add(optCard);

            float ry = 580;
            tSave = Row("حفظ الصورة كملف", rx, ref ry, false);
            tCopy = Row("نسخ الصورة للحافظة", rx, ref ry, true);
            tNotify = Row("معاينة الصورة بعد التصوير", rx, ref ry, true);
            tSound = Row("صوت عند التصوير", rx, ref ry, true);
            tAuto = Row("التشغيل تلقائياً مع ويندوز", rx, ref ry, true);

            tSave.Changing = delegate(bool v) { return SetSaveCopy(v, tCopy.Value); };
            tCopy.Changing = delegate(bool v) { return SetSaveCopy(tSave.Value, v); };
            tNotify.Changing = delegate(bool v) { settings.ShowNotification = v; settings.Save(); return true; };
            tSound.Changing = delegate(bool v)
            {
                settings.PlaySound = v; settings.Save();
                if (v) System.Media.SystemSounds.Asterisk.Play();
                return true;
            };
            tAuto.Changing = delegate(bool v)
            {
                try { AutoStart.Set(v); return true; }
                catch (Exception ex) { Toast("ما قدرت أغيّر الإعداد: " + ex.Message); return false; }
            };

            // ----- العمود الأيسر -----
            gallery = new Gallery();
            gallery.Bounds = new RectangleF(leftX, 100, leftW, 602);
            gallery.Open = OpenFile;
            gallery.Context = ShowShotMenu;
            gallery.Delete = DeleteShot;
            widgets.Add(gallery);

            texts = new TextHistory();
            texts.Bounds = gallery.Bounds;
            texts.Visible = false;
            texts.Copy = CopyHistoryText;
            texts.Delete = delegate(TextLog.Entry e)
            {
                app.Texts.Remove(e);
                RefreshTexts();
                Toast("انحذف النص من السجل");
            };
            widgets.Add(texts);

            // تبويبات بأعلى البطاقة: اللقطات (يمين) والنصوص
            tabs = new Segmented("النصوص", "اللقطات");
            tabs.Bounds = new RectangleF(leftX + leftW - 18 - 230, 111, 230, 32);
            tabs.SetInstant(1);
            tabs.Changed = delegate(int i) { ShowTab(i == 0); };
            widgets.Add(tabs);

            headerLink = new LinkWidget("عرض الكل", Theme.Accent, delegate { app.OpenFolder(); });
            headerLink.Align = StringAlignment.Far;
            headerLink.Bounds = new RectangleF(leftX + 18, 114, 90, 26);
            widgets.Add(headerLink);

            captureBtn = new CaptureButton();
            captureBtn.Bounds = new RectangleF(leftX, 718, leftW, 58);
            captureBtn.Pressed = delegate { app.CaptureDelayed(); };
            widgets.Add(captureBtn);

            var quit = new LinkWidget("إيقاف البرنامج نهائياً", Theme.Faint, delegate { app.ExitApp(); });
            quit.Bounds = new RectangleF(leftX + leftW / 2f - 90, 784, 180, 24);
            widgets.Add(quit);
        }

        ToggleRow Row(string title, float rx, ref float y, bool sep)
        {
            var t = new ToggleRow(title);
            t.Separator = sep;
            t.Bounds = new RectangleF(rx + 18, y, 430 - 36, 42);
            widgets.Add(t);
            y += 42;
            return t;
        }

        // ---------------- الرسم ----------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            Theme.Prepare(g);
            g.ScaleTransform(scale, scale);

            PaintBackdrop(g);
            PaintHeader(g);
            Theme.Draw(g, "الإصدار " + AppInfo.Version, Theme.F(11), Theme.Faint,
                new RectangleF(W - 24 - 200, H - 22, 200, 16), StringAlignment.Near);
            foreach (Widget w in widgets) if (w.Visible) w.Paint(g);
            PaintToast(g);
        }

        void PaintBackdrop(Graphics g)
        {
            // توهج ناعم في الخلفية يعطي عمق بدون ما يزعج العين
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(W - 520, -260, 640, 480);
                using (var b = new PathGradientBrush(path))
                {
                    b.CenterColor = Theme.Alpha(Theme.Accent, 26);
                    b.SurroundColors = new[] { Theme.Alpha(Theme.Accent, 0) };
                    g.FillPath(b, path);
                }
            }
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(-240, H - 300, 560, 460);
                using (var b = new PathGradientBrush(path))
                {
                    b.CenterColor = Theme.Alpha(Theme.Accent2, 22);
                    b.SurroundColors = new[] { Theme.Alpha(Theme.Accent2, 0) };
                    g.FillPath(b, path);
                }
            }
        }

        void PaintHeader(Graphics g)
        {
            var logo = new RectangleF(W - 24 - 48, 26, 48, 48);
            Theme.DrawLogo(g, logo);
            Theme.Draw(g, "لقطة", Theme.F(26, true), Theme.Text,
                new RectangleF(W - 400, 20, 400 - 24 - 48 - 14, 34), StringAlignment.Near);
            Theme.Draw(g, "صوّر أي جزء من شاشتك بضغطة زر", Theme.F(13), Theme.Muted,
                new RectangleF(W - 400, 54, 400 - 24 - 48 - 14, 22), StringAlignment.Near);
        }

        void PaintToast(Graphics g)
        {
            if (toastText == null) return;
            double left = (toastUntil - DateTime.Now).TotalMilliseconds;
            if (left <= 0) { toastText = null; return; }
            float a = (float)Math.Min(1.0, left / 250.0);
            Font f = Theme.F(13, true);
            float w = Theme.Measure(g, toastText, f).Width + 44;
            var r = new RectangleF((W - w) / 2f, H - 64, w, 40);
            Theme.FillRound(g, r, 20, Theme.Alpha(Theme.CardHi, (int)(245 * a)));
            Theme.StrokeRound(g, r, 20, Theme.Alpha(Theme.Accent, (int)(120 * a)), 1f);
            Theme.Draw(g, toastText, f, Theme.Alpha(Theme.Text, (int)(255 * a)), r, StringAlignment.Center);
        }

        void Toast(string text)
        {
            toastText = text;
            toastUntil = DateTime.Now.AddMilliseconds(2600);
            StartAnim();
        }

        // ---------------- الحركة ----------------

        void StartAnim() { if (!animTimer.Enabled) animTimer.Start(); Invalidate(); }

        void AnimateStep()
        {
            bool busy = false;
            foreach (Widget w in widgets) if (w.Animate()) busy = true;
            if (toastText != null) busy = true;
            Invalidate();
            if (!busy) animTimer.Stop();
        }

        // ---------------- الماوس ----------------

        PointF Logical(Point p) { return new PointF(p.X / scale, p.Y / scale); }

        Widget HitTest(PointF p)
        {
            for (int i = widgets.Count - 1; i >= 0; i--)
            {
                Widget w = widgets[i];
                if (w.Visible && w.Interactive && w.Bounds.Contains(p)) return w;
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = Logical(e.Location);
            Widget hit = HitTest(p);
            bool changed = false;
            if (hit != hovered)
            {
                if (hovered != null) { hovered.Hover = false; hovered.MouseLeave(); }
                hovered = hit;
                if (hovered != null) hovered.Hover = true;
                changed = true;
            }
            if (hovered != null && hovered.MouseMove(p)) changed = true;
            Cursor = hovered != null && hovered.WantsHand(p) ? Cursors.Hand : Cursors.Default;
            if (changed) StartAnim();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hovered != null) { hovered.Hover = false; hovered.MouseLeave(); hovered = null; StartAnim(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressed = HitTest(Logical(e.Location));
            if (pressed != null) { pressed.Down = true; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            PointF p = Logical(e.Location);
            Widget hit = HitTest(p);
            Widget was = pressed;
            if (was != null) was.Down = false;
            pressed = null;

            if (recording && hit != recHero) StopRecording();
            if (was != null && was == hit) was.Click(e.Button, p);
            StartAnim();
        }

        // ---------------- تسجيل الاختصار ----------------

        void ToggleRecording(HotkeyHero h)
        {
            if (recording && recHero == h) { StopRecording(); return; }
            if (recording) StopRecording();
            StartRecording(h);
        }

        void StartRecording(HotkeyHero h)
        {
            recording = true;
            recHero = h;
            h.Recording = true;
            hero.Error = textHero.Error = null;
            h.PartialKeys.Clear();
            app.SuspendHotkey(); // عشان الضغط هنا ما يصوّر
            UpdateHotkeyUI();
            Focus();
            StartAnim();
        }

        void StopRecording()
        {
            recording = false;
            hero.Recording = textHero.Recording = false;
            if (!app.HotkeyActive || !app.TextHotkeyActive) app.RegisterCurrentHotkey();
            UpdateHotkeyUI();
            StartAnim();
        }

        static bool IsModifier(Keys k)
        {
            return k == Keys.ShiftKey || k == Keys.ControlKey || k == Keys.Menu ||
                   k == Keys.LShiftKey || k == Keys.RShiftKey || k == Keys.LControlKey ||
                   k == Keys.RControlKey || k == Keys.LMenu || k == Keys.RMenu ||
                   k == Keys.LWin || k == Keys.RWin;
        }

        static List<string> Split(string text)
        {
            return text.Length == 0 ? new List<string>() : text.Split(new[] { " + " }, StringSplitOptions.None).ToList();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (recording)
            {
                Keys key = keyData & Keys.KeyCode;
                int mods = Hotkey.ModsFrom(keyData & Keys.Modifiers);
                if (key == Keys.Escape && mods == 0) { StopRecording(); return true; }
                if (IsModifier(key))
                {
                    recHero.PartialKeys = Split(Hotkey.ToText(mods, 0));
                    Invalidate();
                    return true;
                }
                Commit(mods, (int)key);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (!recording) return;
            // ويندوز ما يرسل KeyDown لزر PrintScreen، فنلتقطه هنا
            if (e.KeyCode == Keys.PrintScreen) { Commit(Hotkey.ModsFrom(e.Modifiers), (int)Keys.PrintScreen); return; }
            if (IsModifier(e.KeyCode))
            {
                recHero.PartialKeys = Split(Hotkey.ToText(Hotkey.ModsFrom(Control.ModifierKeys), 0));
                Invalidate();
            }
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (recording) return true;
            return base.ProcessDialogKey(keyData);
        }

        void Commit(int mods, int key)
        {
            HotkeyHero h = recHero;
            bool text = h == textHero;
            string wanted = Hotkey.ToText(mods, key);
            string error = app.TryChangeHotkey(text, mods, key);
            recording = false;
            hero.Recording = textHero.Recording = false;
            h.Error = error;
            UpdateHotkeyUI();
            if (error == null) Toast((text ? "تم! زر نسخ النص الجديد: " : "تم! زر التصوير الجديد: ") + wanted);
            StartAnim();
        }

        void UpdateHotkeyUI()
        {
            hero.Keys = Split(app.HotkeyText);
            hero.Active = app.HotkeyActive;
            textHero.Keys = Split(app.TextHotkeyText);
            textHero.Active = app.TextHotkeyActive;
            captureBtn.HotkeyText = app.HotkeyText;
            gallery.HotkeyText = app.HotkeyText;
            texts.HotkeyText = app.TextHotkeyText;
            if (recording) { status.Ok = true; status.Label = "بانتظار الزر الجديد"; }
            else if (app.HotkeyActive) { status.Ok = true; status.Label = "جاهز للتصوير"; }
            else { status.Ok = false; status.Label = "الزر غير شغّال"; }
            Invalidate();
        }

        // ---------------- الإعدادات ----------------

        public void RefreshAll()
        {
            pathChip.Path = settings.Folder;
            format.SetInstant(settings.Format == "jpg" ? 1 : 0);
            tSave.SetInstant(settings.SaveToFile);
            tCopy.SetInstant(settings.CopyToClipboard);
            tNotify.SetInstant(settings.ShowNotification);
            tSound.SetInstant(settings.PlaySound);
            bool auto = false;
            try { auto = AutoStart.IsEnabled(); } catch { }
            tAuto.SetInstant(auto);
            UpdateHotkeyUI();
            RefreshRecent();
            RefreshTexts();
            OnUpdateState(this, EventArgs.Empty);
        }

        bool SetSaveCopy(bool save, bool copy)
        {
            if (!save && !copy)
            {
                Toast("لازم تختار الحفظ أو النسخ على الأقل");
                return false;
            }
            settings.SaveToFile = save;
            settings.CopyToClipboard = copy;
            settings.Save();
            return true;
        }

        void ChooseFolder()
        {
            using (var d = new FolderBrowserDialog())
            {
                d.Description = "اختر المجلد اللي تبي تنحفظ فيه الصور";
                d.SelectedPath = settings.Folder;
                d.ShowNewFolderButton = true;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Directory.CreateDirectory(d.SelectedPath);
                    string test = Path.Combine(d.SelectedPath, ".laqta_test");
                    File.WriteAllText(test, "");
                    File.Delete(test);
                }
                catch
                {
                    Toast("ما أقدر أحفظ في هذا المجلد، اختر غيره");
                    return;
                }
                settings.Folder = d.SelectedPath;
                settings.Save();
                pathChip.Path = settings.Folder;
                RefreshRecent();
                Toast("تم تغيير مكان الحفظ");
            }
        }

        // ---------------- التحديث ----------------

        void OnUpdateState(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            updatePill.Visible = app.PendingUpdate != null;
            updatePill.NewVersion = app.PendingUpdate != null ? app.PendingUpdate.Version : null;
            updatePill.Busy = app.Updating;
            StartAnim();
        }

        // ---------------- النصوص المنسوخة ----------------

        void ShowTab(bool showTexts)
        {
            gallery.Visible = !showTexts;
            texts.Visible = showTexts;
            if (showTexts)
            {
                texts.ResetScroll();
                headerLink.Label = "مسح الكل";
                headerLink.Color = Theme.Faint;
                headerLink.Pressed = ClearTexts;
            }
            else
            {
                headerLink.Label = "عرض الكل";
                headerLink.Color = Theme.Accent;
                headerLink.Pressed = delegate { app.OpenFolder(); };
            }
            headerLink.Visible = !showTexts || app.Texts.Items.Count > 0;
            if (hovered != null) { hovered.Hover = false; hovered.MouseLeave(); hovered = null; }
            StartAnim();
        }

        public void RefreshTexts()
        {
            texts.Items = new List<TextLog.Entry>(app.Texts.Items);
            texts.HotkeyText = app.TextHotkeyText;
            int n = app.Texts.Items.Count;
            tabs.Options[0] = n > 0 ? "النصوص (" + n + ")" : "النصوص";
            if (texts.Visible) headerLink.Visible = n > 0;
            Invalidate();
        }

        void CopyHistoryText(TextLog.Entry e)
        {
            for (int i = 0; i < 5; i++)
            {
                try { Clipboard.SetText(e.Text); Toast("تم نسخ النص"); return; }
                catch (ExternalException) { System.Threading.Thread.Sleep(100); }
            }
            Toast("ما قدرت أنسخ النص، جرّب مرة ثانية");
        }

        void ClearTexts()
        {
            if (app.Texts.Items.Count == 0) return;
            if (DateTime.Now > clearArmedUntil)
            {
                clearArmedUntil = DateTime.Now.AddSeconds(3);
                Toast("اضغط \"مسح الكل\" مرة ثانية للتأكيد");
                return;
            }
            clearArmedUntil = DateTime.MinValue;
            app.Texts.Clear();
            RefreshTexts();
            Toast("انمسح سجل النصوص");
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            PointF p = Logical(e.Location);
            if (texts.Visible && texts.Bounds.Contains(p) && texts.Wheel(e.Delta))
            {
                texts.MouseMove(p);
                Invalidate();
            }
        }

        // ---------------- آخر اللقطات ----------------

        public void RefreshRecent()
        {
            var items = new List<Gallery.Shot>();
            try
            {
                var dir = new DirectoryInfo(settings.Folder);
                if (dir.Exists)
                {
                    var files = dir.GetFiles("*.png").Concat(dir.GetFiles("*.jpg"))
                        .OrderByDescending(f => f.LastWriteTime).Take(Gallery.Cols * Gallery.Rows);
                    int i = 0;
                    foreach (FileInfo f in files)
                    {
                        RectangleF cell = gallery.Cell(i++);
                        var s = new Gallery.Shot();
                        s.Path = f.FullName;
                        s.Time = f.LastWriteTime;
                        s.Thumb = GetThumb(f, new Size((int)Math.Ceiling(cell.Width * scale), (int)Math.Ceiling(cell.Height * scale)));
                        items.Add(s);
                    }
                }
            }
            catch { }
            gallery.Items = items;
            Invalidate();
        }

        Bitmap GetThumb(FileInfo f, Size size)
        {
            string key = f.FullName + "|" + f.LastWriteTimeUtc.Ticks + "|" + size.Width + "x" + size.Height;
            Bitmap cached;
            if (thumbCache.TryGetValue(key, out cached)) return cached;
            try
            {
                var bmp = new Bitmap(size.Width, size.Height);
                using (var ms = new MemoryStream(File.ReadAllBytes(f.FullName)))
                using (var img = Image.FromStream(ms))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    // "تغطية": نملأ الخانة كاملة ونقص الزايد من المنتصف (ونفضّل أعلى الصورة)
                    float sc = Math.Max((float)size.Width / img.Width, (float)size.Height / img.Height);
                    float w = img.Width * sc, h = img.Height * sc;
                    g.DrawImage(img, (size.Width - w) / 2f, Math.Min(0, (size.Height - h) / 4f), w, h);
                }
                thumbCache[key] = bmp;
                return bmp;
            }
            catch { return null; }
        }

        void OpenFile(string path)
        {
            if (!File.Exists(path)) { RefreshRecent(); return; }
            try { Process.Start(path); }
            catch (Exception ex) { Toast("ما قدرت أفتح الصورة: " + ex.Message); }
        }

        void DeleteShot(string path)
        {
            try
            {
                if (File.Exists(path))
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                Toast("انحذفت الصورة (موجودة في سلة المحذوفات لو احتجتها)");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Toast("ما قدرت أحذف الصورة: " + ex.Message); }
            RefreshRecent();
        }

        void CopyTextFromFile(string path)
        {
            try
            {
                Bitmap bmp;
                using (var ms = new MemoryStream(File.ReadAllBytes(path)))
                using (var img = Image.FromStream(ms)) bmp = new Bitmap(img);
                Toast("جاري قراءة النص...");
                app.ReadText(bmp, true, delegate(string text)
                {
                    if (IsDisposed) return;
                    if (!string.IsNullOrWhiteSpace(text)) Toast("تم نسخ النص (" + text.Length + " حرف)");
                    else toastText = null;
                    Invalidate();
                });
            }
            catch (Exception ex) { Toast("ما قدرت أفتح الصورة: " + ex.Message); }
        }

        void ShowShotMenu(string path)
        {
            var menu = new ContextMenuStrip();
            menu.Renderer = Theme.MenuRenderer();
            menu.RightToLeft = RightToLeft.Yes;
            menu.Font = Theme.MenuFont();
            menu.Items.Add("فتح", null, delegate { OpenFile(path); });
            menu.Items.Add("إظهار في المجلد", null, delegate
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
            });
            menu.Items.Add("نسخ للحافظة", null, delegate
            {
                try
                {
                    using (var ms = new MemoryStream(File.ReadAllBytes(path)))
                    using (var img = Image.FromStream(ms)) Clipboard.SetImage(img);
                    Toast("تم نسخ الصورة");
                }
                catch (Exception ex) { Toast("ما قدرت أنسخ الصورة: " + ex.Message); }
            });
            menu.Items.Add("نسخ النص اللي في الصورة", null, delegate { CopyTextFromFile(path); });
            menu.Items.Add(new ToolStripSeparator());
            var del = menu.Items.Add("حذف", null, delegate { DeleteShot(path); });
            del.ForeColor = Theme.Coral;
            menu.Closed += delegate { BeginInvoke(new Action(menu.Dispose)); };
            menu.Show(Cursor.Position);
        }

        // ---------------- النافذة و DPI ----------------

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int dpi = Native.GetDpiForWindow(Handle);
                if (dpi > 0) scale = dpi / 96f;
            }
            catch { }
            ClientSize = new Size((int)Math.Round(W * scale), (int)Math.Round(H * scale));

            // شريط عنوان داكن بنفس لون الخلفية (ويندوز 11)
            SetDwm(20, 1);                                   // الوضع الداكن
            SetDwm(35, ColorRef(Theme.Bg));                 // لون شريط العنوان
            SetDwm(36, ColorRef(Theme.Text));               // لون نص العنوان
            SetDwm(34, ColorRef(Theme.Border));             // لون الإطار
            SetDwm(33, 2);                                   // زوايا دائرية
        }

        void SetDwm(int attr, int value)
        {
            try { Native.DwmSetWindowAttribute(Handle, attr, ref value, 4); } catch { }
        }

        static int ColorRef(Color c) { return c.R | (c.G << 8) | (c.B << 16); }

        protected override void WndProc(ref Message m)
        {
            const int WM_DPICHANGED = 0x02E0;
            if (m.Msg == WM_DPICHANGED)
            {
                scale = (m.WParam.ToInt32() & 0xFFFF) / 96f;
                var r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT));
                Location = new Point(r.Left, r.Top);
                ClientSize = new Size((int)Math.Round(W * scale), (int)Math.Round(H * scale));
                RefreshRecent();
                Invalidate();
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa.X + Math.Max(0, (wa.Width - Width) / 2), wa.Y + Math.Max(0, (wa.Height - Height) / 2));
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (recording) StopRecording();
            if (hovered != null) { hovered.Hover = false; hovered.MouseLeave(); hovered = null; StartAnim(); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (recording) StopRecording();
                Hide();
                if (HiddenToTray != null) HiddenToTray(this, EventArgs.Empty);
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                app.UpdateStateChanged -= OnUpdateState;
                animTimer.Dispose();
                foreach (Bitmap b in thumbCache.Values) b.Dispose();
                thumbCache.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
