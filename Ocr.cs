// قراءة النص من الصور باستخدام محرك OCR الموجود أصلاً في ويندوز (بدون إنترنت وبدون مكتبات إضافية)

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WinOcr = Windows.Media.Ocr;
using WinImg = Windows.Graphics.Imaging;

namespace Laqta
{
    static class OcrReader
    {
        /// يقرأ النص من الصورة في الخلفية، وبعدين يرجع النتيجة على نفس الثريد اللي طلبها.
        /// النتيجة null لو صار خطأ، ونص فاضي لو ما فيه نص.
        public static void ReadAsync(Bitmap bmp, Action<string, Exception> done)
        {
            Bitmap copy = new Bitmap(bmp);   // نسخة خاصة عشان الأصل ممكن ينحذف
            SynchronizationContext ui = SynchronizationContext.Current;
            Task.Factory.StartNew(delegate
            {
                string text = null; Exception error = null;
                try { text = Read(copy); }
                catch (Exception ex) { error = ex; }
                finally { copy.Dispose(); }
                if (ui != null) ui.Post(delegate { done(text, error); }, null);
                else done(text, error);
            }, TaskCreationOptions.LongRunning);
        }

        public static string Read(Bitmap bmp)
        {
            WinImg.SoftwareBitmap sb = ToSoftwareBitmap(Prepare(bmp));

            // نجرب العربي والإنجليزي، وناخذ اللي فهم الصورة أكثر
            string ar = Recognize("ar", sb), en = Recognize("en", sb);
            if (ar == null && en == null)
            {
                var engine = WinOcr.OcrEngine.TryCreateFromUserProfileLanguages();
                if (engine == null) throw new InvalidOperationException("ما فيه لغة OCR مثبتة في ويندوز");
                return Lines(Wait(engine.RecognizeAsync(sb)));
            }
            if (ar == null) return en;
            if (en == null) return ar;

            int arabic = ar.Count(IsArabic);
            int latinInEn = en.Count(c => c < 128 && char.IsLetterOrDigit(c));
            // لو النص العربي فيه حروف عربية كافية نعتمده، وإلا الإنجليزي أدق للنصوص اللاتينية
            if (arabic >= 3 && arabic * 2 >= latinInEn / 2) return ar;
            return en.Trim().Length > 0 ? en : ar;
        }

        static bool IsArabic(char c) { return c >= 0x0600 && c <= 0x06FF; }

        static string Recognize(string lang, WinImg.SoftwareBitmap sb)
        {
            WinOcr.OcrEngine engine = null;
            foreach (var l in WinOcr.OcrEngine.AvailableRecognizerLanguages)
                if (l.LanguageTag.StartsWith(lang, StringComparison.OrdinalIgnoreCase))
                {
                    engine = WinOcr.OcrEngine.TryCreateFromLanguage(l);
                    break;
                }
            if (engine == null) return null;
            return Lines(Wait(engine.RecognizeAsync(sb)));
        }

        static string Lines(WinOcr.OcrResult r)
        {
            var sb = new StringBuilder();
            foreach (var line in r.Lines)
            {
                if (sb.Length > 0) sb.Append(Environment.NewLine);
                sb.Append(LogicalOrder(line.Words.Select(w => w.Text).ToList()));
            }
            return sb.ToString().Trim();
        }

        /// ويندوز يرجع الكلمات بترتيبها على الشاشة من اليسار لليمين، فالسطر العربي يطلع معكوس.
        /// نقلب ترتيب الكلمات العربية، ونخلي الكلمات الإنجليزية المتتالية (مثل Windows 11) بترتيبها.
        static string LogicalOrder(List<string> words)
        {
            int ar = 0, lat = 0;
            foreach (string w in words) foreach (char c in w)
            {
                if (IsArabic(c)) ar++;
                else if (char.IsLetter(c)) lat++;
            }
            if (ar == 0 || ar < lat) return string.Join(" ", words.ToArray());

            var runs = new List<List<string>>();
            bool lastRtl = false;
            foreach (string w in words)
            {
                bool rtl = w.Any(IsArabic);
                if (runs.Count == 0 || rtl || lastRtl) runs.Add(new List<string>());
                runs[runs.Count - 1].Add(w);
                lastRtl = rtl;
            }
            runs.Reverse();
            return string.Join(" ", runs.Select(run => string.Join(" ", run.ToArray())).ToArray());
        }

        /// الصور الصغيرة نكبرها شوي عشان القراءة تكون أدق
        static Bitmap Prepare(Bitmap src)
        {
            int max = (int)WinOcr.OcrEngine.MaxImageDimension;
            float k = 1f;
            if (src.Height < 400 && src.Width < 2500) k = 2f;
            k = Math.Min(k, Math.Min((float)max / src.Width, (float)max / src.Height));
            int w = Math.Max(1, (int)(src.Width * k)), h = Math.Max(1, (int)(src.Height * k));
            var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, 0, 0, w, h);
            }
            return b;
        }

        static WinImg.SoftwareBitmap ToSoftwareBitmap(Bitmap bmp)
        {
            using (bmp)
            {
                var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
                BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                byte[] pixels = new byte[bmp.Width * bmp.Height * 4];
                try
                {
                    for (int y = 0; y < bmp.Height; y++)
                        System.Runtime.InteropServices.Marshal.Copy(
                            new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), pixels, y * bmp.Width * 4, bmp.Width * 4);
                }
                finally { bmp.UnlockBits(data); }

                var writer = new Windows.Storage.Streams.DataWriter();
                writer.WriteBytes(pixels);
                var buffer = writer.DetachBuffer();
                return WinImg.SoftwareBitmap.CreateCopyFromBuffer(buffer, WinImg.BitmapPixelFormat.Bgra8, bmp.Width, bmp.Height);
            }
        }

        /// ننتظر عملية ويندوز تخلص (احنا أصلاً في ثريد خلفي)
        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            DateTime until = DateTime.Now.AddSeconds(20);
            while (op.Status == Windows.Foundation.AsyncStatus.Started)
            {
                if (DateTime.Now > until) { op.Cancel(); throw new TimeoutException("قراءة النص أخذت وقت طويل"); }
                Thread.Sleep(5);
            }
            if (op.Status == Windows.Foundation.AsyncStatus.Error) throw op.ErrorCode;
            if (op.Status == Windows.Foundation.AsyncStatus.Canceled) throw new OperationCanceledException();
            return op.GetResults();
        }
    }
}
