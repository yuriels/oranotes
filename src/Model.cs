using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace OraNotes
{
    [DataContract]
    public class Entry
    {
        [DataMember(Name = "id", Order = 0)] public string Id;
        [DataMember(Name = "text", Order = 1)] public string Text;
        [DataMember(Name = "at", Order = 2)] public long At;
        [DataMember(Name = "source", Order = 3, EmitDefaultValue = false)] public string Source;
        [DataMember(Name = "origin", Order = 4, EmitDefaultValue = false)] public string Origin;
    }

    [DataContract]
    public class DataFile
    {
        [DataMember(Name = "version", Order = 0)] public int Version;
        [DataMember(Name = "clips", Order = 1)] public List<Entry> Clips;
        [DataMember(Name = "notes", Order = 2)] public List<Entry> Notes;
    }

    [DataContract]
    public class AppSettings
    {
        public const string ModeTopMost = "topmost";
        public const string ModeDesktop = "desktop";
        public const string ThemeLight = "light";
        public const string ThemeDark = "dark";
        public const string CloseActionTray = "tray";
        public const string CloseActionExit = "exit";
        public const int DefaultW = 384;
        public const int DefaultH = 560;
        public const int MinW = 340;
        public const int MinH = 420;
        public const int MaxW = 760;
        public const int MaxH = 1100;
        public const int DefaultHistoryLimit = 200;

        [DataMember(Name = "mode", Order = 0)] public string Mode;
        [DataMember(Name = "autoStart", Order = 1)] public bool AutoStart;
        [DataMember(Name = "paused", Order = 2)] public bool Paused;
        [DataMember(Name = "noAutoSwitch", Order = 3)] public bool NoAutoSwitch;
        [DataMember(Name = "historyLimit", Order = 4)] public int HistoryLimit;
        [DataMember(Name = "x", Order = 5)] public int X;
        [DataMember(Name = "y", Order = 6)] public int Y;
        [DataMember(Name = "w", Order = 7)] public int W;
        [DataMember(Name = "h", Order = 8)] public int H;
        [DataMember(Name = "hasPos", Order = 9)] public bool HasPos;
        [DataMember(Name = "noLocalSend", Order = 10, EmitDefaultValue = false)] public bool NoLocalSend;
        [DataMember(Name = "noLocalSendAsk", Order = 11, EmitDefaultValue = false)] public bool NoLocalSendAsk;
        [DataMember(Name = "localSendAlias", Order = 12, EmitDefaultValue = false)] public string LocalSendAlias;
        [DataMember(Name = "localSendFingerprint", Order = 13, EmitDefaultValue = false)] public string LocalSendFingerprint;
        [DataMember(Name = "theme", Order = 14, EmitDefaultValue = false)] public string Theme;
        [DataMember(Name = "ballX", Order = 15, EmitDefaultValue = false)] public int BallX;
        [DataMember(Name = "ballY", Order = 16, EmitDefaultValue = false)] public int BallY;
        [DataMember(Name = "ballHasPos", Order = 17, EmitDefaultValue = false)] public bool BallHasPos;
        [DataMember(Name = "updateUrl", Order = 18, EmitDefaultValue = false)] public string UpdateUrl;
        [DataMember(Name = "closeAction", Order = 19, EmitDefaultValue = false)] public string CloseAction;

        public bool AutoSwitch
        {
            get { return !NoAutoSwitch; }
            set { NoAutoSwitch = !value; }
        }

        public bool LocalSendEnabled
        {
            get { return !NoLocalSend; }
            set { NoLocalSend = !value; }
        }

        public bool LocalSendAsk
        {
            get { return !NoLocalSendAsk; }
            set { NoLocalSendAsk = !value; }
        }

        public string EffectiveLocalSendAlias
        {
            get
            {
                string a = LocalSendAlias == null ? "" : LocalSendAlias.Trim();
                if (a.Length == 0) a = Environment.MachineName;
                if (a.Length > 32) a = a.Substring(0, 32).TrimEnd();
                return a;
            }
        }

        /// <summary>实际生效的主题名：light（默认浅色）或 dark（深色）。</summary>
        public string EffectiveTheme
        {
            get { return string.Equals(Theme, ThemeDark, StringComparison.OrdinalIgnoreCase) ? ThemeDark : ThemeLight; }
        }

        /// <summary>点击主窗口关闭按钮时的行为：最小化到托盘（默认）或退出程序。</summary>
        public string EffectiveCloseAction
        {
            get { return string.Equals(CloseAction, CloseActionExit, StringComparison.OrdinalIgnoreCase) ? CloseActionExit : CloseActionTray; }
        }

        public AppSettings Copy()
        {
            AppSettings c = new AppSettings();
            c.Mode = Mode; c.AutoStart = AutoStart; c.Paused = Paused; c.NoAutoSwitch = NoAutoSwitch;
            c.HistoryLimit = HistoryLimit; c.X = X; c.Y = Y; c.W = W; c.H = H; c.HasPos = HasPos;
            c.NoLocalSend = NoLocalSend; c.NoLocalSendAsk = NoLocalSendAsk;
            c.LocalSendAlias = LocalSendAlias; c.LocalSendFingerprint = LocalSendFingerprint;
            c.Theme = Theme; c.BallX = BallX; c.BallY = BallY; c.BallHasPos = BallHasPos; c.UpdateUrl = UpdateUrl; c.CloseAction = CloseAction;
            return c;
        }

        public void Normalize()
        {
            if (Mode != ModeDesktop && Mode != ModeTopMost) Mode = ModeTopMost;
            HistoryLimit = NearestLimit(HistoryLimit);
            if (W < MinW || W > MaxW) W = DefaultW;
            if (H < MinH || H > MaxH) H = DefaultH;
            if (LocalSendAlias != null)
            {
                LocalSendAlias = LocalSendAlias.Trim();
                if (LocalSendAlias.Length > 32) LocalSendAlias = LocalSendAlias.Substring(0, 32).TrimEnd();
            }
            if (LocalSendFingerprint != null) LocalSendFingerprint = LocalSendFingerprint.Trim();
            // 只保留 dark；其它值（包括旧版的 sufeng / glass）一律回落为默认浅色
            Theme = string.Equals(Theme, ThemeDark, StringComparison.OrdinalIgnoreCase) ? ThemeDark : null;
            // 只保留 exit；tray 与未知值使用默认值（不写入文件）
            CloseAction = string.Equals(CloseAction, CloseActionExit, StringComparison.OrdinalIgnoreCase) ? CloseActionExit : null;
            if (UpdateUrl != null)
            {
                UpdateUrl = UpdateUrl.Trim();
                if (UpdateUrl.Length > 500) UpdateUrl = UpdateUrl.Substring(0, 500);
                if (UpdateUrl.Length == 0 || !(UpdateUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || UpdateUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                    UpdateUrl = null;
            }
        }

        public static int NearestLimit(int v)
        {
            if (v <= 0) return DefaultHistoryLimit;
            if (v < 75) return 50;
            if (v < 150) return 100;
            if (v < 350) return 200;
            return 500;
        }
    }

    /// <summary>应用元信息与默认更新源。</summary>
    public static class AppInfo
    {
        public const string Version = "1.4.0";
        public const string RepoOwner = "yuriels";
        public const string RepoName = "oranotes";
        public const string DefaultUpdateUrl = "https://api.github.com/repos/yuriels/oranotes/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/yuriels/oranotes/releases";

        public static Version CurrentVersion
        {
            get { return new Version(1, 4, 0, 0); }
        }
    }

    /// <summary>贴边悬浮球的位置计算：吸附到工作区左右边缘并夹紧纵向范围。</summary>
    public static class BallGeometry
    {
        public static void Snap(int x, int y, int size, int waLeft, int waTop, int waWidth, int waHeight, out int sx, out int sy)
        {
            if (size < 1) size = 1;
            int centerX = x + size / 2;
            int leftDist = Math.Abs(centerX - waLeft);
            int rightDist = Math.Abs(waLeft + waWidth - centerX);
            sx = leftDist <= rightDist ? waLeft : waLeft + waWidth - size;
            int minY = waTop;
            int maxY = waTop + waHeight - size;
            if (maxY < minY) maxY = minY;
            if (y < minY) y = minY;
            if (y > maxY) y = maxY;
            sy = y;
        }
    }

    /// <summary>本地数据仓库：剪贴板历史与随记列表，JSON 持久化到 %APPDATA%\Oranotes。</summary>
    public class AppStore
    {
        public const int MaxTextLength = 50000;
        public const int DataVersion = 1;

        public string DataDir { get; private set; }
        public string DataPath { get; private set; }
        public string SettingsPath { get; private set; }
        public DataFile Data { get; private set; }
        public AppSettings Settings { get; private set; }
        public string LastError { get; private set; }

        public AppStore(string dataDir)
        {
            DataDir = dataDir;
            DataPath = Path.Combine(dataDir, "data.json");
            SettingsPath = Path.Combine(dataDir, "settings.json");
            Load();
        }

        public static string DefaultDataDir()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "Oranotes");
        }

        public static long NowMs()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }

        public static string NewId()
        {
            return Guid.NewGuid().ToString("N");
        }

        /// <summary>统一换行、去掉首尾空白与控制字符，并限制长度。</summary>
        public static string NormalizeText(string raw)
        {
            if (raw == null) return "";
            string s = raw.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\0", "");
            s = s.Trim();
            if (s.Length > MaxTextLength) s = s.Substring(0, MaxTextLength).TrimEnd();
            return s;
        }

        // ---------- 载入 / 保存 ----------

        private void Load()
        {
            Data = null;
            Settings = null;
            if (File.Exists(DataPath))
            {
                try
                {
                    Data = Deserialize<DataFile>(File.ReadAllText(DataPath, Encoding.UTF8));
                }
                catch
                {
                    TryBackupCorrupt(DataPath);
                }
            }
            if (Data == null) Data = new DataFile();
            Data.Version = DataVersion;
            if (Data.Clips == null) Data.Clips = new List<Entry>();
            if (Data.Notes == null) Data.Notes = new List<Entry>();
            SanitizeList(Data.Clips);
            SanitizeList(Data.Notes);

            if (File.Exists(SettingsPath))
            {
                try
                {
                    Settings = Deserialize<AppSettings>(File.ReadAllText(SettingsPath, Encoding.UTF8));
                }
                catch
                {
                    TryBackupCorrupt(SettingsPath);
                }
            }
            if (Settings == null) Settings = new AppSettings();
            Settings.Normalize();
            TrimClips();
        }

        private static void SanitizeList(List<Entry> list)
        {
            List<Entry> keep = new List<Entry>();
            for (int i = 0; i < list.Count; i++)
            {
                Entry e = list[i];
                if (e == null || e.Text == null) continue;
                e.Text = NormalizeText(e.Text);
                if (e.Text.Length == 0) continue;
                if (string.IsNullOrEmpty(e.Id)) e.Id = NewId();
                if (e.Source == null) e.Source = "";
                if (e.Origin == null) e.Origin = "";
                keep.Add(e);
            }
            // 时间倒序（稳定：相同时保持原顺序）
            for (int i = 1; i < keep.Count; i++)
            {
                Entry cur = keep[i];
                int j = i - 1;
                while (j >= 0 && keep[j].At < cur.At) { keep[j + 1] = keep[j]; j--; }
                keep[j + 1] = cur;
            }
            list.Clear();
            list.AddRange(keep);
        }

        private static void TryBackupCorrupt(string path)
        {
            try
            {
                string bak = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".json";
                File.Copy(path, bak, true);
            }
            catch { }
        }

        public bool SaveData()
        {
            return WriteAtomic(DataPath, Serialize(Data));
        }

        private List<Entry> undoEntries;
        private bool undoClips;
        public bool CanUndo { get { return undoEntries != null && undoEntries.Count > 0; } }

        public bool SaveNewNote(string text, string origin, long at, out Entry entry, out bool isNew)
        {
            DataFile before = Deserialize<DataFile>(Serialize(Data));
            entry = AddNote(text, origin, at, out isNew);
            if (entry == null) return false;
            if (SaveData()) return true;
            Data = before;
            entry = null;
            return false;
        }

        // One undo slot per session. Capture only the removed entries; later additions survive undo.
        public bool RemoveAndSave(bool clips, string id)
        {
            List<Entry> list = clips ? Data.Clips : Data.Notes;
            List<Entry> before = new List<Entry>(list);
            List<Entry> removed = list.FindAll(delegate(Entry e) { return id == null || e.Id == id; });
            if (removed.Count == 0) return false;
            list.RemoveAll(delegate(Entry e) { return id == null || e.Id == id; });
            if (!SaveData()) { list.Clear(); list.AddRange(before); return false; }
            undoEntries = removed; undoClips = clips;
            return true;
        }

        public bool UndoRemoval()
        {
            if (!CanUndo) return false;
            List<Entry> list = undoClips ? Data.Clips : Data.Notes;
            List<Entry> before = new List<Entry>(list);
            foreach (Entry e in undoEntries)
                if (!list.Exists(delegate(Entry n) { return n.Id == e.Id || n.Text == e.Text; })) list.Add(e);
            list.Sort(delegate(Entry a, Entry b) { return b.At.CompareTo(a.At); });
            if (undoClips) TrimClips();
            if (!SaveData()) { list.Clear(); list.AddRange(before); return false; }
            undoEntries = null;
            return true;
        }

        public bool SaveSettings()
        {
            return WriteAtomic(SettingsPath, Serialize(Settings));
        }

        private bool WriteAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(DataDir);
                File.WriteAllText(tmp, content, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Replace(tmp, path, null);
                }
                else
                {
                    File.Move(tmp, path);
                }
                LastError = null;
                return true;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                LastError = ex.Message;
                return false;
            }
        }

        private static string Serialize<T>(T obj)
        {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(T));
            using (MemoryStream ms = new MemoryStream())
            {
                ser.WriteObject(ms, obj);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static T Deserialize<T>(string json) where T : class
        {
            DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(T));
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                return ser.ReadObject(ms) as T;
            }
        }

        // ---------- 剪贴板历史 ----------

        /// <summary>
        /// 收录一条剪贴板文本。与已有条目重复时不会新增，而是把原条移到最前并刷新时间。
        /// </summary>
        public Entry AddClip(string rawText, string source, long nowMs, out bool isNew)
        {
            isNew = false;
            string text = NormalizeText(rawText);
            if (text.Length == 0) return null;
            source = CleanSource(source);

            Entry existing = null;
            for (int i = 0; i < Data.Clips.Count; i++)
            {
                if (string.Equals(Data.Clips[i].Text, text, StringComparison.Ordinal))
                {
                    existing = Data.Clips[i];
                    break;
                }
            }
            if (existing != null)
            {
                Data.Clips.Remove(existing);
                existing.At = nowMs;
                if (source.Length > 0) existing.Source = source;
                if (string.IsNullOrEmpty(existing.Origin)) existing.Origin = "clip";
                Data.Clips.Insert(0, existing);
                TrimClips();
                return existing;
            }

            Entry e = new Entry();
            e.Id = NewId();
            e.Text = text;
            e.At = nowMs;
            e.Source = source;
            e.Origin = "clip";
            Data.Clips.Insert(0, e);
            TrimClips();
            isNew = true;
            return e;
        }

        private static string CleanSource(string source)
        {
            if (source == null) return "";
            string s = source.Trim();
            if (s.Length > 28) s = s.Substring(0, 28);
            return s;
        }

        public bool DeleteClip(string id)
        {
            for (int i = 0; i < Data.Clips.Count; i++)
            {
                if (Data.Clips[i].Id == id) { Data.Clips.RemoveAt(i); return true; }
            }
            return false;
        }

        public void ClearClips()
        {
            Data.Clips.Clear();
        }

        public void TrimClips()
        {
            int limit = Settings != null ? AppSettings.NearestLimit(Settings.HistoryLimit) : AppSettings.DefaultHistoryLimit;
            while (Data.Clips.Count > limit) Data.Clips.RemoveAt(Data.Clips.Count - 1);
        }

        public Entry FindClip(string id)
        {
            for (int i = 0; i < Data.Clips.Count; i++) if (Data.Clips[i].Id == id) return Data.Clips[i];
            return null;
        }

        // ---------- 随记 ----------

        /// <summary>
        /// 新增一条随记；若相同内容已存在，则把原条移到最前并返回它。
        /// </summary>
        public Entry AddNote(string rawText, string origin, long nowMs, out bool isNew)
        {
            isNew = false;
            string text = NormalizeText(rawText);
            if (text.Length == 0) return null;

            Entry existing = null;
            for (int i = 0; i < Data.Notes.Count; i++)
            {
                if (string.Equals(Data.Notes[i].Text, text, StringComparison.Ordinal))
                {
                    existing = Data.Notes[i];
                    break;
                }
            }
            if (existing != null)
            {
                Data.Notes.Remove(existing);
                existing.At = nowMs;
                if (string.IsNullOrEmpty(existing.Origin) && !string.IsNullOrEmpty(origin)) existing.Origin = origin;
                Data.Notes.Insert(0, existing);
                return existing;
            }

            Entry e = new Entry();
            e.Id = NewId();
            e.Text = text;
            e.At = nowMs;
            e.Source = "";
            e.Origin = string.IsNullOrEmpty(origin) ? "manual" : origin;
            Data.Notes.Insert(0, e);
            isNew = true;
            return e;
        }

        public Entry PromoteClipToNote(Entry clip, long nowMs, out bool isNew)
        {
            if (clip == null) { isNew = false; return null; }
            return AddNote(clip.Text, "clip", nowMs, out isNew);
        }

        public bool UpdateNote(string id, string rawText, long nowMs)
        {
            string text = NormalizeText(rawText);
            if (text.Length == 0) return false;
            Entry e = FindNote(id);
            if (e == null) return false;
            e.Text = text;
            e.At = nowMs;
            Data.Notes.Remove(e);
            Data.Notes.Insert(0, e);
            return true;
        }

        public bool DeleteNote(string id)
        {
            for (int i = 0; i < Data.Notes.Count; i++)
            {
                if (Data.Notes[i].Id == id) { Data.Notes.RemoveAt(i); return true; }
            }
            return false;
        }

        public void ClearNotes()
        {
            Data.Notes.Clear();
        }

        public Entry FindNote(string id)
        {
            for (int i = 0; i < Data.Notes.Count; i++) if (Data.Notes[i].Id == id) return Data.Notes[i];
            return null;
        }

        /// <summary>应用新设置：规范化、裁剪历史并落盘。</summary>
        public void ApplySettings(AppSettings next)
        {
            next.Normalize();
            Settings = next;
            TrimClips();
            SaveSettings();
            SaveData();
        }
    }
}
