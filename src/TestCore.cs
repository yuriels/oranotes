using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using OraNotes;

namespace OraNotes.Tests
{
    internal static class TestCore
    {
        private static int passed;
        private static int failed;

        private static void Check(bool cond, string name)
        {
            if (cond) { passed++; Console.WriteLine("  PASS  " + name); }
            else { failed++; Console.WriteLine("  FAIL  " + name); }
        }

        private static void Eq(string a, string b, string name)
        {
            Check(a == b, name + (a == b ? "" : "  [got=" + a + " expected=" + b + "]"));
        }

        private static string NewTempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "oranotes-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("oranotes core tests");
            try
            {
                TestText();
                TestClips();
                TestNotes();
                TestPersistence();
                TestRecoveryActions();
                TestRobustness();
                TestLocalSend();
                TestSettingsAndBall();
                TestUpdateParse();
                TestUpdateNetwork();
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("  EXCEPTION  " + ex);
            }
            Console.WriteLine("result: " + passed + " passed, " + failed + " failed");
            return failed == 0 ? 0 : 1;
        }

        private static void TestText()
        {
            Console.WriteLine("[text]");
            Eq(AppStore.NormalizeText("  a\r\nb\rc\0  "), "a\nb\nc", "normalize CRLF/CR/NUL and trim");
            Eq(AppStore.NormalizeText("   \r\n\t "), "", "whitespace-only becomes empty");
            Check(AppStore.NormalizeText(null) == "", "null becomes empty");
            string big = new string('x', AppStore.MaxTextLength + 500);
            Check(AppStore.NormalizeText(big).Length == AppStore.MaxTextLength, "long text truncated to limit");
        }

        private static void TestRecoveryActions()
        {
            string dir = NewTempDir();
            try
            {
                AppStore s = new AppStore(dir);
                bool added; Entry note;
                Check(s.SaveNewNote("keep me", "manual", 1000, out note, out added) && added, "transactional note saved");
                string id = note.Id;
                byte[] original = File.ReadAllBytes(s.DataPath);
                using (FileStream locked = new FileStream(s.DataPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Check(!s.SaveNewNote("unsaved draft", "manual", 2000, out note, out added), "locked file rejects save");
                    Check(s.Data.Notes.Count == 1 && s.Data.Notes[0].Id == id, "failed save rolls back memory");
                    Check(!s.RemoveAndSave(false, id) && s.Data.Notes.Count == 1, "failed delete restores entry");
                    Check(!s.CanUndo, "failed delete creates no undo record");
                }
                Check(Convert.ToBase64String(original) == Convert.ToBase64String(File.ReadAllBytes(s.DataPath)), "failed replace preserves original bytes");
                Check(s.RemoveAndSave(false, null) && s.CanUndo, "clear is undoable");
                Check(s.SaveNewNote("added after clear", "manual", 3000, out note, out added), "new entry after clear");
                using (FileStream locked = new FileStream(s.DataPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    Check(!s.UndoRemoval() && s.Data.Notes.Count == 1 && s.CanUndo, "failed undo preserves slot and current list");
                Check(s.UndoRemoval() && s.Data.Notes.Count == 2, "undo preserves later additions");
                Check(s.Data.Notes[0].Text == "added after clear", "undo retains chronology");
                Check(!s.CanUndo && !s.UndoRemoval(), "undo applies only once");
                AppStore reopened = new AppStore(dir);
                Check(reopened.Data.Notes.Count == 2, "undo persisted to disk");
                Entry clip = s.AddClip("duplicate", "test", 4000, out added);
                s.SaveData();
                s.RemoveAndSave(true, clip.Id);
                s.AddClip("duplicate", "test", 5000, out added);
                Check(s.UndoRemoval() && s.Data.Clips.Count == 1, "undo avoids duplicate recaptured text");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        private static void TestClips()
        {
            Console.WriteLine("[clips]");
            string dir = NewTempDir();
            try
            {
                AppStore s = new AppStore(dir);
                bool isNew;
                Entry a = s.AddClip("第一条", "chrome", 1000, out isNew);
                Check(a != null && isNew, "add first clip");
                Entry b = s.AddClip("第二条", "Code", 2000, out isNew);
                Check(b != null && isNew, "add second clip");
                Check(s.Data.Clips.Count == 2 && s.Data.Clips[0].Text == "第二条", "newest clip first");

                Entry again = s.AddClip("第一条", "msedge", 3000, out isNew);
                Check(!isNew && again.Id == a.Id, "duplicate copy moves existing entry without adding");
                Check(s.Data.Clips.Count == 2 && s.Data.Clips[0].Text == "第一条" && again.At == 3000, "moved to top with refreshed time");
                Check(again.Source == "msedge", "source refreshed on duplicate");
                Check(s.AddClip("  \r\n ", "chrome", 4000, out isNew) == null, "empty text ignored");
                Entry dupTrim = s.AddClip("  第一条  ", "", 5000, out isNew);
                Check(dupTrim != null && !isNew && dupTrim.Id == a.Id && s.Data.Clips.Count == 2 && dupTrim.At == 5000, "trimmed duplicate recognized and refreshed");

                s.AddClip("第三条", "wechat", 6000, out isNew);
                s.Settings.HistoryLimit = 50;
                for (int i = 0; i < 60; i++) s.AddClip("批量 " + i, "test", 7000 + i, out isNew);
                Check(s.Data.Clips.Count == 50, "history trimmed to limit");
                Check(s.Data.Clips[0].Text == "批量 59", "trim keeps newest");

                Check(s.DeleteClip(s.Data.Clips[0].Id), "delete clip");
                Check(!s.DeleteClip("not-exist"), "delete missing clip returns false");
                s.ClearClips();
                Check(s.Data.Clips.Count == 0, "clear clips");
            }
            finally { TryDelete(dir); }
        }

        private static void TestNotes()
        {
            Console.WriteLine("[notes]");
            string dir = NewTempDir();
            try
            {
                AppStore s = new AppStore(dir);
                bool isNew;
                Entry n1 = s.AddNote("  买牛奶\r\n交电费  ", "manual", 1000, out isNew);
                Check(n1 != null && isNew && n1.Text == "买牛奶\n交电费", "add note normalizes text");
                Check(n1.Origin == "manual", "manual origin");
                Entry n2 = s.AddNote("周五前回复邮件", "manual", 2000, out isNew);
                Check(s.Data.Notes.Count == 2 && s.Data.Notes[0].Id == n2.Id, "newest note first");
                Entry dup = s.AddNote("买牛奶\n交电费", "", 3000, out isNew);
                Check(!isNew && dup.Id == n1.Id && s.Data.Notes[0].Id == n1.Id && s.Data.Notes.Count == 2, "duplicate note moved to top");

                Entry clip = s.AddClip("来自剪贴板的一段话", "chrome", 3500, out isNew);
                Entry p1 = s.PromoteClipToNote(clip, 4000, out isNew);
                Check(p1 != null && isNew && p1.Origin == "clip" && s.Data.Notes.Count == 3, "promote clip creates note with clip origin");
                Entry p2 = s.PromoteClipToNote(clip, 4500, out isNew);
                Check(!isNew && p2.Id == p1.Id && s.Data.Notes.Count == 3, "promote same clip twice does not duplicate");
                Check(s.Data.Notes[0].Id == p1.Id, "promoted note is on top");

                Check(s.UpdateNote(p1.Id, "改过的内容", 5000), "update note");
                Check(s.FindNote(p1.Id).Text == "改过的内容" && s.Data.Notes[0].Id == p1.Id, "updated note moves to top");
                Check(!s.UpdateNote(p1.Id, "   ", 6000), "empty update rejected");
                Check(s.FindNote(p1.Id).Text == "改过的内容", "rejected update keeps old text");
                Check(!s.UpdateNote("missing", "abc", 6000), "update missing note returns false");

                Check(s.DeleteNote(p1.Id) && s.Data.Notes.Count == 2, "delete note");
                s.ClearNotes();
                Check(s.Data.Notes.Count == 0, "clear notes");
            }
            finally { TryDelete(dir); }
        }

        private static void TestPersistence()
        {
            Console.WriteLine("[persistence]");
            string dir = NewTempDir();
            try
            {
                AppStore s = new AppStore(dir);
                bool isNew;
                s.AddClip("持久化剪贴 \"引号\" \\ 反斜杠 \n 换行", "chrome", 1234567890123, out isNew);
                s.AddNote("持久化随记 <b>不解析</b> & 符号", "manual", 1234567890124, out isNew);
                s.Settings.Mode = AppSettings.ModeDesktop;
                s.Settings.AutoStart = true;
                s.Settings.AutoSwitch = false;
                s.Settings.HistoryLimit = 500;
                s.Settings.X = -1100; s.Settings.Y = 42; s.Settings.W = 420; s.Settings.H = 600; s.Settings.HasPos = true;
                Check(s.SaveData(), "save data");
                Check(s.SaveSettings(), "save settings");

                AppStore r = new AppStore(dir);
                Check(r.Data.Clips.Count == 1 && r.Data.Clips[0].Text == "持久化剪贴 \"引号\" \\ 反斜杠 \n 换行", "clip roundtrip with special chars");
                Check(r.Data.Clips[0].At == 1234567890123 && r.Data.Clips[0].Source == "chrome", "clip metadata roundtrip");
                Check(r.Data.Notes.Count == 1 && r.Data.Notes[0].Text == "持久化随记 <b>不解析</b> & 符号" && r.Data.Notes[0].Origin == "manual", "note roundtrip");
                Check(r.Settings.Mode == AppSettings.ModeDesktop && r.Settings.AutoStart && !r.Settings.AutoSwitch, "settings roundtrip");
                Check(r.Settings.HistoryLimit == 500 && r.Settings.X == -1100 && r.Settings.Y == 42 && r.Settings.W == 420 && r.Settings.H == 600 && r.Settings.HasPos, "settings geometry roundtrip");

                // 旧版/缺字段设置：默认值应正确
                File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"mode\":\"desktop\"}", Encoding.UTF8);
                AppStore o = new AppStore(dir);
                Check(o.Settings.Mode == "desktop" && !o.Settings.Paused && o.Settings.AutoSwitch, "missing settings fields fall back to safe defaults");
                Check(o.Settings.HistoryLimit == 200 && o.Settings.W == 384 && o.Settings.H == 560 && !o.Settings.HasPos, "missing geometry gets defaults");

                // 非法值规范化
                AppStore bad = new AppStore(NewTempDir());
                bad.Settings.Mode = "weird"; bad.Settings.W = 10; bad.Settings.H = 99999; bad.Settings.HistoryLimit = -3;
                bad.Settings.Normalize();
                Check(bad.Settings.Mode == "topmost" && bad.Settings.W == 384 && bad.Settings.H == 560 && bad.Settings.HistoryLimit == 200, "invalid settings normalized");
                Check(AppSettings.NearestLimit(60) == 50 && AppSettings.NearestLimit(120) == 100 && AppSettings.NearestLimit(260) == 200 && AppSettings.NearestLimit(800) == 500, "history limit buckets");

                // 生效设置时裁剪历史
                AppStore t = new AppStore(dir);
                for (int i = 0; i < 60; i++) t.AddClip("item " + i, "x", 1000 + i, out isNew);
                AppSettings next = t.Settings.Copy();
                next.HistoryLimit = 50;
                t.ApplySettings(next);
                Check(t.Data.Clips.Count == 50, "ApplySettings trims clips");
                AppStore t2 = new AppStore(dir);
                Check(t2.Data.Clips.Count == 50 && t2.Settings.HistoryLimit == 50, "settings and trim persisted");
            }
            finally { TryDelete(dir); }
        }

        private static void TestRobustness()
        {
            Console.WriteLine("[robustness]");
            string dir = NewTempDir();
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "data.json"), "{ this is not json", Encoding.UTF8);
                File.WriteAllText(Path.Combine(dir, "settings.json"), "[broken", Encoding.UTF8);
                AppStore s = new AppStore(dir);
                Check(s.Data.Clips != null && s.Data.Notes != null && s.Data.Clips.Count == 0, "corrupt data.json falls back to empty store");
                Check(s.Settings != null && s.Settings.Mode == "topmost" && s.Settings.HistoryLimit == 200, "corrupt settings.json falls back to defaults");
                string[] backups = Directory.GetFiles(dir, "*.corrupt-*.json");
                Check(backups.Length == 2, "corrupt files backed up");
                bool isNew;
                s.AddClip("恢复后仍可用", "test", 1000, out isNew);
                Check(s.SaveData() && new AppStore(dir).Data.Clips.Count == 1, "store usable after corrupt recovery");

                // 数据文件中夹带空条目、缺失 id、时间乱序
                string json = "{\"version\":1,\"clips\":[{\"text\":\"old\",\"at\":10},{\"text\":\"   \",\"at\":20},{\"text\":\"new\",\"at\":30},null],\"notes\":[{\"text\":\"note\",\"at\":5}]}";
                File.WriteAllText(Path.Combine(dir, "data.json"), json, Encoding.UTF8);
                AppStore s2 = new AppStore(dir);
                Check(s2.Data.Clips.Count == 2, "sanitize drops empty/null clips");
                Check(s2.Data.Clips[0].Text == "new" && s2.Data.Clips[1].Text == "old", "sanitize sorts clips by time desc");
                Check(!string.IsNullOrEmpty(s2.Data.Clips[0].Id) && !string.IsNullOrEmpty(s2.Data.Clips[1].Id), "sanitize fills missing ids");
                Check(s2.Data.Notes.Count == 1 && s2.Data.Notes[0].Text == "note", "notes survive sanitize");
            }
            finally { TryDelete(dir); }
        }

        private static void TestLocalSend()
        {
            Console.WriteLine("[localsend]");
            LocalSendService a = null, b = null;
            TcpListener blocker = null;
            try
            {
                a = new LocalSendService("测试甲", "fp-aaaa", 0, false, null);
                b = new LocalSendService("测试乙", "fp-bbbb", 0, false, null);
                a.Start();
                b.Start();
                Check(a.IsRunning && b.IsRunning && a.Port > 0 && b.Port > 0 && a.Port != b.Port, "services listen on loopback ports");
                string baseUrl = "http://127.0.0.1:" + a.Port;

                // /info 与 /register
                int st; string body;
                bool ok = LocalSendService.HttpRequest("GET", baseUrl + "/api/localsend/v2/info", null, null, 2000, out st, out body);
                LsDeviceInfo info = LocalSendService.ParseJson<LsDeviceInfo>(body);
                Check(ok && st == 200 && info != null && info.Alias == "测试甲" && info.Fingerprint == "fp-aaaa" && info.Port == a.Port && info.Protocol == "http", "GET /info returns own device info");
                Check(LocalSendService.ParseJson<LsDeviceInfo>(body) != null && !body.Contains("\"announce\":true"), "info response has no announce=true");

                ok = LocalSendService.HttpRequest("POST", baseUrl + "/api/localsend/v2/register", "application/json",
                    Encoding.UTF8.GetBytes(LocalSendService.SerializeJson(b.OurInfo(false))), 2000, out st, out body);
                LsDeviceInfo regResp = LocalSendService.ParseJson<LsDeviceInfo>(body);
                Check(ok && st == 200 && regResp != null && regResp.Alias == "测试甲", "POST /register returns receiver info");
                List<LocalSendPeer> peersOfA = a.GetPeers();
                Check(peersOfA.Count == 1 && peersOfA[0].Alias == "测试乙" && peersOfA[0].Ip == "127.0.0.1" && peersOfA[0].Port == b.Port && peersOfA[0].CanSend, "register records peer address and port");

                // 发送文字消息 -> 接收端回调
                LocalSendPeer peerA = new LocalSendPeer();
                peerA.Key = "fp-aaaa"; peerA.Alias = "测试甲"; peerA.Ip = "127.0.0.1"; peerA.Port = a.Port; peerA.Protocol = "http"; peerA.Fingerprint = "fp-aaaa";
                string text = "来自 LocalSend 的文字\nhttps://example.com/a?x=1&y=2";
                ManualResetEvent got = new ManualResetEvent(false);
                LocalSendIncoming received = null;
                a.TextReceived += delegate(LocalSendIncoming inc) { received = inc; got.Set(); };
                string err;
                bool sent = b.SendText(peerA, text, out err);
                bool signaled = got.WaitOne(4000);
                Check(sent && err == null, "SendText succeeds" + (err != null ? " [" + err + "]" : ""));
                Check(signaled && received != null && received.Text == text && received.SenderAlias == "测试乙" && received.FileCount == 1, "receiver gets exact text and sender alias");
                Check(received != null && received.SenderIp == "127.0.0.1", "receiver records sender ip");

                // 预览字段：短文本带 preview，超长文本不带 preview，接收端给出可读说明
                got.Reset();
                string longPreviewSeen = null;
                a.ApproveIncoming = delegate(LocalSendIncoming inc) { longPreviewSeen = inc.Preview; return true; };
                Check(b.SendText(peerA, new string('长', 20000), out err) && got.WaitOne(4000) && received != null && received.Text.Length == 20000, "send long text without preview");
                Check(longPreviewSeen != null && longPreviewSeen.Contains("长文本") && longPreviewSeen.Contains("KB"), "long text approval gets readable placeholder preview");
                a.ApproveIncoming = null;
                // 构造超长文本 prepare 请求直接检查 JSON 不含 preview 字段
                LsFileDto longFile = new LsFileDto();
                longFile.Id = "lf1"; longFile.FileName = "x.txt"; longFile.Size = 20000; longFile.FileType = "text/plain";
                LsPrepareUploadRequest lr = new LsPrepareUploadRequest();
                lr.Info = b.OurInfo(false); lr.Files = new Dictionary<string, LsFileDto>(); lr.Files["lf1"] = longFile;
                string lj = LocalSendService.SerializeJson(lr);
                Check(!lj.Contains("\"preview\""), "omitted preview is not serialized in prepare JSON");

                // 用户拒绝
                bool anyDelivered = false;
                a.TextReceived += delegate { anyDelivered = true; };
                a.ApproveIncoming = delegate(LocalSendIncoming inc) { return false; };
                bool rejected = b.SendText(peerA, "会被拒绝的文字", out err);
                Check(!rejected && err != null && err.Contains("拒绝") && !anyDelivered, "rejected transfer returns 403 and maps error");
                a.ApproveIncoming = null;
                Thread.Sleep(120);

                // 非文字文件被拒绝
                LsPrepareUploadRequest img = new LsPrepareUploadRequest();
                img.Info = b.OurInfo(false);
                img.Files = new Dictionary<string, LsFileDto>();
                LsFileDto png = new LsFileDto(); png.Id = "p1"; png.FileName = "photo.png"; png.Size = 10; png.FileType = "image/png";
                img.Files["p1"] = png;
                ok = LocalSendService.HttpRequest("POST", baseUrl + "/api/localsend/v2/prepare-upload", "application/json",
                    Encoding.UTF8.GetBytes(LocalSendService.SerializeJson(img)), 2000, out st, out body);
                Check(ok && st == 403, "non-text file rejected with 403");

                // 会话占用 -> 409；取消后恢复
                LsPrepareUploadRequest req1 = new LsPrepareUploadRequest();
                req1.Info = b.OurInfo(false);
                req1.Files = new Dictionary<string, LsFileDto>();
                byte[] hello = Encoding.UTF8.GetBytes("hello");
                LsFileDto f1 = new LsFileDto(); f1.Id = "f1"; f1.FileName = "a.txt"; f1.Size = hello.Length; f1.FileType = "text/plain"; f1.Sha256 = LocalSendService.Sha256Hex(hello);
                req1.Files["f1"] = f1;
                string req1Json = LocalSendService.SerializeJson(req1);
                ok = LocalSendService.HttpRequest("POST", baseUrl + "/api/localsend/v2/prepare-upload", "application/json", Encoding.UTF8.GetBytes(req1Json), 2000, out st, out body);
                LsPrepareUploadResponse pr1 = LocalSendService.ParseJson<LsPrepareUploadResponse>(body);
                Check(ok && st == 200 && pr1 != null && !string.IsNullOrEmpty(pr1.SessionId) && pr1.Files.ContainsKey("f1"), "prepare-upload creates session and token");
                bool busy = b.SendText(peerA, "并发的第二条", out err);
                Check(!busy && err != null && err.Contains("正忙"), "second session rejected with 409");
                ok = LocalSendService.HttpRequest("POST", baseUrl + "/api/localsend/v2/cancel?sessionId=" + pr1.SessionId, null, null, 2000, out st, out body);
                Check(ok && st == 200, "cancel releases session");

                // 校验 sha256 不一致 -> 422
                LsPrepareUploadRequest req2 = new LsPrepareUploadRequest();
                req2.Info = b.OurInfo(false);
                req2.Files = new Dictionary<string, LsFileDto>();
                LsFileDto f2 = new LsFileDto(); f2.Id = "f2"; f2.FileName = "b.txt"; f2.Size = 3; f2.FileType = "text/plain"; f2.Sha256 = LocalSendService.Sha256Hex(Encoding.UTF8.GetBytes("abc"));
                req2.Files["f2"] = f2;
                ok = LocalSendService.HttpRequest("POST", baseUrl + "/api/localsend/v2/prepare-upload", "application/json", Encoding.UTF8.GetBytes(LocalSendService.SerializeJson(req2)), 2000, out st, out body);
                LsPrepareUploadResponse pr2 = LocalSendService.ParseJson<LsPrepareUploadResponse>(body);
                string token2 = pr2 != null && pr2.Files.ContainsKey("f2") ? pr2.Files["f2"] : "";
                string upUrl = baseUrl + "/api/localsend/v2/upload?sessionId=" + pr2.SessionId + "&fileId=f2&token=" + token2;
                bool upOk = LocalSendService.HttpRequest("POST", upUrl, "application/octet-stream", Encoding.UTF8.GetBytes("xyz"), 2000, out st, out body);
                Check(upOk && st == 422, "sha256 mismatch responds 422");
                LocalSendService.HttpRequest("POST", baseUrl + "/api/localsend/v2/cancel?sessionId=" + pr2.SessionId, null, null, 2000, out st, out body);
                Thread.Sleep(100);

                // 错误路由 / 非法 JSON
                LocalSendService.HttpRequest("GET", baseUrl + "/api/nope", null, null, 2000, out st, out body);
                Check(st == 404, "unknown route responds 404");
                LocalSendService.HttpRequest("POST", baseUrl + "/api/localsend/v2/register", "application/json", Encoding.UTF8.GetBytes("not json"), 2000, out st, out body);
                Check(st == 400, "invalid JSON responds 400");

                // 端口被占用时自动回退
                blocker = new TcpListener(IPAddress.Any, 0);
                blocker.Start();
                int blockedPort = ((IPEndPoint)blocker.LocalEndpoint).Port;
                LocalSendService c = new LocalSendService("测试丙", "fp-cccc", blockedPort, false, null);
                c.Start();
                Check(c.IsRunning && c.Port > 0 && c.Port != blockedPort, "falls back to another port when preferred port is busy");
                c.Dispose();

                // 自发现过滤：相同指纹不会加入设备表
                int before = a.GetPeers().Count;
                LsDeviceInfo selfInfo = a.OurInfo(false);
                LocalSendService.HttpRequest("POST", baseUrl + "/api/localsend/v2/register", "application/json", Encoding.UTF8.GetBytes(LocalSendService.SerializeJson(selfInfo)), 2000, out st, out body);
                Check(a.GetPeers().Count == before, "self fingerprint ignored during register");
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("  EXCEPTION  " + ex);
            }
            finally
            {
                if (blocker != null) { try { blocker.Stop(); } catch { } }
                if (a != null) a.Dispose();
                if (b != null) b.Dispose();
            }
        }

        private static void TestSettingsAndBall()
        {
            Console.WriteLine("[theme/ball/update-settings]");
            string dir = NewTempDir();
            try
            {
                AppStore s = new AppStore(dir);
                Check(s.Settings.EffectiveTheme == AppSettings.ThemeLight && s.Settings.Theme == null, "default theme is light");
                Check(s.Settings.EffectiveCloseAction == AppSettings.CloseActionTray && s.Settings.CloseAction == null, "default close action is tray");
                s.Settings.Theme = "dark";
                s.Settings.CloseAction = AppSettings.CloseActionExit;
                s.Settings.BallX = 2504; s.Settings.BallY = 684; s.Settings.BallHasPos = true;
                s.Settings.UpdateUrl = " https://example.com/manifest.json ";
                AppSettings c = s.Settings.Copy();
                Check(c.EffectiveTheme == AppSettings.ThemeDark && c.EffectiveCloseAction == AppSettings.CloseActionExit && c.BallX == 2504 && c.BallY == 684 && c.BallHasPos && c.UpdateUrl == " https://example.com/manifest.json ", "settings copy keeps v1.2 fields");
                c.Normalize();
                Check(c.UpdateUrl == "https://example.com/manifest.json" && c.CloseAction == AppSettings.CloseActionExit, "update url trimmed, exit close action kept");
                s.ApplySettings(c);
                AppStore r = new AppStore(dir);
                Check(r.Settings.EffectiveTheme == AppSettings.ThemeDark && r.Settings.EffectiveCloseAction == AppSettings.CloseActionExit && r.Settings.BallX == 2504 && r.Settings.BallY == 684 && r.Settings.BallHasPos && r.Settings.UpdateUrl == "https://example.com/manifest.json", "v1.2 settings roundtrip");
                AppSettings closeInv = new AppSettings(); closeInv.CloseAction = "TRAY"; closeInv.Normalize();
                Check(closeInv.CloseAction == null && closeInv.EffectiveCloseAction == AppSettings.CloseActionTray, "tray close action normalized to default");
                AppSettings closeBad = new AppSettings(); closeBad.CloseAction = "minimize"; closeBad.Normalize();
                Check(closeBad.CloseAction == null && closeBad.EffectiveCloseAction == AppSettings.CloseActionTray, "unknown close action falls back to tray");
                AppSettings inv = new AppSettings(); inv.Theme = "DARK"; inv.UpdateUrl = "ftp://bad"; inv.Normalize();
                Check(inv.Theme == AppSettings.ThemeDark && inv.UpdateUrl == null, "theme case-insensitive, non-http update url cleared");
                AppSettings d = new AppSettings(); d.Theme = "neon"; d.UpdateUrl = "javascript:alert(1)"; d.Normalize();
                Check(d.Theme == null && d.EffectiveTheme == AppSettings.ThemeLight && d.UpdateUrl == null, "unknown theme falls back to light");
                AppSettings legacy = new AppSettings(); legacy.Theme = "glass"; legacy.Normalize();
                Check(legacy.Theme == null && legacy.EffectiveTheme == AppSettings.ThemeLight, "legacy glass/sufeng theme falls back to light");

                File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"mode\":\"topmost\",\"theme\":\"glass\"}", Encoding.UTF8);
                AppStore part = new AppStore(dir);
                Check(part.Settings.EffectiveTheme == "light" && !part.Settings.BallHasPos && part.Settings.UpdateUrl == null, "theme loads without other v1.2 fields");

                int x, y;
                BallGeometry.Snap(2504, 700, 56, 0, 24, 2560, 1376, out x, out y);
                Check(x == 2504 && y == 700, "ball near right edge snaps right");
                BallGeometry.Snap(20, 700, 56, 0, 24, 2560, 1376, out x, out y);
                Check(x == 0 && y == 700, "ball near left edge snaps left");
                BallGeometry.Snap(1280 - 28, 700, 56, 0, 24, 2560, 1376, out x, out y);
                Check(x == 0, "ball at center snaps to nearer/tie left edge");
                BallGeometry.Snap(2504, 10, 56, 0, 24, 2560, 1376, out x, out y);
                Check(y == 24, "ball y clamped to top of work area");
                BallGeometry.Snap(2504, 5000, 56, 0, 24, 2560, 1376, out x, out y);
                Check(y == 24 + 1376 - 56, "ball y clamped to bottom of work area");
                BallGeometry.Snap(-200, 100, 56, -1920, 0, 1920, 1040, out x, out y);
                Check(x == -56 && y == 100, "ball on left monitor snaps to that monitor's edge");
                Check(AppInfo.Version == "1.4.0" && AppInfo.CurrentVersion.Major == 1 && AppInfo.CurrentVersion.Minor == 4 && AppInfo.CurrentVersion.Build == 0, "app version is 1.4.0");
            }
            finally { TryDelete(dir); }
        }

        private static void TestUpdateParse()
        {
            Console.WriteLine("[update-parse]");
            Version v;
            Check(UpdateChecker.TryParseVersion("1.2.0", out v) && v.Major == 1 && v.Minor == 2 && v.Build == 0 && v.Revision == 0, "parse x.y.z version");
            Check(UpdateChecker.TryParseVersion(" v1.3.0-beta.1 ", out v) && v.Minor == 3 && v.Build == 0, "parse v-prefixed prerelease");
            Check(UpdateChecker.TryParseVersion("2", out v) && v.Major == 2 && v.Minor == 0, "parse single component");
            Check(UpdateChecker.TryParseVersion("1.2.3.4", out v) && v.Revision == 4, "parse four components");
            Check(!UpdateChecker.TryParseVersion("abc", out v), "reject non-numeric");
            Check(!UpdateChecker.TryParseVersion("", out v) && !UpdateChecker.TryParseVersion(null, out v), "reject empty version");
            Check(!UpdateChecker.TryParseVersion("1..2", out v), "reject empty component");
            Check(!UpdateChecker.TryParseVersion("1.2.3.4.5", out v), "reject five components");
            Check(UpdateChecker.IsNewer("1.2.0", "1.3.0"), "1.3.0 newer than 1.2.0");
            Check(UpdateChecker.IsNewer("1.2.0", "v1.2.0.1"), "fourth component counts");
            Check(UpdateChecker.IsNewer("1.9.0", "1.10.0"), "numeric not lexical compare");
            Check(!UpdateChecker.IsNewer("1.2.0", "1.2.0"), "same version not newer");
            Check(!UpdateChecker.IsNewer("1.2.0", "1.1.9"), "older not newer");
            Check(!UpdateChecker.IsNewer("bad", "1.3.0") && !UpdateChecker.IsNewer("1.2.0", "bad"), "invalid versions never newer");
            Check(UpdateChecker.FormatSize(0) == "0 B" && UpdateChecker.FormatSize(1023) == "1023 B" && UpdateChecker.FormatSize(1024) == "1 KB" && UpdateChecker.FormatSize(1536) == "1.5 KB" && UpdateChecker.FormatSize(5 * 1024 * 1024) == "5.0 MB" && UpdateChecker.FormatSize(2L * 1024 * 1024 * 1024) == "2.00 GB", "format sizes");

            string gh = "{\"tag_name\":\"v1.3.0\",\"name\":\"oranotes 1.3.0\",\"body\":\"更新说明\\n- 贴边悬浮球\",\"html_url\":\"https://github.com/yuriels/oranotes/releases/tag/v1.3.0\",\"published_at\":\"2026-12-31T02:00:00Z\",\"assets\":[{\"name\":\"source.zip\",\"browser_download_url\":\"https://x/source.zip\",\"size\":10},{\"name\":\"oranotes-1.3.0-portable.exe\",\"browser_download_url\":\"https://x/portable.exe\",\"size\":20},{\"name\":\"oranotes-1.3.0-setup.exe\",\"browser_download_url\":\"https://x/oranotes-1.3.0-setup.exe\",\"size\":1536000}]}";
            UpdateInfo gi = UpdateChecker.ParseResponse(gh, "url");
            Check(gi.VersionText == "1.3.0" && gi.Version == new Version(1, 3, 0, 0) && gi.Title == "oranotes 1.3.0" && gi.Notes.Contains("贴边悬浮球") && gi.PageUrl.Contains("/releases/tag/v1.3.0") && gi.DownloadUrl == "https://x/oranotes-1.3.0-setup.exe" && gi.DownloadName == "oranotes-1.3.0-setup.exe" && gi.DownloadSize == 1536000 && gi.PublishedAt.StartsWith("2026-12-31"), "parse GitHub release json");
            string manifest = "{\"version\":\"v1.4.0\",\"title\":\"oranotes 1.4\",\"notes\":\"清单说明\",\"url\":\"https://example.com/release\",\"download\":\"https://example.com/setup.exe\",\"size\":2048,\"publishedAt\":\"2026-12-30\"}";
            UpdateInfo mi = UpdateChecker.ParseResponse(manifest, "url");
            Check(mi.VersionText == "1.4.0" && mi.Title == "oranotes 1.4" && mi.Notes == "清单说明" && mi.PageUrl == "https://example.com/release" && mi.DownloadUrl == "https://example.com/setup.exe" && mi.DownloadSize == 2048 && mi.PublishedAt == "2026-12-30", "parse simple manifest json");
            UpdateInfo mi2 = UpdateChecker.ParseResponse("{\"version\":\"1.2.1\"}", "url");
            Check(mi2.Title == "oranotes 1.2.1" && mi2.Notes == "" && mi2.DownloadUrl == "" && mi2.PageUrl == "", "manifest minimal defaults");
            bool threw = false; try { UpdateChecker.ParseResponse("{\"version\":\"nope\"}", "u"); } catch (FormatException) { threw = true; }
            Check(threw, "manifest bad version throws");
            threw = false; try { UpdateChecker.ParseResponse("[]", "u"); } catch (FormatException) { threw = true; }
            Check(threw, "non-object json throws");
            string p = UpdateChecker.DefaultDownloadPath(mi);
            Check(p.EndsWith("oranotes-update\\setup.exe") || p.EndsWith("oranotes-update/setup.exe"), "download path uses url filename in temp dir");
            UpdateInfo noName = new UpdateInfo(); noName.VersionText = "1.3.0"; noName.DownloadUrl = "https://x/dl/app.exe?token=abc";
            Check(UpdateChecker.DefaultDownloadPath(noName).EndsWith("app.exe"), "download path strips query string");
            UpdateInfo badName = new UpdateInfo(); badName.VersionText = "1.3.0"; badName.DownloadUrl = "https://x/dl/weird<>name";
            Check(UpdateChecker.DefaultDownloadPath(badName).EndsWith("oranotes-1.3.0-setup.exe"), "non-exe download falls back to default setup name");
        }

        private static void WriteHttp(NetworkStream ns, int code, string type, byte[] body)
        {
            string reason = code == 200 ? "OK" : (code == 404 ? "Not Found" : "Error");
            string hdr = "HTTP/1.1 " + code + " " + reason + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(hdr);
            ns.Write(hb, 0, hb.Length);
            if (body.Length > 0) ns.Write(body, 0, body.Length);
            ns.Flush();
        }

        private static void TestUpdateNetwork()
        {
            Console.WriteLine("[update-network]");
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            string baseUrl = "http://127.0.0.1:" + port;
            byte[] payload = new byte[64 * 1024];
            new Random(3).NextBytes(payload);
            bool stop = false;
            Thread srv = new Thread(delegate()
            {
                while (!stop)
                {
                    TcpClient c = null;
                    try { c = listener.AcceptTcpClient(); } catch { break; }
                    try
                    {
                        using (c) using (NetworkStream ns = c.GetStream())
                        {
                            c.ReceiveTimeout = 3000;
                            StringBuilder sb = new StringBuilder();
                            byte[] b = new byte[1];
                            while (sb.Length < 4096)
                            {
                                int n = ns.Read(b, 0, 1);
                                if (n <= 0) break;
                                sb.Append((char)b[0]);
                                if (sb.Length >= 4 && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n") break;
                            }
                            string first = sb.ToString().Split('\n')[0];
                            string[] parts = first.Split(' ');
                            string path = parts.Length >= 2 ? parts[1] : "/";
                            if (path == "/manifest.json")
                            {
                                string js = "{\"version\":\"1.5.0\",\"notes\":\"net notes\",\"url\":\"" + baseUrl + "/release\",\"download\":\"" + baseUrl + "/setup.exe\",\"size\":" + payload.Length + "}";
                                WriteHttp(ns, 200, "application/json", Encoding.UTF8.GetBytes(js));
                            }
                            else if (path == "/latest.json")
                            {
                                WriteHttp(ns, 200, "application/json", Encoding.UTF8.GetBytes("{\"version\":\"1.2.0\"}"));
                            }
                            else if (path == "/bad.json")
                            {
                                WriteHttp(ns, 200, "application/json", Encoding.UTF8.GetBytes("not json"));
                            }
                            else if (path == "/empty.json")
                            {
                                WriteHttp(ns, 200, "application/json", new byte[0]);
                            }
                            else if (path == "/setup.exe")
                            {
                                string hdr = "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " + payload.Length + "\r\nConnection: close\r\n\r\n";
                                byte[] hb = Encoding.ASCII.GetBytes(hdr);
                                ns.Write(hb, 0, hb.Length);
                                for (int off = 0; off < payload.Length; off += 8192)
                                {
                                    int n = Math.Min(8192, payload.Length - off);
                                    ns.Write(payload, off, n);
                                    ns.Flush();
                                }
                            }
                            else WriteHttp(ns, 404, "application/json", Encoding.UTF8.GetBytes("{\"error\":\"missing\"}"));
                        }
                    }
                    catch { }
                }
            });
            srv.IsBackground = true;
            srv.Start();
            string dlDir = NewTempDir();
            try
            {
                string err;
                UpdateInfo fi = UpdateChecker.Fetch(baseUrl + "/manifest.json", 3000, out err);
                Check(fi != null && fi.VersionText == "1.5.0" && fi.Notes == "net notes" && fi.DownloadUrl == baseUrl + "/setup.exe" && fi.DownloadSize == payload.Length && UpdateChecker.IsNewer(AppInfo.CurrentVersion, fi.Version), "fetch manifest over http");
                UpdateInfo l1 = UpdateChecker.Fetch(baseUrl + "/latest.json", 3000, out err);
                Check(l1 != null && l1.VersionText == "1.2.0" && !UpdateChecker.IsNewer(AppInfo.CurrentVersion, l1.Version), "fetch latest equals current");
                UpdateInfo f404 = UpdateChecker.Fetch(baseUrl + "/nope.json", 3000, out err);
                Check(f404 == null && err != null && err.Contains("未找到"), "fetch 404 friendly error");
                UpdateInfo fbad = UpdateChecker.Fetch(baseUrl + "/bad.json", 3000, out err);
                Check(fbad == null && err != null && err.Contains("无法识别"), "fetch invalid json error");
                UpdateInfo fempty = UpdateChecker.Fetch(baseUrl + "/empty.json", 3000, out err);
                Check(fempty == null && err != null && err.Contains("无法识别"), "fetch empty body error");
                UpdateInfo fdead = UpdateChecker.Fetch("http://127.0.0.1:1/x.json", 1200, out err);
                Check(fdead == null && !string.IsNullOrEmpty(err), "fetch connection failure error");

                string dest = Path.Combine(dlDir, "setup.exe");
                long lastGot = 0, lastTotal = 0;
                int progressCalls = 0;
                bool ok = UpdateChecker.DownloadInstaller(fi, dest, delegate(long g, long t) { lastGot = g; lastTotal = t; progressCalls++; }, null, out err);
                byte[] got = ok ? File.ReadAllBytes(dest) : new byte[0];
                Check(ok && got.Length == payload.Length && lastGot == payload.Length && lastTotal == payload.Length && progressCalls >= 2, "download installer with progress");
                bool same = got.Length == payload.Length;
                if (same) for (int i = 0; i < payload.Length; i++) { if (got[i] != payload[i]) { same = false; break; } }
                Check(same, "downloaded bytes match");

                bool cancel = false;
                string dest2 = Path.Combine(dlDir, "cancelled.exe");
                bool ok2 = UpdateChecker.DownloadInstaller(fi, dest2, delegate(long g, long t) { if (g > 0) cancel = true; }, delegate { return cancel; }, out err);
                Check(!ok2 && err != null && err.Contains("取消"), "download cancellation stops");
                UpdateInfo missingDl = new UpdateInfo(); missingDl.VersionText = "1.3.0";
                bool ok3 = UpdateChecker.DownloadInstaller(missingDl, Path.Combine(dlDir, "x.exe"), null, null, out err);
                Check(!ok3 && err != null && err.Contains("没有可下载"), "download without url fails");
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("  EXCEPTION  " + ex);
            }
            finally
            {
                stop = true;
                try { listener.Stop(); } catch { }
                try { srv.Join(800); } catch { }
                TryDelete(dlDir);
            }
        }

        private static void TryDelete(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }
    }
}

