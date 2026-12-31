using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PIURiseCustom
{
    internal sealed class CustomPack
    {
        // 선곡 목록 주입용 ID: "990001"부터 SaveCustomKey/song_ids.txt(SongIdRegistry)에 폴더 경로별로 고정 저장된다.
        public string SongId;
        public string FolderPath;
        public string FolderName;
        public string AlbumName;     // 2단 깊이일 때 상위 앨범 폴더명 (없으면 null)

        public string Title;
        public string Artist;
        public string BpmText;
        public int SingleLevel;      // 기본 10 (대표 레벨)
        public int DoubleLevel;      // 더블 차트면 > 0, 아니면 0
        public List<int> SingleLevels = new(); // 다중 싱글 레벨 (예: 5,5,5,5,5)
        public List<int> DoubleLevels = new(); // 다중 더블 레벨 (미지정 시 SingleLevels 폴백)

        public string ChartPath;       // .ucs / .bms / .bme / .bml
        public string BgmPath;         // .ogg / .mp3 / .wav / .flac
        public string PreviewBgmPath;  // music_preview.* 등 (없으면 BgmPath 폴백)
        public string BgaPath;         // .mp4 / .webm
        public string JacketPath;           // cover.png / jacket.png / Thumbnail.png 등
        public string LoadingThumbnailPath; // 해당 폴더의 첫 번째 16:9 비율 이미지 (로딩 씬 썸네일)

        public bool IsOverrideSlot => !string.IsNullOrEmpty(FolderName) && FolderName.Equals("override", StringComparison.OrdinalIgnoreCase);
        public bool HasPlayableMedia => ChartPath != null || BgmPath != null || BgaPath != null || JacketPath != null;
    }

    /// <summary>
    /// 커스텀 곡 ID(990001…)를 곡 폴더별로 기억하는 표 — SaveCustomKey/song_ids.txt (v0.3.6).
    /// 예전엔 스캔할 때마다 경로 사전순으로 990001부터 다시 매겨서, hwa/에 폴더를 끼워 넣거나 지우면 뒤쪽 곡 ID가 전부 밀렸다
    /// (게임의 즐겨찾기 등 곡 ID 기반 로컬 데이터가 다른 곡을 가리킴). 이제 한 번 받은 ID는 폴더가 그대로인 한 바뀌지 않는다.
    /// - 표가 없는 첫 실행은 예전과 똑같이 스캔 순서대로 990001부터 매긴다(기존 설치와 같은 번호 → 호환).
    /// - 새 폴더는 지금까지 쓴 가장 큰 번호 다음을 받는다. 지운 폴더의 번호는 표에 남겨 두고 다시 쓰지 않는다.
    /// - 폴더 이름을 바꾸면 새 곡으로 취급되어 새 번호를 받는다.
    /// - 표를 읽거나 쓰지 못해도 스캔은 계속된다(그 실행에서는 번호가 저장되지 않을 뿐).
    /// </summary>
    internal sealed class SongIdRegistry
    {
        private const int BaseId = 990000;
        private static string FilePath
        {
            get
            {
                string dir = SaveCustomConfig.ConfigDir;
                return string.IsNullOrEmpty(dir) ? string.Empty : Path.Combine(dir, "song_ids.txt");
            }
        }

        private readonly Dictionary<string, int> _byKey = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<int> _usedThisScan = new();
        private int _maxId = BaseId;
        private bool _changed;

        public static string RelativeKey(string root, string dir)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(dir))
                return ".";
            string rel = Path.GetRelativePath(root, dir).Replace(Path.DirectorySeparatorChar, '/');
            return string.IsNullOrEmpty(rel) ? "." : rel;
        }

        public static SongIdRegistry Load()
        {
            var reg = new SongIdRegistry();
            try
            {
                string path = FilePath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return reg;
                foreach (string raw in Util.ReadAllLinesSmart(path))
                {
                    if (raw == null) continue;
                    string line = raw.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    if (!int.TryParse(line.Substring(0, eq).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || id <= BaseId) continue;
                    string key = line.Substring(eq + 1).Trim();
                    if (key.Length == 0 || !reg._byKey.TryAdd(key, id)) continue;
                    if (id > reg._maxId) reg._maxId = id;
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] 곡 ID 표 읽기 실패({FilePath}) — 이번 실행은 새로 매깁니다: {ex.Message}");
            }
            return reg;
        }

        public string GetOrAssign(string key)
        {
            if (string.IsNullOrEmpty(key))
                key = ".";
            // 손으로 고친 표에서 두 폴더가 같은 번호를 가리키면 뒤쪽 폴더에 새 번호를 준다
            if (_byKey.TryGetValue(key, out int id) && _usedThisScan.Add(id))
                return id.ToString(CultureInfo.InvariantCulture);

            id = ++_maxId;
            _byKey[key] = id;
            _usedThisScan.Add(id);
            _changed = true;
            return id.ToString(CultureInfo.InvariantCulture);
        }

        public void SaveIfChanged()
        {
            if (!_changed) return;
            string path = FilePath;
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.AppendLine("# PIURiseCustom 커스텀 곡 ID 표 (자동 생성). 곡 ID=hwa 기준 폴더 경로");
                sb.AppendLine("# 지운 폴더의 번호도 남겨 두어 다시 쓰지 않습니다. 지우면 다음 실행 때 스캔 순서대로 다시 매깁니다.");
                var sortedEntries = new List<KeyValuePair<string, int>>(_byKey);
                sortedEntries.Sort((a, b) => a.Value.CompareTo(b.Value));
                for (int i = 0; i < sortedEntries.Count; i++)
                    sb.Append(sortedEntries[i].Value).Append('=').AppendLine(sortedEntries[i].Key);
                string tmp = path + ".tmp";
                try
                {
                    File.WriteAllText(tmp, sb.ToString(), Util.Utf8NoBom);
                    File.Move(tmp, path, overwrite: true);
                    _changed = false;
                }
                catch
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                    throw;
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[hwa] 곡 ID 표 저장 실패({FilePath}) — 다음 실행 때 번호가 달라질 수 있습니다: {ex.Message}");
            }
        }
    }
}
