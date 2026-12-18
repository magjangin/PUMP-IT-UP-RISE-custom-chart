using System;
using System.IO;
using HarmonyLib;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader.Utils;

namespace PIURiseCustom
{
    internal static partial class OfflineStubPatches
    {
        // 0-1. 부팅 관문: SteamManager.InitManager(Action callback)
        // 오프라인 모드일 때 IsUseSteam을 false로 설정하여
        // SteamAPI_RestartAppIfNecessary(Application.Quit) 및 Steamworks.SteamClient.Init을 원천 건너뛰고
        // Steam 클라이언트 미실행 상태에서도 정상 부팅되도록 보장한다.
        [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.InitManager))]
        internal static class SteamManager_InitManager_Patch
        {
            private static void Prefix(SteamManager __instance)
            {
                if (!IsOffline || __instance == null)
                    return;

                try
                {
                    __instance.IsUseSteam = false;
                    Mod.Log?.Msg("[OfflineStub] SteamManager.InitManager: IsUseSteam = false 설정 (Steam 재시작/인증 의존성 원천 우회)");
                }
                catch (Exception ex)
                {
                    Mod.Log?.Error($"[OfflineStub] InitManager Prefix 예외: {ex}");
                }
            }
        }

        // 0-2. 스팀 사용 여부 질의 우회
        [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.CheckUseSteam))]
        internal static class SteamManager_CheckUseSteam_Patch
        {
            private static bool Prefix(ref bool __result)
            {
                if (!IsOffline)
                    return true;
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.GetIsUseSteam))]
        internal static class SteamManager_GetIsUseSteam_Patch
        {
            private static bool Prefix(ref bool __result)
            {
                if (!IsOffline)
                    return true;
                __result = false;
                return false;
            }
        }

        // 0-3. DLC 소유 목록 (Steamworks API 없이 로컬로 정한다)
        //    오프라인 모드는 IsUseSteam=false라 Steam이 초기화되지 않으므로 원본(Steamworks 조회)을 부르지 않는다.
        //    config.txt UnlockAllDlc=1이면 공식 DLC 11개를 소유 목록에 넣고, 0(기본)이면 빈 목록 = DLC 없음으로 처리한다(v0.3.13).
        [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.CheckAllDLCStatus))]
        internal static class SteamManager_CheckAllDLCStatus_Patch
        {
            private static readonly uint[] _allDlcs = {
                5344930, 3932570, 4445930, 4448630, 4448870,
                4528900, 4744660, 4859200, 4859210, 5344920, 4446060
            };

            private static bool Prefix(SteamManager __instance)
            {
                if (!IsOffline || __instance == null)
                    return true;

                try
                {
                    var list = new Il2CppSystem.Collections.Generic.List<uint>(SaveCustomConfig.UnlockAllDlc ? _allDlcs.Length : 0);
                    if (SaveCustomConfig.UnlockAllDlc)
                    {
                        foreach (var id in _allDlcs)
                            list.Add(id);
                    }
                    __instance.dlcOwnedList = list;
                    Mod.Log?.Msg(SaveCustomConfig.UnlockAllDlc
                        ? $"[OfflineStub] SteamManager.CheckAllDLCStatus 가로챔: 공식 DLC {_allDlcs.Length}개 소유 처리 (UnlockAllDlc=1)"
                        : "[OfflineStub] SteamManager.CheckAllDLCStatus 가로챔: DLC 없음으로 처리 (UnlockAllDlc=0)");
                }
                catch (Exception ex)
                {
                    Mod.Log?.Error($"[OfflineStub] CheckAllDLCStatus 예외: {ex}");
                }
                return false;
            }
        }

        // 0-4. DLC 설치/소유 질의: 오프라인에서는 Steam이 없으므로 원본 대신 UnlockAllDlc 값을 돌려준다
        [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.IsDLCInstalled))]
        internal static class SteamManager_IsDLCInstalled_Patch
        {
            private static bool Prefix(uint appID, ref bool __result)
            {
                if (!IsOffline)
                    return true;
                __result = SaveCustomConfig.UnlockAllDlc;
                return false;
            }
        }

        // 1. 부팅 관문: SteamManager.CheckTicket(Action callback)
        [HarmonyPatch(typeof(SteamManager), nameof(SteamManager.CheckTicket))]
        internal static class SteamManager_CheckTicket_Patch
        {
            private static bool Prefix(Il2CppSystem.Action callback, ref Il2CppSystem.Threading.Tasks.Task __result)
            {
                if (!IsOffline)
                    return true;

                try
                {
                    Mod.Log?.Msg("[OfflineStub] SteamManager.CheckTicket 가로챔 → 로컬 오프라인 JWT 주입");
                    var nm = NetworkManager.Instance;
                    if (nm != null)
                    {
                        var fakeJwt = new JWT
                        {
                            dlc = new Il2CppReferenceArray<DLCEntry>(0),
                            token = "offline_local_jwt"
                        };
                        nm._token = fakeJwt;
                    }

                    // 콜백 예외가 나도 DLC 목록 보강은 해야 한다(v0.3.14). 예전엔 바깥 catch로 떨어져 DLCEntrys가 null로 남았다
                    // (멀티 방 생성 창 ESC/ENTER 먹통의 원인, docs/handover/dead-ends.md). 다른 진입점(InitMultiCon 등)에서도 다시 보강한다.
                    InvokeGuarded(callback, "CheckTicket");
                    EnsureOfflineDlcEntries("CheckTicket");
                }
                catch (Exception ex)
                {
                    Mod.Log?.Error($"[OfflineStub] CheckTicket 스텁 오류: {ex}");
                }

                try
                {
                    __result = Il2CppSystem.Threading.Tasks.Task.CompletedTask;
                }
                catch (Exception ex)
                {
                    Mod.Log?.Warning($"[OfflineStub] Task.CompletedTask 반환 실패(무시): {ex.Message}");
                }
                return false;
            }
        }

        // 2. 주기적 JWT 갱신 코루틴 차단
        [HarmonyPatch(typeof(NetworkManager), nameof(NetworkManager.StartJwtCoroutine))]
        internal static class NetworkManager_StartJwtCoroutine_Patch
        {
            private static bool Prefix()
            {
                if (!IsOffline)
                    return true;
                Mod.Log?.Msg("[OfflineStub] StartJwtCoroutine 차단");
                return false;
            }
        }

        // 3. 주기적 하트비트 코루틴 차단
        [HarmonyPatch(typeof(NetworkManager), nameof(NetworkManager.SendHeartBeatRoutine))]
        internal static class NetworkManager_SendHeartBeatRoutine_Patch
        {
            private static bool Prefix(ref Il2CppSystem.Collections.IEnumerator __result)
            {
                if (!IsOffline)
                    return true;
                __result = null;
                return false;
            }
        }

        // 4. 인증 요청 차단 / 캡처
        [HarmonyPatch(typeof(NetworkManager), nameof(NetworkManager.SendAuth))]
        internal static class NetworkManager_SendAuth_Patch
        {
            private static bool Prefix(string content, ref Il2CppSystem.Action<string> callback)
            {
                try { return PrefixCore(content, ref callback); }
                catch (Exception ex) { return GateFailed("SendAuth", ex, callback); }
            }

            private static bool PrefixCore(string content, ref Il2CppSystem.Action<string> callback)
            {
                if (IsOffline)
                {
                    string stub = BuildStubResponse(NetCommand.checkTicketAndAuth);
                    Mod.Log?.Msg($"[OfflineStub] SendAuth 차단 → {stub}");
                    try { callback?.Invoke(stub); }
                    catch (Exception ex) { Mod.Log?.Warning($"[OfflineStub] SendAuth 콜백 처리 중 예외(무시): {ex.Message}"); }
                    return false;
                }

                if (ModConfig.CaptureOnlineResponses?.Value == true && callback != null)
                {
                    var orig = callback;
                    callback = new Action<string>(res =>
                    {
                        AppendCapture("SendAuth", "checkTicketAndAuth", content, res);
                        orig?.Invoke(res);
                    });
                }

                return true;
            }
        }

        // 5. 일반 REST 명령 핵심 진입점: NetworkManager.Send (private — GetGameStartTime/GetMaintenanceSchedule 등이 직접 호출)
        [HarmonyPatch(typeof(NetworkManager), nameof(NetworkManager.Send))]
        internal static class NetworkManager_Send_Patch
        {
            private static bool Prefix(NetCommand command, string content, ref Il2CppSystem.Action<string> callback)
            {
                try { return PrefixCore(command, content, ref callback); }
                catch (Exception ex) { return GateFailed("Send", ex, callback); }
            }

            private static bool PrefixCore(NetCommand command, string content, ref Il2CppSystem.Action<string> callback)
            {
                if (IsOffline)
                {
                    string stub = BuildStubResponse(command);
                    // 같은 명령이 씬 전환마다 반복되므로 명령별 첫 1회만 Msg로 남긴다(v0.3.3, 로그 소음 감소)
                    if (FirstSeen(command))
                        Mod.Log?.Msg($"[OfflineStub] Send({command}) 차단 → {stub} (이후 같은 명령은 기록 생략)");
                    try
                    {
                        callback?.Invoke(stub);
                    }
                    catch (Exception ex)
                    {
                        if (command != NetCommand.getHighlightCurrency)
                            Mod.Log?.Warning($"[OfflineStub] Send({command}) 콜백 처리 중 예외(무시): {ex.Message}");
                    }
                    return false;
                }

                // 온라인 모드여도 커스텀 곡·오토플레이·올퍼펙트 플레이의 결과/기록 전송은 서버로 보내지 않는다.
                // (커스텀 곡은 템플릿 공식 곡을 거쳐 시작하므로 결과가 공식 곡 기록이나 랭킹에 섞일 수 있다)
                if (IsResultSubmission(command) && ShouldWithholdResult(out string why))
                {
                    if (FirstOnlineGuardSeen(command, why))
                        Mod.Log?.Warning($"[OnlineGuard] Send({command}) 서버 전송 보류({why}) → 로컬 {{}} 응답");
                    try { callback?.Invoke("{}"); }
                    catch (Exception ex) { Mod.Log?.Warning($"[OnlineGuard] Send({command}) 콜백 처리 중 예외(무시): {ex.Message}"); }
                    return false;
                }

                if (ModConfig.CaptureOnlineResponses?.Value == true && callback != null)
                {
                    var orig = callback;
                    string cmdName = command.ToString();
                    callback = new Action<string>(res =>
                    {
                        AppendCapture("Send", cmdName, content, res);
                        orig?.Invoke(res);
                    });
                }

                return true;
            }
        }

        // 6. 점검/타이틀 체크 및 네트워크 오류 팝업 우회 (오프라인 모드 전용)
        [HarmonyPatch(typeof(MaintenanceManager), nameof(MaintenanceManager.TitleCheck))]
        internal static class MaintenanceManager_TitleCheck_Patch
        {
            private static bool Prefix(Il2CppSystem.Action callback)
            {
                if (!IsOffline)
                    return true;

                Mod.Log?.Msg("[OfflineStub] MaintenanceManager.TitleCheck 우회 → callback 실행");
                InvokeGuarded(callback, "TitleCheck");
                return false;
            }
        }

        [HarmonyPatch(typeof(MaintenanceManager), nameof(MaintenanceManager.MaintenanceCheck))]
        internal static class MaintenanceManager_MaintenanceCheck_Patch
        {
            private static bool Prefix(Il2CppSystem.Action callback)
            {
                if (!IsOffline)
                    return true;

                Mod.Log?.Msg("[OfflineStub] MaintenanceManager.MaintenanceCheck 우회 → callback 실행");
                InvokeGuarded(callback, "MaintenanceCheck");
                return false;
            }
        }

        [HarmonyPatch(typeof(MaintenanceManager), nameof(MaintenanceManager.AlramNetworkError))]
        internal static class MaintenanceManager_AlramNetworkError_Patch
        {
            private static bool Prefix()
            {
                if (!IsOffline)
                    return true;

                Mod.Log?.Warning("[OfflineStub] MaintenanceManager.AlramNetworkError() 호출 차단됨");
                return false;
            }
        }

        // 8. 멀티플레이 WebSocket(ws://riselive.piugame.com:3011) 외부 접속 차단 (v0.3.2)
        //    원본 NetworkManager.InitMultiCon()은 `_mc`가 null이면 MultiplayController를 만들고 Init()·SetHost("ws://riselive…")를 한 뒤,
        //    `_mc`가 연결 상태가 아니면 ConnectAsync로 소켓을 연다(멀티 메뉴 F2에서 불린다).
        //    → 오프라인 모드에서는 원본보다 먼저 `_mc`를 접속 대상 127.0.0.1:1(아무도 듣지 않는 로컬 포트)로 만들어 넣는다.
        //      원본은 `_mc`가 이미 있으니 호스트 설정을 건너뛰고 ConnectAsync를 부르지만, 로컬에서 즉시 거부되어 외부 통신이 0이고
        //      게임이 "접속 실패" 경로(ConnectAsync 안의 catch → OnError 알림)를 스스로 처리한다.
        //    ★ 시도했다가 실패한 것 두 가지:
        //      (1) MultiplayController.ConnectAsync(string, CancellationToken) 직접 후킹 → struct 인자(CancellationToken)를 Il2CppInterop 트램펄린이
        //          박싱하다 il2cpp_value_box에서 AccessViolationException으로 게임이 죽는다(2026-11-23 실기 크래시).
        //      (2) InitMultiCon이 끝나지 않는 Task(Task.Delay(-1))를 돌려주게 막기 → CreateRoom 등이 `await InitMultiCon()`에서 영원히 대기해
        //          방 생성 창의 ESC/ENTER가 먹통이 된다(2026-11-23 실기).
        private const string OfflineMultiHost = "ws://127.0.0.1:1";
        private static bool _multiBlockLogged;

        [HarmonyPatch(typeof(NetworkManager), nameof(NetworkManager.InitMultiCon))]
        internal static class NetworkManager_InitMultiCon_Patch
        {
            private static bool Prefix(NetworkManager __instance, ref Il2CppSystem.Threading.Tasks.Task __result)
            {
                if (!IsOffline || __instance == null)
                    return true;

                try
                {
                    EnsureOfflineDlcEntries("InitMultiCon");

                    if (__instance._mc == null)
                    {
                        var mc = new MultiplayController();
                        mc.Init();
                        mc.SetHost(OfflineMultiHost);
                        __instance._mc = mc;
                    }
                    else
                    {
                        // 온라인 상태에서 이미 생성된 _mc가 남아 있더라도 오프라인 전환 시 외부 서버로 나가지 않게 호스트를 로컬로 덮어쓴다
                        __instance._mc.SetHost(OfflineMultiHost);
                    }

                    if (!_multiBlockLogged)
                    {
                        _multiBlockLogged = true;
                        Mod.Log?.Msg($"[OfflineStub] NetworkManager.InitMultiCon: 멀티 접속 대상을 {OfflineMultiHost}(로컬, 즉시 실패)로 교체 — 외부 서버 접속 안 함");
                    }
                    return true; // 원본 실행: 접속은 로컬에서 거부되고 게임이 접속 실패를 스스로 처리한다
                }
                catch (Exception ex)
                {
                    // `_mc`를 못 만들었는데 원본을 실행하면 실제 서버로 접속하므로, 이 경우에는 접속을 보류 상태로 막는다
                    Mod.Log?.Error($"[OfflineStub] InitMultiCon 로컬 대체 실패 → 접속 보류로 폴백: {ex.Message}");
                    __result = Il2CppSystem.Threading.Tasks.Task.Delay(-1);
                    return false;
                }
            }
        }

        private static bool _playLogGuardWarned;

        // 7. 인게임 시작/종료 시 서버 플레이 로그 전송 차단 (오프라인 모드, 커스텀 곡, 또는 AutoPlay/AllPerfect 활성 시)
        [HarmonyPatch(typeof(Il2CppPIUUtil.CommonUtil), nameof(Il2CppPIUUtil.CommonUtil.SetPlayLogAtServer))]
        internal static class CommonUtil_SetPlayLogAtServer_Patch
        {
            private static bool Prefix(string songID)
            {
                try
                {
                    if (IsOffline)
                    {
                        Mod.Log?.Msg($"[OfflineStub] CommonUtil.SetPlayLogAtServer({songID ?? "(null)"}) 차단");
                        return false;
                    }
                    if (CustomPackManager.IsCatalogSongId(songID) || ShouldWithholdResult(out _))
                    {
                        Mod.Log?.Warning($"[OnlineGuard] CommonUtil.SetPlayLogAtServer({songID ?? "(null)"}) 보류 (커스텀 곡 또는 AutoPlay/AllPerfect)");
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    // 판정 실패 시 안전하게 전송 보류(fail-closed), 최초 1회는 원인 로그를 남겨 업데이트 회귀를 드러낸다
                    if (!_playLogGuardWarned)
                    {
                        _playLogGuardWarned = true;
                        Mod.Log?.Warning($"[OnlineGuard] SetPlayLogAtServer 판정 예외 → 안전하게 전송 보류(이후 생략): {ex.GetType().Name}: {ex.Message}");
                    }
                    return false;
                }
                return true;
            }
        }
    }
}
