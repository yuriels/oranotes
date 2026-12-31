using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace OraNotes
{
    /// <summary>一次更新检查的结果：新版本号、说明、发布页与安装包地址。</summary>
    public class UpdateInfo
    {
        public string VersionText;
        public Version Version;
        public string TagName;
        public string Title;
        public string Notes;
        public string PageUrl;
        public string DownloadUrl;
        public string DownloadName;
        public long DownloadSize;
        public string PublishedAt;
    }

    /// <summary>
    /// 检测更新：兼容 GitHub Releases API（releases/latest）与简单清单 JSON
    /// （{ "version": "1.2.0", "notes": "...", "url": "...", "download": "...", "size": 123 }）。
    /// 仅负责网络与解析，可脱离 WinForms 单独测试。
    /// </summary>
    public static class UpdateChecker
    {
        public static bool TryParseVersion(string text, out Version v)
        {
            v = null;
            if (text == null) return false;
            string s = text.Trim();
            if (s.Length == 0) return false;
            if (s[0] == 'v' || s[0] == 'V') s = s.Substring(1).Trim();
            if (s.Length == 0) return false;
            int end = 0;
            while (end < s.Length && ((s[end] >= '0' && s[end] <= '9') || s[end] == '.')) end++;
            string head = s.Substring(0, end).TrimEnd('.');
            if (head.Length == 0) return false;
            string[] parts = head.Split('.');
            if (parts.Length < 1 || parts.Length > 4) return false;
            int[] nums = new int[4];
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) return false;
                int n;
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n)) return false;
                nums[i] = n;
            }
            try { v = new Version(nums[0], nums[1], nums[2], nums[3]); }
            catch { return false; }
            return true;
        }

        public static int CompareVersions(Version a, Version b)
        {
            if (a == null && b == null) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            int[] pa = new int[] { a.Major, a.Minor, Math.Max(0, a.Build), Math.Max(0, a.Revision) };
            int[] pb = new int[] { b.Major, b.Minor, Math.Max(0, b.Build), Math.Max(0, b.Revision) };
            for (int i = 0; i < 4; i++)
            {
                if (pa[i] < pb[i]) return -1;
                if (pa[i] > pb[i]) return 1;
            }
            return 0;
        }

        public static bool IsNewer(Version current, Version latest)
        {
            if (latest == null) return false;
            if (current == null) return true;
            return CompareVersions(current, latest) < 0;
        }

        public static bool IsNewer(string currentText, string latestText)
        {
            Version cur, lat;
            if (!TryParseVersion(currentText, out cur)) return false;
            if (!TryParseVersion(latestText, out lat)) return false;
            return IsNewer(cur, lat);
        }

        public static string FormatSize(long bytes)
        {
            if (bytes < 0) bytes = 0;
            if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return kb.ToString("0.#", CultureInfo.InvariantCulture) + " KB";
            double mb = kb / 1024.0;
            if (mb < 1024) return mb.ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            double gb = mb / 1024.0;
            return gb.ToString("0.00", CultureInfo.InvariantCulture) + " GB";
        }

        /// <summary>解析更新接口返回的 JSON。无法识别时抛出 FormatException。</summary>
        public static UpdateInfo ParseResponse(string json, string sourceUrl)
        {
            object root = LocalSendService.MiniJson.Parse(json);
            Dictionary<string, object> map = root as Dictionary<string, object>;
            if (map == null) throw new FormatException("更新信息不是 JSON 对象");
            UpdateInfo info = new UpdateInfo();
            string ver;
            bool github = map.ContainsKey("tag_name") || map.ContainsKey("assets") || map.ContainsKey("html_url");
            if (github)
            {
                string tag = LocalSendService.MiniJson.GetString(map, "tag_name", null);
                if (string.IsNullOrEmpty(tag)) tag = LocalSendService.MiniJson.GetString(map, "name", null);
                ver = tag;
                info.TagName = tag;
                info.Title = LocalSendService.MiniJson.GetString(map, "name", null);
                info.Notes = LocalSendService.MiniJson.GetString(map, "body", "");
                info.PageUrl = LocalSendService.MiniJson.GetString(map, "html_url", "");
                info.PublishedAt = LocalSendService.MiniJson.GetString(map, "published_at", "");
                object arrObj;
                if (map.TryGetValue("assets", out arrObj))
                {
                    List<object> assets = arrObj as List<object>;
                    if (assets != null)
                    {
                        string bestUrl = "", bestName = "";
                        long bestSize = 0;
                        int bestScore = -1;
                        for (int i = 0; i < assets.Count; i++)
                        {
                            Dictionary<string, object> a = assets[i] as Dictionary<string, object>;
                            if (a == null) continue;
                            string name = LocalSendService.MiniJson.GetString(a, "name", "");
                            string url = LocalSendService.MiniJson.GetString(a, "browser_download_url", "");
                            if (string.IsNullOrEmpty(url)) continue;
                            string lower = name.ToLowerInvariant();
                            if (!lower.EndsWith(".exe")) continue;
                            int score = 1;
                            if (lower.Contains("setup") || lower.Contains("installer")) score += 4;
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestUrl = url;
                                bestName = name;
                                bestSize = LocalSendService.MiniJson.GetLong(a, "size", 0);
                            }
                        }
                        info.DownloadUrl = bestUrl;
                        info.DownloadName = bestName;
                        info.DownloadSize = bestSize;
                    }
                }
            }
            else
            {
                ver = LocalSendService.MiniJson.GetString(map, "version", null);
                if (string.IsNullOrEmpty(ver)) ver = LocalSendService.MiniJson.GetString(map, "tag_name", null);
                info.TagName = ver;
                info.Title = LocalSendService.MiniJson.GetString(map, "title", null);
                if (string.IsNullOrEmpty(info.Title)) info.Title = LocalSendService.MiniJson.GetString(map, "name", null);
                info.Notes = LocalSendService.MiniJson.GetString(map, "notes", null);
                if (info.Notes == null) info.Notes = LocalSendService.MiniJson.GetString(map, "changelog", null);
                if (info.Notes == null) info.Notes = LocalSendService.MiniJson.GetString(map, "body", "");
                string page = LocalSendService.MiniJson.GetString(map, "page", null);
                if (string.IsNullOrEmpty(page)) page = LocalSendService.MiniJson.GetString(map, "url", "");
                if (string.IsNullOrEmpty(page)) page = LocalSendService.MiniJson.GetString(map, "html_url", "");
                info.PageUrl = page;
                string dl = LocalSendService.MiniJson.GetString(map, "download", null);
                if (string.IsNullOrEmpty(dl)) dl = LocalSendService.MiniJson.GetString(map, "downloadUrl", null);
                if (string.IsNullOrEmpty(dl)) dl = LocalSendService.MiniJson.GetString(map, "installer", "");
                info.DownloadUrl = dl;
                info.DownloadName = LocalSendService.MiniJson.GetString(map, "downloadName", "");
                info.DownloadSize = LocalSendService.MiniJson.GetLong(map, "size", 0);
                info.PublishedAt = LocalSendService.MiniJson.GetString(map, "publishedAt", "");
            }
            Version v;
            if (!TryParseVersion(ver, out v)) throw new FormatException("无法识别版本号");
            info.Version = v;
            info.VersionText = v.Major + "." + v.Minor + "." + v.Build + (v.Revision > 0 ? "." + v.Revision : "");
            if (string.IsNullOrEmpty(info.Title)) info.Title = "oranotes " + info.VersionText;
            if (info.Notes == null) info.Notes = "";
            if (info.Notes.Length > 4000) info.Notes = info.Notes.Substring(0, 4000);
            if (info.PageUrl == null) info.PageUrl = "";
            if (info.DownloadUrl == null) info.DownloadUrl = "";
            if (info.PublishedAt == null) info.PublishedAt = "";
            return info;
        }

        public static UpdateInfo Fetch(string url, int timeoutMs, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(url)) { error = "未配置更新地址"; return null; }
            if (timeoutMs < 500) timeoutMs = 500;
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.UserAgent = "oranotes/" + AppInfo.Version;
                req.Accept = "application/json, text/plain, */*";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.AllowAutoRedirect = true;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader reader = new StreamReader(s, Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    try { return ParseResponse(body, url); }
                    catch (FormatException) { error = "更新服务器返回的内容无法识别"; return null; }
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse resp = ex.Response as HttpWebResponse;
                if (resp != null)
                {
                    int code = (int)resp.StatusCode;
                    if (code == 404) error = "未找到发布信息（仓库可能尚未发布版本）";
                    else if (code == 403 || code == 429) error = "更新服务器请求过于频繁，请稍后再试";
                    else error = "更新服务器返回 HTTP " + code;
                }
                else if (ex.Status == WebExceptionStatus.Timeout) error = "连接更新服务器超时，请检查网络";
                else error = "无法连接更新服务器，请检查网络";
                return null;
            }
            catch (Exception ex)
            {
                error = "检查更新失败：" + ex.Message;
                return null;
            }
        }

        public static string DefaultDownloadPath(UpdateInfo info)
        {
            string name = "";
            if (info != null && !string.IsNullOrEmpty(info.DownloadName)) name = info.DownloadName;
            if (name.Length == 0 && info != null && !string.IsNullOrEmpty(info.DownloadUrl))
            {
                try
                {
                    Uri u = new Uri(info.DownloadUrl);
                    name = Path.GetFileName(u.AbsolutePath);
                }
                catch { }
            }
            string ver = info != null && !string.IsNullOrEmpty(info.VersionText) ? info.VersionText : "update";
            if (string.IsNullOrEmpty(name)) name = "oranotes-" + ver + "-setup.exe";
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Trim();
            if (name.Length == 0 || !name.ToLowerInvariant().EndsWith(".exe")) name = "oranotes-" + ver + "-setup.exe";
            return Path.Combine(Path.Combine(Path.GetTempPath(), "oranotes-update"), name);
        }

        public static bool DownloadInstaller(UpdateInfo info, string destPath, Action<long, long> progress, Func<bool> cancelled, out string error)
        {
            error = null;
            if (info == null || string.IsNullOrEmpty(info.DownloadUrl)) { error = "没有可下载的安装包"; return false; }
            try
            {
                string dir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(destPath)) File.Delete(destPath);
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(info.DownloadUrl);
                req.Method = "GET";
                req.UserAgent = "oranotes/" + AppInfo.Version;
                req.Timeout = 20000;
                req.ReadWriteTimeout = 20000;
                req.AllowAutoRedirect = true;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    long total = resp.ContentLength > 0 ? resp.ContentLength : info.DownloadSize;
                    byte[] buf = new byte[32768];
                    long got = 0;
                    if (progress != null) progress(0, total);
                    while (true)
                    {
                        if (cancelled != null && cancelled()) { error = "已取消下载"; return false; }
                        int n = s.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        fs.Write(buf, 0, n);
                        got += n;
                        if (progress != null) progress(got, total);
                    }
                    if (total > 0 && got != total)
                    {
                        error = "下载不完整（" + FormatSize(got) + " / " + FormatSize(total) + "）";
                        return false;
                    }
                    if (got <= 0) { error = "安装包为空"; return false; }
                }
                return true;
            }
            catch (WebException ex)
            {
                HttpWebResponse resp = ex.Response as HttpWebResponse;
                if (resp != null) error = "下载失败：服务器返回 HTTP " + (int)resp.StatusCode;
                else if (ex.Status == WebExceptionStatus.Timeout) error = "下载超时，请检查网络后重试";
                else error = "下载失败，请检查网络";
                return false;
            }
            catch (Exception ex)
            {
                error = "下载失败：" + ex.Message;
                return false;
            }
        }
    }
}
