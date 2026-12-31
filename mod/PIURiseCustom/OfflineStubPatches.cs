using System;
using System.IO;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader.Utils;

namespace PIURiseCustom
{
    /// <summary>
    /// 오프라인 서버 스텁 + 선택적 온라인 응답 캡처.
    /// OfflineMode=true일 때 모든 게임 서버 통신을 로컬에서 차단하고 안전한 스텁 응답을 반환한다.
    /// v0.3.9부터 Steam 초기화(SteamManager.InitManager/CheckUseSteam/GetIsUseSteam)와 DLC 소유 확인(CheckAllDLCStatus/IsDLCInstalled)도
    /// 오프라인 모드에서는 로컬로 처리한다(Steam 클라이언트·서버가 없어도 부팅되게 하는 보존 목적). OfflineMode=0이면 전부 원본 그대로다.
    /// </summary>
    internal static partial class OfflineStubPatches
    {
        private static bool IsOffline => SaveCustomConfig.OfflineMode;
        private static readonly object _captureLock = new();
        private static bool _captureDirReady;

        private static void AppendCapture(string kind, string cmd, string req, string res)
        {
            try
            {
                string root = MelonEnvironment.GameRootDirectory;
                if (string.IsNullOrEmpty(root))
                    return;
                string path = Path.Combine(root, "MelonLoader", "net_capture.jsonl");
                // 메인 스레드에서 타임스탬프와 JSON 문자열만 만들고 파일 I/O는 스레드 풀로 넘겨 프레임 끊김을 막는다
                int cap = 128 + (req?.Length ?? 0) + (res?.Length ?? 0);
                var sb = new System.Text.StringBuilder(cap);
                sb.Append("{\"ts\":"); AppendJsonString(sb, DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
                sb.Append(",\"kind\":"); AppendJsonString(sb, kind);
                sb.Append(",\"cmd\":"); AppendJsonString(sb, cmd);
                sb.Append(",\"req\":"); AppendJsonString(sb, req);
                sb.Append(",\"res\":"); AppendJsonString(sb, res);
                sb.AppendLine("}");
                string line = sb.ToString();

                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        lock (_captureLock)
                        {
                            if (!_captureDirReady)
                            {
                                string dir = Path.GetDirectoryName(path);
                                if (!string.IsNullOrEmpty(dir))
                                    Directory.CreateDirectory(dir);
                                _captureDirReady = true;
                            }
                            File.AppendAllText(path, line, Util.Utf8NoBom);
                        }
                    }
                    catch (Exception ex)
                    {
                        Mod.Log?.Warning($"[NetCapture] 기록 실패: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[NetCapture] 캡처 준비 실패: {ex.Message}");
            }
        }

        private static void AppendJsonString(System.Text.StringBuilder sb, string s)
        {
            if (s == null) { sb.Append("null"); return; }
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        /// <summary>
        /// 오프라인에서는 로그인 응답(JWT의 dlc 목록)이 없어 `PlayerData.Instance.DLCEntrys`(@0x80)가 null로 남는다.
        /// 멀티 방 생성 창(MultiStageCreateRoomPopup.SetSongInit)이 이 배열을 순회하다 NullReferenceException으로 죽고,
        /// 그 예외로 호출한 DoCreateRoom이 중단되어 창의 키 등록(SetKeyAction)이 빠져 ESC/ENTER가 먹통이 된다(2026-11-23 실기).
        /// → null이면 빈 배열(= DLC 없음)로 채운다. 여러 지점에서 불러도 안전(이미 있으면 아무것도 안 함).
        /// </summary>
        internal static void EnsureOfflineDlcEntries(string where)
        {
            try
            {
                if (!IsOffline)
                    return;

                var pd = PlayerData.Instance;
                if (pd != null && pd.DLCEntrys == null)
                {
                    pd.DLCEntrys = new Il2CppReferenceArray<DLCEntry>(0);
                    Mod.Log?.Msg($"[OfflineStub] PlayerData.DLCEntrys가 null이라 빈 배열로 채움 ({where})");
                }
            }
            catch (Exception ex)
            {
                Mod.Log?.Warning($"[OfflineStub] DLCEntrys 보강 실패({where}): {ex.Message}");
            }
        }

        private static string BuildStubResponse(NetCommand cmd)
        {
            switch (cmd)
            {
                case NetCommand.checkTicketAndAuth:
                    return "{\"dlc\":[],\"token\":\"offline_local_jwt\"}";

                case NetCommand.getMaintenanceSchedule:
                    return "{\"shutdownTime\":\"\",\"resumptionTime\":\"\",\"alramTime\":\"\"}";

                case NetCommand.getGameStartTime:
                    return DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);

                case NetCommand.heartbeat:
                    return "{\"ok\":true}";

                case NetCommand.getPlayerInven:
                case NetCommand.getPlayerInfos:
                case NetCommand.getRank:
                case NetCommand.getBattleLeaders:
                case NetCommand.getUseSeasonPointList:
                case NetCommand.getDivisionChallengeLog:
                case NetCommand.getPlayerWorldMaxMissionList:
                case NetCommand.getDailyQuest:
                    return "[]";

                // 1.7.0 State_000_Loading+<>c.<loadCallback>b__2_8: JObject.Parse 후 (bool)jo["ok"]·(JArray)jo["stages"] 순회
                case NetCommand.getSkillUpBossSongs:
                    return "{\"ok\":true,\"stages\":[]}";

                case NetCommand.getHighlightOwnList:
                case NetCommand.getHighlightClearList:
                case NetCommand.getPlayerEquips:
                case NetCommand.getSeasonPassInfo:
                case NetCommand.getDivisionInfo:
                case NetCommand.getMyLeaderBoard:
                case NetCommand.getMyBattleScore:
                case NetCommand.getPlayerWorldMaxMCoin:
                    return "{}";

                case NetCommand.getHighlightCurrency:
                    return "{\"GreenH\":0,\"PurpleH\":0,\"greenH\":0,\"purpleH\":0,\"green\":0,\"purple\":0,\"currency\":0}";

                // 기록/로그 전송 및 온라인 전용 액션 계열은 전부 로컬 no-op
                case NetCommand.setRankResult:
                case NetCommand.playLog:
                case NetCommand.setPlayerInfo:
                case NetCommand.setPlayerEquip:
                case NetCommand.addPlayerInven:
                case NetCommand.setDivisionInfo:
                case NetCommand.setUseSeasonPoint:
                case NetCommand.setSeasonPassInfo:
                case NetCommand.setBattlePointInfo:
                case NetCommand.setWorldMaxMissionTry:
                case NetCommand.setWorldMaxMissionClear:
                case NetCommand.setHighlightClear:
                case NetCommand.setBossClear:
                case NetCommand.updateDailyQuestProgress:
                case NetCommand.claimDailyQuestReward:
                case NetCommand.trialDlcPlay:
                case NetCommand.trialWorldMaxPlay:
                case NetCommand.buyHighlight:
                case NetCommand.tryampassConnect:
                    return "{}";

                // 1.7.0+에서 추가된 명령 등 기준 빌드(1.6.0) interop 열거형에 없는 명령은 이름으로 매칭해
                // 1.6.0과 1.7.0 양쪽에서 단일 DLL로 동작하게 한다.
                default:
                    switch (Enum.GetName(typeof(NetCommand), cmd))
                    {
                        // 1.7.0 State_000_Loading+<>c.<loadCallback>b__2_9: JObject.Parse 후 (bool)jo["ok"]·(JArray)jo["steps"] 순회
                        case "getSkillUpStepOwn":
                            return "{\"ok\":true,\"steps\":[]}";
                        case "buySkillUpShopItem":
                            return "{\"ok\":true}";
                    }
                    // 아직 실제 응답 형식을 모르는 명령: 빈 객체로 응답하되 처음 한 번만 경고해 다음 실기에서 눈에 띄게 한다
                    NoteUnmodeled(cmd);
                    return "{}";
            }
        }

        private static bool IsResultSubmission(NetCommand cmd)
        {
            switch (cmd)
            {
                case NetCommand.setRankResult:
                case NetCommand.playLog:
                case NetCommand.setHighlightClear:
                case NetCommand.setBossClear:
                case NetCommand.setWorldMaxMissionTry:
                case NetCommand.setWorldMaxMissionClear:
                case NetCommand.setBattlePointInfo:
                case NetCommand.setDivisionInfo:
                case NetCommand.updateDailyQuestProgress:
                case NetCommand.setPlayerInfo:
                case NetCommand.setSeasonPassInfo:
                case NetCommand.addPlayerInven:
                case NetCommand.claimDailyQuestReward:
                case NetCommand.setUseSeasonPoint:
                    return true;
                // 결과·기록이 아닌 것으로 확인된 쓰기 명령(장비·스킨 설정 저장)은 그대로 보낸다
                case NetCommand.setPlayerEquip:
                    return false;
                default:
                    return IsUnknownWriteCommand(cmd);
            }
        }

        // 업데이트 내성(v0.3.34): 게임 업데이트로 새 기록 전송 명령(예: setXxxResult)이 생기면 위 14종 목록에 없어 [OnlineGuard]를 지나쳤다.
        // 목록에 없는 명령도 이름이 쓰기 동사(set/add/update/claim/submit/save/post)로 시작하면 결과 전송으로 보고, 커스텀 곡·AutoPlay·AllPerfect일 때만 보류한다.
        // 공식 곡 일반 플레이에는 영향이 없다(ShouldWithholdResult가 false). 처음 만난 명령은 한 번 경고해 목록 갱신이 필요함을 알린다.
        private static readonly string[] WriteVerbPrefixes = { "set", "add", "update", "claim", "submit", "save", "post", "upload", "record", "report", "send", "log", "delete", "remove" };
        private static readonly System.Collections.Generic.Dictionary<NetCommand, bool> _unknownWriteCache = new();

        private static bool IsUnknownWriteCommand(NetCommand cmd)
        {
            lock (_unknownWriteCache)
            {
                if (_unknownWriteCache.TryGetValue(cmd, out bool cached))
                    return cached;
                string name = Enum.GetName(typeof(NetCommand), cmd);
                bool write = false;
                if (!string.IsNullOrEmpty(name))
                {
                    foreach (string verb in WriteVerbPrefixes)
                    {
                        if (name.StartsWith(verb, StringComparison.OrdinalIgnoreCase))
                        {
                            write = true;
                            break;
                        }
                    }
                }
                if (_unknownWriteCache.Count < MaxSeenEntries)
                    _unknownWriteCache[cmd] = write;
                if (write)
                    Mod.Log?.Warning($"[OnlineGuard] 목록에 없는 쓰기 명령 {name}을(를) 결과 전송으로 간주합니다(커스텀 곡·AutoPlay·AllPerfect일 때만 보류) — 게임 업데이트로 생긴 명령이면 docs/hooks.md §5-6 목록 점검");
                return write;
            }
        }

        private static bool ShouldWithholdResult(out string why)
        {
            why = null;
            try
            {
                if (Util.IsCurrentSongCustom()) why = "커스텀 곡";
                else if (SaveCustomConfig.AutoPlay) why = "AutoPlay";
                else if (SaveCustomConfig.AllPerfect) why = "AllPerfect";
            }
            catch { why = "판정 실패(안전하게 보류)"; }
            return why != null;
        }

        private const int MaxSeenEntries = 512;
        private static readonly System.Collections.Generic.HashSet<NetCommand> _unmodeledSeen = new();
        private static readonly System.Collections.Generic.HashSet<NetCommand> _sendSeen = new();
        private static readonly System.Collections.Generic.HashSet<(NetCommand, string)> _onlineGuardSeen = new();

        private static bool FirstSeen(NetCommand cmd)
        {
            lock (_sendSeen)
            {
                if (_sendSeen.Count >= MaxSeenEntries && !_sendSeen.Contains(cmd))
                    return false;
                return _sendSeen.Add(cmd);
            }
        }

        private static bool FirstOnlineGuardSeen(NetCommand cmd, string why)
        {
            var key = (cmd, why ?? "");
            lock (_onlineGuardSeen)
            {
                if (_onlineGuardSeen.Count >= MaxSeenEntries && !_onlineGuardSeen.Contains(key))
                    return false;
                return _onlineGuardSeen.Add(key);
            }
        }

        private static void NoteUnmodeled(NetCommand cmd)
        {
            bool first;
            lock (_unmodeledSeen)
            {
                first = _unmodeledSeen.Count < MaxSeenEntries && _unmodeledSeen.Add(cmd);
            }
            if (first)
                Mod.Log?.Warning($"[OfflineStub] 응답 형식 미확인 명령 {cmd} → 빈 객체 {{}} 반환 (이 명령 직후 화면이 이상하면 응답 캡처 필요)");
        }

        // 오프라인 관문 Prefix에서 게임 콜백을 대신 부를 때: 콜백 예외가 Prefix 밖으로 새면 Il2CppInterop 트램펄린이 삼키고
        // 원본 실행 여부가 기본값으로 떨어져(원본이 서버로 나갈 수 있음) 로그도 남지 않는다 → 여기서 잡아 기록하고 Prefix는 계속 false를 돌려준다.
        private static void InvokeGuarded(Il2CppSystem.Action callback, string where)
        {
            try { callback?.Invoke(); }
            catch (Exception ex) { Mod.Log?.Warning($"[OfflineStub] {where} 콜백 처리 중 예외(무시): {ex.Message}"); }
        }

        // 통신 관문(Send/SendAuth) Prefix 본문에서 예상 못 한 예외가 나면(스텁 응답 조립·로그·캡처 래핑 등) 결과를 명시적으로 정한다(v0.3.43).
        // 예외를 그대로 흘리면 원본 실행 여부가 Il2CppInterop 트램펄린의 기본 처리에 맡겨져, 오프라인인데 실제 서버로 나가거나
        // 콜백이 영영 불리지 않아 화면이 멈출 수 있다. 오프라인: 차단하고 빈 객체로 콜백(fail-closed). 온라인: 원본 그대로 진행.
        private static bool _gateFailLogged;

        private static bool GateFailed(string where, Exception ex, Il2CppSystem.Action<string> callback)
        {
            bool offline = true;
            try { offline = IsOffline; } catch { }
            if (!_gateFailLogged)
            {
                _gateFailLogged = true;
                try
                {
                    Mod.Log?.Error($"[OfflineStub] {where} 관문 처리 중 예외 → {(offline ? "오프라인: 전송 차단·빈 응답" : "온라인: 원본 진행")} " +
                                  $"(이후 같은 경고 생략): {ex.GetType().Name}: {ex.Message}");
                }
                catch { }
            }
            if (!offline)
                return true;
            try { callback?.Invoke("{}"); } catch { }
            return false;
        }
    }
}
