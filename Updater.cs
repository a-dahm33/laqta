// التحديث التلقائي: يسأل GitHub عن آخر نسخة، ولو فيه أحدث يحمّلها ويستبدل البرنامج ويعيد تشغيله.
// ما يرسل أي معلومات عن الجهاز، بس يطلب صفحة آخر نسخة من GitHub.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Laqta
{
    static class AppInfo
    {
        public const string Version = "1.1.1";
        public const string Repo = "a-dahm33/laqta";
        public static string ReleasesPage { get { return "https://github.com/" + Repo + "/releases/latest"; } }
    }

    class UpdateInfo
    {
        public string Version;      // مثل 1.2.0
        public string DownloadUrl;
        public long Size;
        public string Sha256;       // لو GitHub أعطانا البصمة نتأكد منها
    }

    static class Updater
    {
        const string AssetName = "Laqta.exe";

        static string ExePath { get { return Application.ExecutablePath; } }
        static string OldPath { get { return Path.Combine(Path.GetDirectoryName(ExePath), "Laqta.old.exe"); } }
        static string NewPath { get { return Path.Combine(Path.GetDirectoryName(ExePath), "Laqta.new.exe"); } }

        static Updater()
        {
            // ويندوز القديم ما يفعّل TLS 1.2 تلقائياً لبرامج .NET 4، وGitHub يتطلبه
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
        }

        /// يمسح النسخة القديمة اللي تبقت بعد آخر تحديث
        public static void CleanupOld()
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    if (File.Exists(OldPath)) File.Delete(OldPath);
                    if (File.Exists(NewPath)) File.Delete(NewPath);
                    return;
                }
                catch { Thread.Sleep(300); }
            }
        }

        /// يتأكد في الخلفية، والنتيجة ترجع على ثريد الواجهة: معلومات التحديث، أو null لو ما فيه أحدث
        public static void CheckAsync(Action<UpdateInfo, Exception> done)
        {
            SynchronizationContext ui = SynchronizationContext.Current;
            Task.Factory.StartNew(delegate
            {
                UpdateInfo info = null; Exception error = null;
                try { info = Check(); }
                catch (Exception ex) { error = ex; }
                if (ui != null) ui.Post(delegate { done(info, error); }, null);
                else done(info, error);
            });
        }

        static HttpWebRequest Request(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Laqta-Updater";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 60000;
            return req;
        }

        static UpdateInfo Check()
        {
            var req = Request("https://api.github.com/repos/" + AppInfo.Repo + "/releases/latest");
            req.Accept = "application/vnd.github+json";
            string json;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream())) json = sr.ReadToEnd();

            var data = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            string tag = (data["tag_name"] as string ?? "").TrimStart('v', 'V');
            Version latest, current;
            if (!Version.TryParse(tag, out latest) || !Version.TryParse(AppInfo.Version, out current)) return null;
            if (latest <= current) return null;

            var assets = data["assets"] as System.Collections.ArrayList;
            if (assets == null) return null;
            foreach (object o in assets)
            {
                var a = o as Dictionary<string, object>;
                if (a == null || !string.Equals(a["name"] as string, AssetName, StringComparison.OrdinalIgnoreCase)) continue;
                var info = new UpdateInfo();
                info.Version = tag;
                info.DownloadUrl = a["browser_download_url"] as string;
                info.Size = Convert.ToInt64(a["size"]);
                object digest;
                if (a.TryGetValue("digest", out digest) && digest is string && ((string)digest).StartsWith("sha256:"))
                    info.Sha256 = ((string)digest).Substring(7).ToLowerInvariant();
                return info;
            }
            return null;
        }

        /// يحمّل النسخة الجديدة ويجهزها. لو نجح يرجع null، وإلا رسالة الخطأ
        public static void InstallAsync(UpdateInfo info, Action<string> done)
        {
            SynchronizationContext ui = SynchronizationContext.Current;
            Task.Factory.StartNew(delegate
            {
                string error = null;
                try { Download(info); }
                catch (UnauthorizedAccessException) { error = "ما عندي صلاحية أكتب في مجلد البرنامج"; }
                catch (Exception ex) { error = ex.Message; Log.Write("update error: " + ex); }
                if (ui != null) ui.Post(delegate { done(error); }, null);
                else done(error);
            });
        }

        static void Download(UpdateInfo info)
        {
            if (File.Exists(NewPath)) File.Delete(NewPath);
            using (var resp = Request(info.DownloadUrl).GetResponse())
            using (Stream src = resp.GetResponseStream())
            using (var dst = File.Create(NewPath)) src.CopyTo(dst);

            // نتأكد إن الملف كامل وسليم قبل لا نستبدل البرنامج
            var fi = new FileInfo(NewPath);
            if (info.Size > 0 && fi.Length != info.Size) { File.Delete(NewPath); throw new IOException("التحميل ما كمل، جرّب مرة ثانية"); }
            byte[] head = new byte[2];
            using (var fs = File.OpenRead(NewPath)) fs.Read(head, 0, 2);
            if (head[0] != 'M' || head[1] != 'Z') { File.Delete(NewPath); throw new IOException("الملف اللي وصل مو برنامج سليم"); }
            if (info.Sha256 != null)
            {
                string hash;
                using (var sha = SHA256.Create())
                using (var fs = File.OpenRead(NewPath))
                    hash = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                if (hash != info.Sha256) { File.Delete(NewPath); throw new IOException("بصمة الملف ما تطابق، ما ركّبت التحديث"); }
            }
        }

        /// يبدّل الملفات ويشغّل النسخة الجديدة. بعدها لازم البرنامج الحالي يقفل نفسه
        public static void SwapAndRestart()
        {
            if (File.Exists(OldPath)) File.Delete(OldPath);
            File.Move(ExePath, OldPath);          // ويندوز يسمح نغيّر اسم البرنامج وهو شغال
            try { File.Move(NewPath, ExePath); }
            catch { File.Move(OldPath, ExePath); throw; }
            Process.Start(ExePath, "--updated");
        }
    }
}
