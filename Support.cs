// أدوات مساعدة: الاختصار العام، البحث عن النوافذ، الإعدادات، التشغيل مع ويندوز، الأيقونة، دوال ويندوز

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Laqta
{
    // ===================== الاختصار العام =====================
    static class Hotkey
    {
        public const int MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

        public static int ModsFrom(Keys modifiers)
        {
            int m = 0;
            if ((modifiers & Keys.Control) != 0) m |= MOD_CONTROL;
            if ((modifiers & Keys.Shift) != 0) m |= MOD_SHIFT;
            if ((modifiers & Keys.Alt) != 0) m |= MOD_ALT;
            return m;
        }

        public static string ToText(int mods, int key)
        {
            var parts = new List<string>();
            if ((mods & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((mods & MOD_SHIFT) != 0) parts.Add("Shift");
            if ((mods & MOD_ALT) != 0) parts.Add("Alt");
            if ((mods & MOD_WIN) != 0) parts.Add("Win");
            if (key != 0)
            {
                Keys k = (Keys)key;
                string name;
                if (k >= Keys.D0 && k <= Keys.D9) name = ((int)(k - Keys.D0)).ToString();
                else if (k == Keys.PrintScreen) name = "PrintScreen";
                else if (k == Keys.Oemtilde) name = "`";
                else name = k.ToString();
                parts.Add(name);
            }
            return string.Join(" + ", parts.ToArray());
        }
    }

    class HotkeyWindow : NativeWindow
    {
        const int WM_HOTKEY = 0x0312;
        public const int Shot = 0x4C51, Text = 0x4C52;   // زر التصوير، وزر نسخ النص
        public static readonly int ShowMessage = Native.RegisterWindowMessage("Laqta_ShowMainWindow");
        readonly HashSet<int> registered = new HashSet<int>();
        public event Action<int> Pressed;
        public event EventHandler ShowRequested;

        public HotkeyWindow() { CreateHandle(new CreateParams()); }

        public bool IsRegistered(int id) { return registered.Contains(id); }

        public bool Register(int id, int mods, int key)
        {
            Unregister(id);
            if (key == 0) return false;
            if (Native.RegisterHotKey(Handle, id, (uint)(mods | Hotkey.MOD_NOREPEAT), (uint)key))
            {
                registered.Add(id);
                return true;
            }
            return false;
        }

        public void Unregister(int id)
        {
            if (registered.Remove(id)) Native.UnregisterHotKey(Handle, id);
        }

        public void UnregisterAll() { Unregister(Shot); Unregister(Text); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if ((id == Shot || id == Text) && Pressed != null) Pressed(id);
                return;
            }
            if (m.Msg == ShowMessage && ShowMessage != 0)
            {
                if (ShowRequested != null) ShowRequested(this, EventArgs.Empty);
                return;
            }
            base.WndProc(ref m);
        }
    }

    // ===================== البحث عن النوافذ الظاهرة =====================
    static class WindowFinder
    {
        public static List<Rectangle> GetWindows(Rectangle vs)
        {
            var list = new List<Rectangle>();
            var sb = new StringBuilder(256);
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;

                int cloaked;
                if (Native.DwmGetWindowAttribute(h, 14 /*DWMWA_CLOAKED*/, out cloaked, 4) == 0 && cloaked != 0)
                    return true;

                int ex = Native.GetWindowLong(h, -20 /*GWL_EXSTYLE*/);
                if ((ex & 0x20 /*WS_EX_TRANSPARENT*/) != 0) return true;

                sb.Length = 0;
                Native.GetClassName(h, sb, sb.Capacity);
                string cls = sb.ToString();
                if (cls == "Progman" || cls == "WorkerW") return true;
                bool taskbar = cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd";
                if ((ex & 0x80 /*WS_EX_TOOLWINDOW*/) != 0 && Native.GetWindowTextLength(h) == 0 && !taskbar)
                    return true;

                Native.RECT r;
                if (Native.DwmGetWindowAttribute(h, 9 /*DWMWA_EXTENDED_FRAME_BOUNDS*/, out r,
                        Marshal.SizeOf(typeof(Native.RECT))) != 0)
                    Native.GetWindowRect(h, out r);

                Rectangle rc = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                rc.Intersect(vs);
                if (rc.Width < 5 || rc.Height < 5) return true;
                rc.Offset(-vs.X, -vs.Y);
                list.Add(rc);
                return true;
            }, IntPtr.Zero);
            return list;
        }
    }

    // ===================== الإعدادات =====================
    class Settings
    {
        public int Mods = 0;
        public int Key = (int)Keys.PrintScreen;
        public int TextMods = Hotkey.MOD_CONTROL | Hotkey.MOD_SHIFT;   // زر نسخ النص
        public int TextKey = (int)Keys.T;
        public string Folder = DefaultFolder;
        public string Format = "png";
        public bool SaveToFile = true;
        public bool CopyToClipboard = true;
        public bool ShowNotification = true;
        public bool PlaySound = false;
        public bool Initialized;
        public bool TrayTipShown;

        public static readonly string DefaultFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Laqta");
        static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Laqta");
        static readonly string FilePath = Path.Combine(Dir, "settings.ini");

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string k = line.Substring(0, i).Trim().TrimStart('﻿'), v = line.Substring(i + 1).Trim();
                    int n;
                    bool b = v == "1";
                    switch (k)
                    {
                        case "HotkeyMods": if (int.TryParse(v, out n)) s.Mods = n; break;
                        case "HotkeyKey": if (int.TryParse(v, out n)) s.Key = n; break;
                        case "TextHotkeyMods": if (int.TryParse(v, out n)) s.TextMods = n; break;
                        case "TextHotkeyKey": if (int.TryParse(v, out n)) s.TextKey = n; break;
                        case "Folder": if (v.Length > 0) s.Folder = v; break;
                        case "Format": s.Format = v == "jpg" ? "jpg" : "png"; break;
                        case "SaveToFile": s.SaveToFile = b; break;
                        case "CopyToClipboard": s.CopyToClipboard = b; break;
                        case "ShowNotification": s.ShowNotification = b; break;
                        case "PlaySound": s.PlaySound = b; break;
                        case "Initialized": s.Initialized = b; break;
                        case "TrayTipShown": s.TrayTipShown = b; break;
                    }
                }
                if (!s.SaveToFile && !s.CopyToClipboard) s.SaveToFile = true;
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(FilePath, new[]
                {
                    "HotkeyMods=" + Mods,
                    "HotkeyKey=" + Key,
                    "TextHotkeyMods=" + TextMods,
                    "TextHotkeyKey=" + TextKey,
                    "Folder=" + Folder,
                    "Format=" + Format,
                    "SaveToFile=" + B(SaveToFile),
                    "CopyToClipboard=" + B(CopyToClipboard),
                    "ShowNotification=" + B(ShowNotification),
                    "PlaySound=" + B(PlaySound),
                    "Initialized=" + B(Initialized),
                    "TrayTipShown=" + B(TrayTipShown)
                }, new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Write("settings save error: " + ex.Message); }
        }

        static string B(bool v) { return v ? "1" : "0"; }
    }

    // ===================== سجل النصوص المنسوخة =====================
    class TextLog
    {
        public class Entry { public DateTime Time; public string Text; }
        const int Max = 200;
        public readonly List<Entry> Items = new List<Entry>();   // الأحدث أولاً
        static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Laqta", "texts.txt");

        public static TextLog Load()
        {
            var log = new TextLog();
            try
            {
                if (!File.Exists(FilePath)) return log;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('\t');
                    long ticks;
                    if (i <= 0 || !long.TryParse(line.Substring(0, i), out ticks)) continue;
                    try
                    {
                        var e = new Entry();
                        e.Time = new DateTime(ticks);
                        e.Text = Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(i + 1)));
                        log.Items.Add(e);
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Log.Write("texts load error: " + ex.Message); }
            return log;
        }

        public void Add(string text)
        {
            // لو نفس النص موجود نرفعه فوق بدل ما يتكرر
            Items.RemoveAll(e => e.Text == text);
            Items.Insert(0, new Entry { Time = DateTime.Now, Text = text });
            if (Items.Count > Max) Items.RemoveRange(Max, Items.Count - Max);
            Save();
        }

        public void Remove(Entry e) { Items.Remove(e); Save(); }
        public void Clear() { Items.Clear(); Save(); }

        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var lines = new List<string>();
                foreach (Entry e in Items)
                    lines.Add(e.Time.Ticks + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(e.Text)));
                File.WriteAllLines(FilePath, lines.ToArray(), new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Write("texts save error: " + ex.Message); }
        }
    }

    static class AutoStart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "Laqta";

        public static bool IsEnabled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(Name) != null;
        }

        public static void Set(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(Name, "\"" + Application.ExecutablePath + "\" --tray");
                else k.DeleteValue(Name, false);
            }
        }
    }

    static class Log
    {
        public static void Write(string msg)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Laqta");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "log.txt"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }
    }

    // ===================== الأيقونة =====================
    static class AppIcon
    {
        public static Icon Create()
        {
            using (var bmp = Draw(32)) return Icon.FromHandle(bmp.GetHicon());
        }

        public static Bitmap Draw(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                Theme.DrawLogo(g, new RectangleF(size * 0.03f, size * 0.03f, size * 0.94f, size * 0.94f));
            }
            return bmp;
        }
    }

    // ===================== دوال ويندوز =====================
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("user32.dll")]
        public static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out RECT value, int size);
        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out int value, int size);
        // ---------- نافذة شفافة (للمعاينة) ----------
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);

        public static void ShowLayered(IntPtr hwnd, Bitmap bmp, Point pos, byte alpha)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old = SelectObject(memDc, hBmp);
            try
            {
                var size = new SIZE { W = bmp.Width, H = bmp.Height };
                var src = new POINT();
                var dst = new POINT { X = pos.X, Y = pos.Y };
                var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
                UpdateLayeredWindow(hwnd, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2 /*ULW_ALPHA*/);
            }
            finally
            {
                SelectObject(memDc, old);
                DeleteObject(hBmp);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT pt, int flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hmon, int type, out int dpiX, out int dpiY);

        public static int DpiForScreen(Screen screen)
        {
            try
            {
                var pt = new POINT { X = screen.Bounds.X + screen.Bounds.Width / 2, Y = screen.Bounds.Y + screen.Bounds.Height / 2 };
                IntPtr mon = MonitorFromPoint(pt, 2 /*NEAREST*/);
                int x, y;
                if (GetDpiForMonitor(mon, 0, out x, out y) == 0 && x > 0) return x;
            }
            catch { }
            return 96;
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hWnd, int attr, ref int value, int size);
        [DllImport("user32.dll")]
        public static extern int GetDpiForWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();
    }
}
