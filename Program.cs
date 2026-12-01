// لقطة (Laqta) - أداة تصوير شاشة خفيفة تعمل في الخلفية
// اضغط الاختصار -> مرّر الماوس على نافذة واضغط كليك يسار لتصويرها،
// أو اسحب بالكليك اليسار لتحديد منطقة، أو Esc / كليك يمين للإلغاء.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Laqta
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool trayOnly = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
            bool updated = args.Any(a => a.Equals("--updated", StringComparison.OrdinalIgnoreCase));

            bool createdNew;
            using (var mutex = new Mutex(true, "Laqta_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew && updated)
                {
                    // بعد التحديث: ننتظر النسخة القديمة تقفل بدل ما نطلع
                    try { createdNew = mutex.WaitOne(15000); }
                    catch (AbandonedMutexException) { createdNew = true; }
                }
                if (!createdNew)
                {
                    // البرنامج شغال: نطلب من النسخة الشغالة تفتح نافذتها
                    Native.PostMessage(new IntPtr(0xFFFF), HotkeyWindow.ShowMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                // نخلي البرنامج يشوف البكسلات الحقيقية للشاشة (مهم لو التكبير 125% أو 150%)
                try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
                catch { try { Native.SetProcessDPIAware(); } catch { } }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new LaqtaApp(trayOnly, updated));
                GC.KeepAlive(mutex);
            }
        }
    }

    // ===================== التطبيق الرئيسي =====================
    class LaqtaApp : ApplicationContext
    {
        readonly NotifyIcon tray;
        readonly HotkeyWindow hotkey;
        public readonly Settings Settings;
        public readonly TextLog Texts = TextLog.Load();
        MainForm form;
        bool busy;
        string lastFile;

        readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer();
        public UpdateInfo PendingUpdate;
        public bool Updating;
        public event EventHandler UpdateStateChanged;

        public LaqtaApp(bool trayOnly, bool updated)
        {
            Settings = Settings.Load();
            Updater.CleanupOld();

            hotkey = new HotkeyWindow();
            hotkey.Pressed += delegate(int id) { StartCapture(id == HotkeyWindow.Text); };
            hotkey.ShowRequested += delegate { ShowMain(); };

            var menu = new ContextMenuStrip();
            menu.RightToLeft = RightToLeft.Yes;
            menu.Renderer = Theme.MenuRenderer();
            menu.Font = Theme.MenuFont();
            var openItem = menu.Items.Add("فتح لقطة", null, delegate { ShowMain(); });
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            menu.Items.Add("تصوير الآن", null, delegate { CaptureDelayed(); });
            menu.Items.Add("نسخ نص من الشاشة", null, delegate { CaptureDelayed(true); });
            menu.Items.Add("فتح مجلد الصور", null, delegate { OpenFolder(); });
            menu.Items.Add("التحقق من التحديثات", null, delegate { CheckForUpdates(true); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("خروج", null, delegate { ExitApp(); });

            tray = new NotifyIcon();
            tray.Icon = AppIcon.Create();
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.DoubleClick += delegate { ShowMain(); };
            tray.BalloonTipClicked += delegate
            {
                if (PendingUpdate != null && !Updating) { ShowMain(); return; }
                if (lastFile != null && File.Exists(lastFile))
                    Process.Start("explorer.exe", "/select,\"" + lastFile + "\"");
            };

            bool ok = RegisterCurrentHotkey();

            if (!Settings.Initialized)
            {
                AutoStart.Set(true);
                Settings.Initialized = true;
                Settings.Save();
            }
            else if (AutoStart.IsEnabled())
            {
                AutoStart.Set(true); // تحديث المسار لو انتقل البرنامج لمكان ثاني
            }

            // نتأكد من التحديثات بعد التشغيل بشوي، وبعدها كل 6 ساعات
            updateTimer.Interval = 15000;
            updateTimer.Tick += delegate
            {
                updateTimer.Interval = 6 * 60 * 60 * 1000;
                CheckForUpdates(false);
            };
            updateTimer.Start();

            if (updated)
                tray.ShowBalloonTip(4000, "تم التحديث", "لقطة صار على النسخة " + AppInfo.Version, ToolTipIcon.Info);

            if (!trayOnly && !updated) ShowMain();
            else if (!ok)
            {
                tray.ShowBalloonTip(6000, "الاختصار مستخدم",
                    "الاختصار " + HotkeyText + " محجوز من برنامج ثاني. غيّره من نافذة لقطة.", ToolTipIcon.Warning);
            }
            else if (!TextHotkeyActive)
            {
                tray.ShowBalloonTip(6000, "اختصار النص مستخدم",
                    "الاختصار " + TextHotkeyText + " محجوز من برنامج ثاني. غيّره من نافذة لقطة.", ToolTipIcon.Warning);
            }
        }

        // ---------- الاختصارات ----------
        public bool HotkeyActive { get { return hotkey.IsRegistered(HotkeyWindow.Shot); } }
        public string HotkeyText { get { return Hotkey.ToText(Settings.Mods, Settings.Key); } }
        public bool TextHotkeyActive { get { return hotkey.IsRegistered(HotkeyWindow.Text); } }
        public string TextHotkeyText { get { return Hotkey.ToText(Settings.TextMods, Settings.TextKey); } }

        /// يسجل الاختصارين، ويرجع هل زر التصوير اشتغل
        public bool RegisterCurrentHotkey()
        {
            bool ok = hotkey.Register(HotkeyWindow.Shot, Settings.Mods, Settings.Key);
            if (!SameKeys(Settings.TextMods, Settings.TextKey, Settings.Mods, Settings.Key))
                hotkey.Register(HotkeyWindow.Text, Settings.TextMods, Settings.TextKey);
            UpdateTrayText();
            return ok;
        }

        public void SuspendHotkey() { hotkey.UnregisterAll(); }

        static bool SameKeys(int m1, int k1, int m2, int k2) { return m1 == m2 && k1 == k2; }

        /// النتيجة: null = تم، أو رسالة الخطأ
        public string TryChangeHotkey(bool text, int mods, int key)
        {
            string wanted = Hotkey.ToText(mods, key);
            int otherMods = text ? Settings.Mods : Settings.TextMods;
            int otherKey = text ? Settings.Key : Settings.TextKey;
            if (SameKeys(mods, key, otherMods, otherKey))
            {
                RegisterCurrentHotkey();
                return "هذا الزر مستخدم " + (text ? "للتصوير" : "لنسخ النص") + "، اختر غيره";
            }

            int id = text ? HotkeyWindow.Text : HotkeyWindow.Shot;
            hotkey.UnregisterAll();
            if (hotkey.Register(id, mods, key))
            {
                if (text) { Settings.TextMods = mods; Settings.TextKey = key; }
                else { Settings.Mods = mods; Settings.Key = key; }
                Settings.Save();
                RegisterCurrentHotkey();
                return null;
            }
            RegisterCurrentHotkey();
            return text ? "هذا الزر محجوز من برنامج ثاني، جرّب غيره" : "الزر " + wanted + " محجوز من برنامج ثاني، جرّب غيره";
        }

        void UpdateTrayText()
        {
            string t = "لقطة " + AppInfo.Version + " - " + HotkeyText + " | النص: " + TextHotkeyText;
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
        }

        // ---------- النافذة ----------
        public void ShowMain()
        {
            if (busy) return;
            if (form == null || form.IsDisposed)
            {
                form = new MainForm(this);
                form.HiddenToTray += delegate
                {
                    if (!Settings.TrayTipShown)
                    {
                        Settings.TrayTipShown = true;
                        Settings.Save();
                        tray.ShowBalloonTip(4000, "لقطة لا يزال شغال",
                            "البرنامج يشتغل هنا جنب الساعة. اضغط " + HotkeyText + " للتصوير.", ToolTipIcon.Info);
                    }
                };
            }
            form.Show();
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
            form.RefreshAll();
        }

        // ---------- التصوير ----------
        public void CaptureDelayed(bool textMode = false)
        {
            // نخفي النافذة وننتظر شوي عشان ما تطلع في الصورة
            bool reshow = form != null && !form.IsDisposed && form.Visible;
            if (reshow) form.Hide();
            var timer = new System.Windows.Forms.Timer();
            timer.Interval = 300;
            timer.Tick += delegate
            {
                timer.Stop();
                timer.Dispose();
                StartCapture(textMode);
                if (reshow) ShowMain();
            };
            timer.Start();
        }

        void StartCapture(bool textMode)
        {
            if (busy) return;
            busy = true;
            Bitmap shot = null;
            try
            {
                Rectangle vs = SystemInformation.VirtualScreen;
                List<Rectangle> windows = WindowFinder.GetWindows(vs);

                shot = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(shot))
                    g.CopyFromScreen(vs.X, vs.Y, 0, 0, vs.Size, CopyPixelOperation.SourceCopy);

                using (var overlay = new CaptureOverlay(shot, vs, windows, textMode))
                {
                    overlay.ShowDialog();
                    if (overlay.Result != null)
                    {
                        if (textMode) CopyText(overlay.Result);
                        else using (Bitmap result = overlay.Result) HandleResult(result);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write("capture error: " + ex);
                tray.ShowBalloonTip(5000, "صار خطأ", ex.Message, ToolTipIcon.Error);
            }
            finally
            {
                if (shot != null) shot.Dispose();
                busy = false;
            }
            if (form != null && !form.IsDisposed && form.Visible) form.RefreshRecent();
        }

        void HandleResult(Bitmap bmp)
        {
            string savedPath = null;
            if (Settings.SaveToFile)
            {
                string folder = Settings.Folder;
                Directory.CreateDirectory(folder);
                string ext = Settings.Format == "jpg" ? ".jpg" : ".png";
                string name = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                string path = Path.Combine(folder, name + ext);
                int n = 2;
                while (File.Exists(path)) { path = Path.Combine(folder, name + "_" + n + ext); n++; }

                if (ext == ".jpg") SaveJpeg(bmp, path, 92);
                else bmp.Save(path, ImageFormat.Png);
                savedPath = path;
                lastFile = path;
            }

            bool copied = false;
            if (Settings.CopyToClipboard)
            {
                for (int i = 0; i < 5 && !copied; i++)
                {
                    try { Clipboard.SetImage(bmp); copied = true; }
                    catch (ExternalException) { Thread.Sleep(100); }
                }
            }

            if (Settings.PlaySound) SystemSounds.Asterisk.Play();

            if (Settings.ShowNotification)
            {
                string title = savedPath != null && copied ? "تم الحفظ والنسخ"
                             : savedPath != null ? "تم الحفظ"
                             : copied ? "تم النسخ للحافظة" : "تم التصوير";
                PreviewPopup.ShowFor(bmp, title, savedPath);
            }
        }

        // ---------- التحديثات ----------
        public void CheckForUpdates(bool manual)
        {
            if (Updating) return;
            Updater.CheckAsync(delegate(UpdateInfo info, Exception error)
            {
                if (error != null)
                {
                    Log.Write("update check failed: " + error.Message);
                    if (manual) tray.ShowBalloonTip(4000, "ما قدرت أتحقق", "تأكد من الإنترنت وجرّب مرة ثانية.", ToolTipIcon.Warning);
                    return;
                }
                bool isNew = info != null && (PendingUpdate == null || PendingUpdate.Version != info.Version);
                PendingUpdate = info;
                if (UpdateStateChanged != null) UpdateStateChanged(this, EventArgs.Empty);
                if (info == null)
                {
                    if (manual) tray.ShowBalloonTip(3000, "عندك آخر نسخة", "لقطة " + AppInfo.Version + " هي أحدث نسخة.", ToolTipIcon.Info);
                }
                else if (isNew || manual)
                {
                    tray.ShowBalloonTip(6000, "تحديث جديد متوفر",
                        "النسخة " + info.Version + " جاهزة. اضغط هنا وبعدها زر التحديث.", ToolTipIcon.Info);
                }
            });
        }

        public void InstallUpdate()
        {
            if (PendingUpdate == null || Updating) return;
            Updating = true;
            if (UpdateStateChanged != null) UpdateStateChanged(this, EventArgs.Empty);
            Updater.InstallAsync(PendingUpdate, delegate(string error)
            {
                if (error == null)
                {
                    try { Updater.SwapAndRestart(); ExitApp(); return; }
                    catch (Exception ex) { error = ex.Message; Log.Write("update swap error: " + ex); }
                }
                Updating = false;
                if (UpdateStateChanged != null) UpdateStateChanged(this, EventArgs.Empty);
                tray.ShowBalloonTip(6000, "ما تم التحديث",
                    error + Environment.NewLine + "تقدر تحمّله يدوي من صفحة GitHub.", ToolTipIcon.Warning);
            });
        }

        public void OpenReleasesPage()
        {
            try { Process.Start(AppInfo.ReleasesPage); } catch { }
        }

        // ---------- نسخ النص ----------
        void CopyText(Bitmap bmp)
        {
            ReadText(bmp, true, null);
        }

        /// يقرأ النص من الصورة وينسخه للحافظة ويعرض النتيجة تحت يمين الشاشة
        public void ReadText(Bitmap bmp, bool disposeBmp, Action<string> after)
        {
            OcrReader.ReadAsync(bmp, delegate(string text, Exception error)
            {
                if (error != null)
                {
                    Log.Write("ocr error: " + error);
                    PreviewPopup.ShowText(null, "ما قدرت أقرأ النص: " + error.GetBaseException().Message);
                }
                else if (string.IsNullOrWhiteSpace(text))
                {
                    PreviewPopup.ShowText(null, "ما لقيت نص في المنطقة اللي حددتها");
                }
                else
                {
                    bool copied = false;
                    for (int i = 0; i < 5 && !copied; i++)
                    {
                        try { Clipboard.SetText(text); copied = true; }
                        catch (ExternalException) { Thread.Sleep(100); }
                    }
                    if (Settings.PlaySound) SystemSounds.Asterisk.Play();
                    Texts.Add(text.Trim());
                    if (form != null && !form.IsDisposed && form.Visible) form.RefreshTexts();
                    PreviewPopup.ShowText(text, copied ? null : "قرأت النص بس ما قدرت أنسخه للحافظة");
                }
                if (after != null) after(text);
            });
            if (disposeBmp) bmp.Dispose();
        }

        static void SaveJpeg(Bitmap bmp, string path, long quality)
        {
            ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
            using (var p = new EncoderParameters(1))
            {
                p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                bmp.Save(path, codec, p);
            }
        }

        public void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                Process.Start("explorer.exe", "\"" + Settings.Folder + "\"");
            }
            catch (Exception ex) { tray.ShowBalloonTip(4000, "صار خطأ", ex.Message, ToolTipIcon.Error); }
        }

        public void ExitApp()
        {
            if (form != null && !form.IsDisposed) { form.AllowClose = true; form.Close(); }
            updateTimer.Stop();
            hotkey.UnregisterAll();
            hotkey.DestroyHandle();
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }
    }
}
