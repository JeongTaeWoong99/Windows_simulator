#if UNITY_5_3_OR_NEWER

using System;
using System.Linq;
using MikaProtocol;

namespace MikaNetwork
{
    /// <summary>
    /// 서버가 보낸 응답 패킷을 받는 진입점.
    /// - [PacketHandler] 메서드는 Source Generator가 파라미터 타입 기준으로 자동 등록한다.
    /// - 실제 실행은 NetworkMessageQueue를 거쳐 Unity 메인 스레드에서 이뤄지므로
    ///   여기서 이벤트 발행·UI 갱신을 그대로 해도 안전하다.
    /// - 이 클래스는 "얇게" 유지하고, 실제 처리는 이벤트를 구독하는 클라이언트 코드에서 한다.
    ///
    /// [구역 구분] — 기능 단위로 '#region'을 나누고, 각 구역 안에
    /// 이벤트 선언 → 그 이벤트를 쏘는 핸들러 순으로 넣는다.
    /// 패킷 하나를 볼 때 이벤트와 핸들러가 떨어져 있지 않고, 새 패킷을 어디에 넣을지도 자명해진다.
    ///
    /// [로그인 1회 수신 세트] — C_LoginRequest 하나를 보내면 서버가 아래를 연달아 1회씩 밀어준다.
    /// 클라가 따로 조회 요청을 보낼 패킷은 없다.
    ///
    /// S_LoginResponse             로그인 결과
    /// S_CurrencyResponse          재화 잔액
    /// S_AccountLevelResponse      계정 레벨·경험치
    /// S_InventoryResponse         인벤토리 전체 스냅샷
    /// S_GatherResultResponse      오프라인 누적 채취분 (있을 때만)
    /// S_CharacterListResponse     보유 캐릭터 (슬롯보다 먼저 온다)
    /// S_EquipListResponse         보유 장비 (캐릭터 뒤 · 슬롯 앞 — EquippedCharacterId가 캐릭터를 가리킨다)
    /// S_UnlockListResponse        열린 해금 목록 (슬롯보다 먼저 온다 — 잠긴 칸을 그리는 근거)
    /// S_WorkStationSlotsResponse  작업슬롯 전체 스냅샷 (열린 칸만 담긴다)
    /// S_MailListResponse          우편함 전체 (가장 늦게 — 서버가 DB 정리·전체 우편 복사를 끝낸 뒤)
    ///
    /// UI 초기화는 이것들이 다 도착한 뒤를 기준으로 잡아야 한다.
    /// </summary>
    public static class ServerPacketHandler
    {
        #region 연결 · 하트비트

        // 하트비트 응답 도착 — 연결이 살아 있다는 유일한 증거 (Handle_S_PongResponse에서 발행)
        public static event Action? PongReceived;

        // 하트비트 응답 (S_PongResponse 수신 시 자동 호출)
        // ※ 로그를 남기지 않는다 — 5초마다 오므로 찍으면 콘솔이 Pong으로 덮인다.
        //   판정과 로그는 PingManager가 상태가 바뀔 때만 담당한다.
        [PacketHandler]
        public static void Handle_S_PongResponse(ISession session, S_PongResponse res)
        {
            PongReceived?.Invoke();
        }

        #endregion

        #region 로그인

        // 로그인 응답 도착 (Handle_S_LoginResponse에서 발행)
        public static event Action<S_LoginResponse>? LoginResponded;

        // 로그인 응답 — 성공 여부·세션ID를 이벤트로 전달 (S_LoginResponse 수신 시 자동 호출)
        // ※ 이 응답이 끝이 아니다. 뒤이어 재화·인벤토리·캐릭터·작업슬롯이 자동으로 따라온다.
        [PacketHandler]
        public static void Handle_S_LoginResponse(ISession session, S_LoginResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"로그인 결과={res.Result}, 세션ID={res.SessionId}");
            LoginResponded?.Invoke(res);
        }

        #endregion

        #region 인벤토리 · 아이템

        // 인벤토리 스냅샷 도착 — 로그인 직후 서버가 밀어줌 (Handle_S_InventoryResponse에서 발행)
        public static event Action<S_InventoryResponse>? InventoryReceived;

        // 아이템 증감 도착 (Handle_S_UpdateItemResponse에서 발행)
        public static event Action<S_UpdateItemResponse>? ItemUpdated;

        // 인벤토리 전체 스냅샷 (S_InventoryResponse 수신 시 자동 호출)
        // ★ 로그인 시 자동으로 1회 온다 — 요청 패킷 없이 서버가 S_LoginResponse 직후 밀어준다.
        [PacketHandler]
        public static void Handle_S_InventoryResponse(ISession session, S_InventoryResponse res)
        {
            int itemCount = res.Items?.Count ?? 0;
            ClientLogger.Info(ClientLogger.Recv, $"인벤토리 스냅샷 — 아이템 {itemCount}종");
            InventoryReceived?.Invoke(res);
        }

        // 아이템 증감 (S_UpdateItemResponse 수신 시 자동 호출)
        // ※ S_GatherResultResponse의 ItemChanges와 같은 규칙 — Count는 갱신 후 누적 총량이다.
        [PacketHandler]
        public static void Handle_S_UpdateItemResponse(ISession session, S_UpdateItemResponse res)
        {
            int changeCount = res.ItemChangeInfos?.Count ?? 0;
            ClientLogger.Info(ClientLogger.Recv, $"아이템 증감 — 변경 {changeCount}건");
            ItemUpdated?.Invoke(res);
        }

        #endregion

        #region 가챠

        // 가챠 결과 도착 (Handle_S_GachaDrawResponse에서 발행)
        public static event Action<S_GachaDrawResponse>? GachaDrawn;

        // 가챠 결과 — 뽑힌 보상 목록 (S_GachaDrawResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_GachaDrawResponse(ISession session, S_GachaDrawResponse res)
        {
            int rewardCount = res.Rewards?.Count ?? 0;
            int changeCount = res.ItemChangeInfos?.Count ?? 0;
            ClientLogger.Info(ClientLogger.Recv, $"가챠 결과={res.Result}, 보상 {rewardCount}건, 인벤토리 변경 {changeCount}건");
            GachaDrawn?.Invoke(res);
        }

        #endregion

        #region 재화

        // 재화 보유량 도착 — 로그인 스냅샷과 변경 푸시가 같은 패킷이다 (Handle_S_CurrencyResponse에서 발행)
        public static event Action<S_CurrencyResponse>? CurrencyReceived;

        // 재화 보유량 (S_CurrencyResponse 수신 시 자동 호출)
        // ★ 로그인 시 자동으로 1회 온다. 스냅샷과 변경 푸시가 같은 패킷이라 처리 경로가 하나다.
        // ※ 값은 증감이 아니라 확정 잔액이다 — 덮어쓰기만 하면 된다.
        [PacketHandler]
        public static void Handle_S_CurrencyResponse(ISession session, S_CurrencyResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"재화 — 골드 {res.Gold:N0}");
            CurrencyReceived?.Invoke(res);
        }

        #endregion

        #region 캐릭터

        // 보유 캐릭터 스냅샷 도착 — 로그인 직후 서버가 밀어줌 (Handle_S_CharacterListResponse에서 발행)
        public static event Action<S_CharacterListResponse>? CharacterListReceived;

        // 보유 캐릭터 전체 스냅샷 (S_CharacterListResponse 수신 시 자동 호출)
        // ★ 로그인 시 자동으로 1회 온다. 조회 요청 패킷은 없다.
        // ※ CharacterId는 캐릭터 종류(TID)가 아니라 내가 가진 그 한 마리의 개체 번호다.
        //   슬롯 배치에 넣어야 하는 값이 이것이다 — 자세한 건 PlayerDataModel.Characters 주석 참조.
        [PacketHandler]
        public static void Handle_S_CharacterListResponse(ISession session, S_CharacterListResponse res)
        {
            int characterCount = res.Characters?.Count ?? 0;
            ClientLogger.Info(ClientLogger.Recv, $"보유 캐릭터 — {characterCount}마리");
            CharacterListReceived?.Invoke(res);
        }

        // 캐릭터 1개체 동기화 도착 — 판정 정산으로 레벨·경험치가 바뀌면 서버가 밀어줌 (Handle_S_CharacterSyncResponse에서 발행)
        public static event Action<S_CharacterSyncResponse>? CharacterSynced;

        // 캐릭터 1개체의 최신 상태 (S_CharacterSyncResponse 수신 시 자동 호출)
        // ※ 목록 스냅샷과 같은 CharacterInfo다. CharacterId로 찾아 덮어쓴다 — 증감이 아니라 확정값이다.
        [PacketHandler]
        public static void Handle_S_CharacterSyncResponse(ISession session, S_CharacterSyncResponse res)
        {
            // 수확마다 온다 — 주기 수신 로그를 켰을 때만 찍는다('Log 규칙.md' 3장)
            if (ClientLogger.ShowPeriodic)
            {
                ClientLogger.Info(ClientLogger.Recv,
                    $"캐릭터 동기화 — Id={res.Character?.CharacterId}, Lv={res.Character?.Level}, Exp={res.Character?.Exp}");
            }

            CharacterSynced?.Invoke(res);
        }

        #endregion

        #region 치트

        // 치트 결과 도착 (Handle_S_CheatResponse에서 발행). 상태 변화 자체는 재화·인벤·캐릭터·슬롯의 기존 동기화 패킷으로 온다.
        public static event Action<S_CheatResponse>? CheatResponded;

        // 치트 응답 — admin_level ≥ 1인 계정만 Ok가 온다. Message는 로그용 한 줄이다 (Server/docs/치트.md)
        [PacketHandler]
        public static void Handle_S_CheatResponse(ISession session, S_CheatResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"치트 {res.Command} → {res.Result} {res.Message}");
            CheatResponded?.Invoke(res);
        }

        // 서버 시각(게임 시계 기준) 도착 — 로그인 직후·시간 치트 직후 (Handle_S_ServerTimeResponse에서 발행).
        // 클라는 ServerNowUnixMs - 내 PC 시각을 들고 남은 시간·진행도를 그린다.
        public static event Action<S_ServerTimeResponse>? ServerTimeReceived;

        [PacketHandler]
        public static void Handle_S_ServerTimeResponse(ISession session, S_ServerTimeResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"서버 시각 {DateTimeOffset.FromUnixTimeMilliseconds(res.ServerNowUnixMs):u}");
            ServerTimeReceived?.Invoke(res);
        }

        #endregion

        #region 해금

        // 열린 해금 목록 도착 — 로그인 직후, 작업슬롯 스냅샷보다 먼저 온다 (Handle_S_UnlockListResponse에서 발행)
        public static event Action<S_UnlockListResponse>? UnlockListReceived;

        // 해금 결과 도착 (Handle_S_UnlockResponse에서 발행). 칸이 생기는 것은 S_WorkStationSlotSyncResponse가 뒤따라 알린다
        public static event Action<S_UnlockResponse>? UnlockResponded;

        // 열린 해금 전체 (S_UnlockListResponse 수신 시 자동 호출)
        // ★ 로그인 시 자동으로 1회 온다. 잠긴 칸과 조건 문구는 이 목록 + UnlockTable로 클라가 만든다.
        [PacketHandler]
        public static void Handle_S_UnlockListResponse(ISession session, S_UnlockListResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"열린 해금 — {res.UnlockTIDs.Count}개 [{string.Join(", ", res.UnlockTIDs)}]");
            UnlockListReceived?.Invoke(res);
        }

        // 해금 결과 (S_UnlockResponse 수신 시 자동 호출)
        // ※ 유저 요청뿐 아니라 서버가 직접 연 경우(퀘스트·치트)에도 같은 패킷이 온다.
        //   차감된 골드는 S_CurrencyResponse가, 새 칸은 S_WorkStationSlotSyncResponse가 따로 내려온다.
        [PacketHandler]
        public static void Handle_S_UnlockResponse(ISession session, S_UnlockResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"해금 {res.UnlockTID} → {res.Result}");
            UnlockResponded?.Invoke(res);
        }

        #endregion

        #region 계정 레벨 · 특성

        // 계정 레벨 스냅샷 도착 (Handle_S_AccountLevelResponse에서 발행).
        // 로그인 직후 1회 + 경험치가 오를 때 온다 (재화와 같은 관례)
        public static event Action<S_AccountLevelResponse>? AccountLevelReceived;

        // 특성 레벨 올리기 결과 도착 (Handle_S_UserTraitLearnResponse에서 발행)
        public static event Action<S_UserTraitLearnResponse>? UserTraitLearnResponded;

        // 특성 레벨 스냅샷 도착 (Handle_S_UserTraitListResponse에서 발행) — 로그인 직후 1회
        public static event Action<S_UserTraitListResponse>? UserTraitListReceived;

        // 건물 레벨 스냅샷 도착 (Handle_S_BuildingListResponse에서 발행) — 로그인 직후 · 레벨 치트 뒤
        public static event Action<S_BuildingListResponse>? BuildingListReceived;

        // 건물 업그레이드 결과 도착 (Handle_S_BuildingUpgradeResponse에서 발행)
        public static event Action<S_BuildingUpgradeResponse>? BuildingUpgradeResponded;

        // 계정 레벨 스냅샷 (S_AccountLevelResponse 수신 시 자동 호출)
        // ★ 캐릭터가 얻은 경험치가 그대로 계정 경험치가 된다 — 캐릭터가 만렙이어도 계정은 자란다.
        [PacketHandler]
        public static void Handle_S_AccountLevelResponse(ISession session, S_AccountLevelResponse res)
        {
            // 수확마다 온다 — 주기 수신 로그를 켰을 때만 찍는다('Log 규칙.md' 3장)
            if (ClientLogger.ShowPeriodic)
            {
                ClientLogger.Info(ClientLogger.Recv,
                    $"계정 레벨 — Lv{res.Level}, 경험치={res.Exp}");
            }

            AccountLevelReceived?.Invoke(res);
        }

        // 특성 레벨 올리기 결과 (S_UserTraitLearnResponse 수신 시 자동 호출)
        // ※ 'Level'은 성공이면 올린 뒤 레벨, 실패면 지금 레벨이다 — 이 패킷이 특성 레벨을 바꾼다(2026-10-02 · T-108).
        //   남은 포인트는 레벨에서 센다('PlayerDataModel.GetBuildingPoints') — 서버가 보내지 않는다(T-183).
        //   속도 특성이면 바뀐 슬롯이 S_WorkStationSlotSyncResponse로 따로 온다.
        [PacketHandler]
        public static void Handle_S_UserTraitLearnResponse(ISession session, S_UserTraitLearnResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"특성 레벨 올리기 {res.UserTraitTID} → {res.Result} (Lv{res.Level})");
            UserTraitLearnResponded?.Invoke(res);
        }

        // 특성 레벨 스냅샷 (S_UserTraitListResponse 수신 시 자동 호출)
        // ※ 기본 레벨보다 올린 특성만 실린다 — 없는 특성은 'UserTraitTable.BaseLevel'이다.
        //   S_UnlockListResponse 다음에 온다.
        [PacketHandler]
        public static void Handle_S_UserTraitListResponse(ISession session, S_UserTraitListResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"특성 레벨 목록 — {res.Traits.Count}개");
            UserTraitListReceived?.Invoke(res);
        }

        // 건물 레벨 스냅샷 (S_BuildingListResponse 수신 시 자동 호출)
        // ※ 지은(Lv1 이상) 건물만 실린다 — 없는 건물은 Lv0이다. S_UserTraitListResponse 앞에 온다.
        [PacketHandler]
        public static void Handle_S_BuildingListResponse(ISession session, S_BuildingListResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"건물 레벨 목록 — {res.Buildings.Count}개");
            BuildingListReceived?.Invoke(res);
        }

        // 건물 업그레이드 결과 (S_BuildingUpgradeResponse 수신 시 자동 호출)
        // ※ 'Level'은 성공이면 올린 뒤 레벨, 실패면 지금 레벨이다.
        //   성공이면 이 앞에 S_CurrencyResponse(골드) · S_UpdateItemResponse(자원)가 온다.
        [PacketHandler]
        public static void Handle_S_BuildingUpgradeResponse(ISession session, S_BuildingUpgradeResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"건물 업그레이드 {res.BuildingTID} → {res.Result} (Lv{res.Level})");
            BuildingUpgradeResponded?.Invoke(res);
        }

        #endregion

        #region 장비

        // 보유 장비 전체 도착 — 로그인 직후, 캐릭터 목록 뒤·작업슬롯 스냅샷 앞 (Handle_S_EquipListResponse에서 발행)
        public static event Action<S_EquipListResponse>? EquipListReceived;

        // 바뀐 장비 개체 도착 — 지급·장착·해제·자동 이동 (Handle_S_EquipSyncResponse에서 발행)
        public static event Action<S_EquipSyncResponse>? EquipSynced;

        // 장착·해제 결과 도착 (Handle_S_EquipResponse에서 발행)
        public static event Action<S_EquipResponse>? EquipResponded;

        // 보유 장비 전체 (S_EquipListResponse 수신 시 자동 호출)
        // ★ 로그인 시 자동으로 1회 온다. EquippedCharacterId=0이면 창고, SlotPosition이 창고 장비 탭의 칸이다.
        [PacketHandler]
        public static void Handle_S_EquipListResponse(ISession session, S_EquipListResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"보유 장비 — {res.Equips.Count}개");
            EquipListReceived?.Invoke(res);
        }

        // 바뀐 장비 개체들 (S_EquipSyncResponse 수신 시 자동 호출)
        // ※ 스냅샷과 같은 EquipInfo다. EquipId로 찾아 덮어쓴다 — 확정값이다. 없던 Id면 새로 지급된 것이다.
        [PacketHandler]
        public static void Handle_S_EquipSyncResponse(ISession session, S_EquipSyncResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv,
                $"장비 동기화 — {string.Join(", ", res.Equips.Select(e => $"#{e.EquipId}(TID {e.EquipTid})→캐릭터 {e.EquippedCharacterId} {e.EquippedSlot} 칸 {e.SlotPosition}"))}");
            EquipSynced?.Invoke(res);
        }

        // 장착·해제 결과 (S_EquipResponse 수신 시 자동 호출)
        // ※ 성공이면 S_EquipSyncResponse(바뀐 개체)와 S_WorkStationSlotSyncResponse(속도)가 따로 온다.
        [PacketHandler]
        public static void Handle_S_EquipResponse(ISession session, S_EquipResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"장비 {res.Slot} @캐릭터 {res.CharacterId} → {res.Result}");
            EquipResponded?.Invoke(res);
        }

        // 큐브 사용(인챈트) 결과 도착 (Handle_S_EquipEnchantResponse에서 발행)
        public static event Action<S_EquipEnchantResponse>? EquipEnchantResponded;

        // 큐브 사용 결과 (S_EquipEnchantResponse 수신 시 자동 호출)
        // ※ 성공이면 바뀐 개체가 S_EquipSyncResponse로 따로 온다 — 여기 'Options'는 결과 표시용이다.
        // ⚠️ 거절이면 Result·EquipId만 유효하다(나머지는 기본값).
        [PacketHandler]
        public static void Handle_S_EquipEnchantResponse(ISession session, S_EquipEnchantResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv,
                $"큐브 사용 #{res.EquipId} → {res.Result} (등급 {res.BeforeGrade}→{res.AfterGrade}, 상승={res.Success}, 칸 {res.Options.Count}개, 고르기 대기={res.AwaitingChoice})");
            EquipEnchantResponded?.Invoke(res);
        }

        // 상급 큐브 결과 고르기 응답 도착 (Handle_S_EquipEnchantChooseResponse에서 발행)
        public static event Action<S_EquipEnchantChooseResponse>? EquipEnchantChooseResponded;

        // 상급 큐브 결과 고르기 응답 (S_EquipEnchantChooseResponse 수신 시 자동 호출)
        // ※ 성공이면 바뀐 개체(보류가 풀린 장비)가 S_EquipSyncResponse로 따로 온다.
        [PacketHandler]
        public static void Handle_S_EquipEnchantChooseResponse(ISession session, S_EquipEnchantChooseResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"큐브 결과 고르기 #{res.EquipId} → {res.Result} (새 값={res.KeepNew})");
            EquipEnchantChooseResponded?.Invoke(res);
        }

        // 응축 결과 도착 (Handle_S_CharacterCondenseResponse에서 발행)
        public static event Action<S_CharacterCondenseResponse>? CharacterCondenseResponded;

        // 응축 결과 (S_CharacterCondenseResponse 수신 시 자동 호출)
        // ★ 성공이면 재료는 서버에서 이미 사라졌고 'Character'가 대상의 새 값이다 — 재료 제거는 따로 오지 않는다.
        // ⚠️ 거절이면 Result만 유효하다('Character'는 null).
        [PacketHandler]
        public static void Handle_S_CharacterCondenseResponse(ISession session, S_CharacterCondenseResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv,
                $"응축 → {res.Result} (대상 #{res.Character?.CharacterId} ★{res.Character?.Star} 누적 {res.Character?.CondenseCount})");
            CharacterCondenseResponded?.Invoke(res);
        }

        // 잠금 결과 도착 (Handle_S_EntityLockResponse에서 발행)
        public static event Action<S_EntityLockResponse>? EntityLockResponded;

        // 캐릭터·장비·자원 잠금 결과 (S_EntityLockResponse 수신 시 자동 호출)
        // ★ Ok면 Target·Id 개체의 잠금이 Locked로 확정됐다 — 목록은 다시 오지 않으니 캐시의 IsLocked를 직접 바꾼다.
        //   자원(Target = Resource)은 Id가 아이템 TID다 — 종류 단위로 잠기고, 로그인 목록은 S_InventoryResponse.LockedItemTids로 온다(T-159).
        // ⚠️ 잠긴 개체는 판매·경매 등록·응축 재료에서 EntityLocked로 거절된다. 장착·배치·자원 사용(개봉·큐브)은 그대로 된다.
        [PacketHandler]
        public static void Handle_S_EntityLockResponse(ISession session, S_EntityLockResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"잠금 → {res.Result} ({res.Target} #{res.Id} 잠금={res.Locked})");
            EntityLockResponded?.Invoke(res);
        }

        #endregion

        #region 작업슬롯 · 채취

        // 작업슬롯 배치 결과 도착 (Handle_S_WorkStationAssignResponse에서 발행)
        public static event Action<S_WorkStationAssignResponse>? WorkStationAssigned;

        // 작업슬롯 스냅샷 도착 — 로그인 직후 서버가 밀어줌 (Handle_S_WorkStationSlotsResponse에서 발행)
        public static event Action<S_WorkStationSlotsResponse>? WorkStationSlotsReceived;

        // 슬롯 1칸 동기화 도착 — 정산·속도 변경 후 서버가 밀어줌 (Handle_S_WorkStationSlotSyncResponse에서 발행)
        public static event Action<S_WorkStationSlotSyncResponse>? WorkStationSlotSynced;

        // 채취 결과 도착 — 서버가 주기적으로 밀어줌 (Handle_S_GatherResultResponse에서 발행)
        public static event Action<S_GatherResultResponse>? GatherResultReceived;

        // 작업슬롯 배치 결과 — 변경된 슬롯의 최신 상태 (S_WorkStationAssignResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_WorkStationAssignResponse(ISession session, S_WorkStationAssignResponse res)
        {
            // 배치와 해제가 같은 패킷이라 "배치 결과"로 적으면 해제했을 때 말이 어긋난다.
            ClientLogger.Info(ClientLogger.Recv, $"작업슬롯 변경 결과={res.Result}");
            WorkStationAssigned?.Invoke(res);
        }

        // 작업슬롯 전체 스냅샷 (S_WorkStationSlotsResponse 수신 시 자동 호출)
        // ★ 로그인 시 자동으로 1회 온다 — 슬롯 조회 요청 패킷은 아예 없고, 이게 유일한 전체 스냅샷이다.
        //   이후 슬롯 상태는 S_WorkStationAssignResponse·S_WorkStationSlotSyncResponse로 한 칸씩 갱신된다.
        [PacketHandler]
        public static void Handle_S_WorkStationSlotsResponse(ISession session, S_WorkStationSlotsResponse res)
        {
            int slotCount = res.Slots?.Count ?? 0;
            ClientLogger.Info(ClientLogger.Recv, $"작업슬롯 스냅샷 — {slotCount}칸");
            WorkStationSlotsReceived?.Invoke(res);
        }

        // 슬롯 1칸 동기화 — 정산·속도 변경 후 서버가 밀어 준다.
        // 카운트다운 기준점이 매번 교정되므로 오차가 누적되지 않는다.
        [PacketHandler]
        public static void Handle_S_WorkStationSlotSyncResponse(ISession session, S_WorkStationSlotSyncResponse res)
        {
            // 수확마다 온다 — 주기 수신 로그를 켰을 때만 찍는다('Log 규칙.md' 3장)
            if (ClientLogger.ShowPeriodic)
            {
                ClientLogger.Info(ClientLogger.Recv,
                    $"슬롯 동기화 — 슬롯 {res.Slot?.SlotIndex}, 속도={res.Slot?.CurrentWorkSpeed}");
            }

            WorkStationSlotSynced?.Invoke(res);
        }

        // 채취 결과 — 판정이 완성될 때마다 서버가 요청 없이 밀어 준다(서버 권위).
        //   슬롯마다 주기가 달라 도착 간격은 일정하지 않고, 수확이 없으면 아예 오지 않는다.
        // ※ ItemChanges의 Count는 델타가 아니라 "갱신 후 누적 총량"이다. 더하지 말고 덮어쓸 것.
        [PacketHandler]
        public static void Handle_S_GatherResultResponse(ISession session, S_GatherResultResponse res)
        {
            // 수확마다 온다 — 주기 수신 로그를 켰을 때만 찍는다('Log 규칙.md' 3장)
            if (ClientLogger.ShowPeriodic)
            {
                int changeCount = res.ItemChanges?.Count ?? 0;
                ClientLogger.Info(ClientLogger.Recv, $"채취 정산 — 슬롯 {res.SlotIndex}, 판정 {res.JudgeCount}회, 변경 {changeCount}건");
            }

            GatherResultReceived?.Invoke(res);
        }

        #endregion

        #region 상점

        // 아이템 판매 결과 도착 (Handle_S_ItemSellResponse에서 발행)
        public static event Action<S_ItemSellResponse>? ItemSold;

        // 아이템 판매 결과 (S_ItemSellResponse 수신 시 자동 호출)
        // ★ 전부 되거나 전혀 안 된다 — 목록 중 한 종류라도 보유량이 모자라면 NotEnoughItem으로
        //   거절되고 아무것도 팔리지 않는다. 부분 성공 응답은 오지 않는다.
        // ※ GainedGold는 잔액이 아니라 "이번에 번 금액"이다. 갱신된 잔액은 뒤이어 오는
        //   S_CurrencyResponse가 확정 값으로 내려준다.
        // ※ ItemChangeInfos의 Count는 델타가 아니라 "갱신 후 누적 총량"이다. 다 팔아 0개가 된
        //   아이템은 Kind = Remove로 온다.
        [PacketHandler]
        public static void Handle_S_ItemSellResponse(ISession session, S_ItemSellResponse res)
        {
            int changeCount = res.ItemChangeInfos?.Count ?? 0;
            ClientLogger.Info(ClientLogger.Recv, $"판매 결과={res.Result}, 획득 골드 {res.GainedGold:N0}, 변경 {changeCount}건");
            ItemSold?.Invoke(res);
        }

        // 개체(캐릭터·장비) 판매 결과 도착 (Handle_S_EntitySellResponse에서 발행)
        public static event Action<S_EntitySellResponse>? EntitySold;

        // 개체 판매 결과 (S_EntitySellResponse 수신 시 자동 호출)
        // ★ 전부 되거나 전혀 안 된다 — 응답에 개체 ID가 없으니 클라가 보낸 목록을 기억했다가 Ok면 지운다.
        // ※ GainedGold는 이번에 번 금액(델타)이다. 잔액은 S_CurrencyResponse가 따로 내려준다.
        [PacketHandler]
        public static void Handle_S_EntitySellResponse(ISession session, S_EntitySellResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"개체 판매 결과={res.Result}, 획득 골드 {res.GainedGold:N0}");
            EntitySold?.Invoke(res);
        }

        // 장비 분해 결과 도착 (Handle_S_EquipDisassembleResponse에서 발행)
        public static event Action<S_EquipDisassembleResponse>? EquipDisassembled;

        // 장비 분해 결과 (S_EquipDisassembleResponse 수신 시 자동 호출) — T-131 · #83
        // ★ 전부 되거나 전혀 안 된다 — 응답에 장비 ID가 없으니 클라가 보낸 목록을 기억했다가 Ok면 지운다(개체 판매와 같다).
        // ※ ItemChangeInfos는 받은 재료 칸의 "갱신 후 수량"이다(델타 아님).
        [PacketHandler]
        public static void Handle_S_EquipDisassembleResponse(ISession session, S_EquipDisassembleResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"장비 분해 결과={res.Result}, 재료 변경 {res.ItemChangeInfos?.Count ?? 0}건");
            EquipDisassembled?.Invoke(res);
        }

        #endregion

        #region 아이템 사용

        // 아이템 사용 결과 도착 (Handle_S_ItemUseResponse에서 발행)
        public static event Action<S_ItemUseResponse>? ItemUsed;

        // 아이템 사용 결과 — 지금은 상자 개봉뿐이다 (S_ItemUseResponse 수신 시 자동 호출)
        // ※ Rewards는 가챠와 같은 모양(GachaRewardInfo)이다 — 연출을 한 벌로 쓰라고 서버가 맞춰 준 것이다.
        //   보상 종류에 Gold가 있고, 그때는 Count가 금액이며 TID 필드가 전부 0이다.
        // ※ ItemChangeInfos의 Count는 델타가 아니라 "갱신 후 누적 총량"이다. 다 쓴 상자는 Kind = Remove로 온다.
        // ※ 골드는 S_CurrencyResponse, 장비 개체는 S_EquipSyncResponse로 **따로** 온다 — 여기에는 없다.
        [PacketHandler]
        public static void Handle_S_ItemUseResponse(ISession session, S_ItemUseResponse res)
        {
            int rewardCount = res.Rewards?.Count ?? 0;
            int changeCount = res.ItemChangeInfos?.Count ?? 0;
            ClientLogger.Info(ClientLogger.Recv,
                $"아이템 사용 결과={res.Result}, TID={res.ItemTID}, 보상 {rewardCount}건, 변경 {changeCount}건");
            ItemUsed?.Invoke(res);
        }

        // 자동 사용 ON/OFF 설정 결과 도착 (Handle_S_SlotAutoUseResponse에서 발행 · 이슈 #113 · T-194)
        public static event Action<S_SlotAutoUseResponse>? SlotAutoUsed;

        // 자동 사용 ON/OFF 설정 결과 (S_SlotAutoUseResponse 수신 시 자동 호출)
        // ※ 성공하면 바뀐 슬롯(칸 내용·버프)이 S_WorkStationSlotSyncResponse로 **먼저** 온다 — 여기에는 인벤토리·창고 변화만 있다.
        // ※ 칸에서 자동으로 꺼내 쓴 것은 이 응답 없이 슬롯 푸시로만 온다.
        [PacketHandler]
        public static void Handle_S_SlotAutoUseResponse(ISession session, S_SlotAutoUseResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv,
                $"자동 사용 칸 결과={res.Result}, 슬롯={res.SlotIndex}, TID={res.ItemTID}, 변경 {res.ItemChangeInfos?.Count ?? 0}건");
            SlotAutoUsed?.Invoke(res);
        }

        #endregion

        #region 상점 (T-184 · #78)

        // 상점 구매 결과 도착 (Handle_S_ShopBuyResponse에서 발행)
        public static event Action<S_ShopBuyResponse>? ShopBought;

        // 상점 구매 결과 (S_ShopBuyResponse 수신 시 자동 호출)
        // ※ ItemChangeInfos는 산 아이템 칸의 "갱신 후 누적 총량"이다(델타 아님). 실패하면 아무것도 바뀌지 않는다.
        // ※ 골드 잔액은 S_CurrencyResponse로 **따로** 온다 — 여기에는 없다.
        [PacketHandler]
        public static void Handle_S_ShopBuyResponse(ISession session, S_ShopBuyResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv,
                $"상점 구매 결과={res.Result}, ShopTID={res.ShopTID}, 변경 {res.ItemChangeInfos?.Count ?? 0}건");
            ShopBought?.Invoke(res);
        }

        #endregion

        #region 아티팩트 (T-151 · T-181)

        // 도감 스냅샷 도착 (Handle_S_ArtifactListResponse에서 발행)
        public static event Action<S_ArtifactListResponse>? ArtifactListReceived;

        // 아티팩트 칸 스냅샷 도착 (Handle_S_ArtifactInventoryResponse에서 발행)
        public static event Action<S_ArtifactInventoryResponse>? ArtifactInventoryReceived;

        // 도감 장착 결과 도착 (Handle_S_ArtifactEquipResponse에서 발행)
        public static event Action<S_ArtifactEquipResponse>? ArtifactEquipResponded;

        // 즉시 판매 결과 도착 (Handle_S_ArtifactSellResponse에서 발행)
        public static event Action<S_ArtifactSellResponse>? ArtifactSold;

        // 도감 — 장착한 번호 (S_ArtifactListResponse 수신 시 자동 호출)
        // ※ 스냅샷이다 — 로그인 직후 · 장착할 때마다 통째로 온다. 클라는 덮어쓴다.
        [PacketHandler]
        public static void Handle_S_ArtifactListResponse(ISession session, S_ArtifactListResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"아티팩트 도감 {res.Artifacts.Count}종");
            ArtifactListReceived?.Invoke(res);
        }

        // 아티팩트 칸 — 서버 저장 'EStorageTab.Artifact' (S_ArtifactInventoryResponse 수신 시 자동 호출)
        // ※ 스냅샷이다 — 감정 · 우편 수령 · 장착 · 판매 · 경매 등록 · 이동 때마다 통째로 온다. 'ItemInfo.ItemId'는 아티팩트 번호다.
        [PacketHandler]
        public static void Handle_S_ArtifactInventoryResponse(ISession session, S_ArtifactInventoryResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"아티팩트 칸 {res.Stacks.Count}칸");
            ArtifactInventoryReceived?.Invoke(res);
        }

        // 도감 장착 결과 (S_ArtifactEquipResponse 수신 시 자동 호출) — Ok면 두 스냅샷이 함께 온다
        [PacketHandler]
        public static void Handle_S_ArtifactEquipResponse(ISession session, S_ArtifactEquipResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"아티팩트 장착 결과={res.Result}, 번호={res.ArtifactTid}");
            ArtifactEquipResponded?.Invoke(res);
        }

        // 즉시 판매 결과 (S_ArtifactSellResponse 수신 시 자동 호출) — 칸은 스냅샷, 골드는 S_CurrencyResponse로 따로 온다
        [PacketHandler]
        public static void Handle_S_ArtifactSellResponse(ISession session, S_ArtifactSellResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"아티팩트 판매 결과={res.Result}, +{res.GainedGold} G");
            ArtifactSold?.Invoke(res);
        }

        #endregion

        #region 우편

        // 우편함 전체 도착 (Handle_S_MailListResponse에서 발행)
        public static event Action<S_MailListResponse>? MailListReceived;

        // 접속 중 새 우편 도착 (Handle_S_MailArrivedResponse에서 발행)
        public static event Action<S_MailArrivedResponse>? MailArrived;

        // 우편 수령 결과 도착 (Handle_S_MailClaimResponse에서 발행)
        public static event Action<S_MailClaimResponse>? MailClaimResponded;

        // 우편 삭제 결과 도착 (Handle_S_MailDeleteResponse에서 발행)
        public static event Action<S_MailDeleteResponse>? MailDeleteResponded;

        // 우편함 전체 — 로그인 직후 한 번 (S_MailListResponse 수신 시 자동 호출)
        // ※ 로그인 수신 세트 중 **가장 늦게** 온다 — 서버가 DB 정리·전체 우편 복사를 끝낸 뒤 보낸다.
        //   그 전에 우편함을 열면 빈 목록이다가 이 패킷에서 채워진다.
        [PacketHandler]
        public static void Handle_S_MailListResponse(ISession session, S_MailListResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"우편함 {res.Mails?.Count ?? 0}통");
            MailListReceived?.Invoke(res);
        }

        // 새 우편 — 운영 발송·전체 우편 복사가 접속 중에 일어나면 온다 (S_MailArrivedResponse 수신 시 자동 호출)
        // ※ 목록에 **더하기만** 한다. 스냅샷이 아니다.
        [PacketHandler]
        public static void Handle_S_MailArrivedResponse(ISession session, S_MailArrivedResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"새 우편 {res.Mails?.Count ?? 0}통");
            MailArrived?.Invoke(res);
        }

        // 우편 수령 결과 (S_MailClaimResponse 수신 시 자동 호출)
        // ★ 한 통은 전부 받거나 아무것도 안 받는다. 모두 받기가 StorageFull로 멈춰도
        //   그 전까지 받은 것은 ClaimedMailIds에 실려 온다 — 결과가 실패여도 목록을 반영해야 한다.
        // ※ ItemChangeInfos의 Count는 누적 총량이다. 재화·캐릭터·장비는 각자의 패킷으로 따로 온다.
        [PacketHandler]
        public static void Handle_S_MailClaimResponse(ISession session, S_MailClaimResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv,
                $"우편 수령 결과={res.Result}, 받음 {res.ClaimedMailIds?.Count ?? 0}통, 남음 {res.RemainingCount}통");
            MailClaimResponded?.Invoke(res);
        }

        // 우편 삭제 결과 (S_MailDeleteResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_MailDeleteResponse(ISession session, S_MailDeleteResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"우편 삭제 결과={res.Result}, 우편={res.MailId}");
            MailDeleteResponded?.Invoke(res);
        }

        #endregion

        #region 경매장 · 거래소

        // 경매장 검색 결과 도착 (Handle_S_AuctionSearchResponse에서 발행)
        public static event Action<S_AuctionSearchResponse>? AuctionSearched;

        // 경매 등록 결과 도착 (Handle_S_AuctionRegisterResponse에서 발행)
        public static event Action<S_AuctionRegisterResponse>? AuctionRegisterResponded;

        // 경매 즉시구매 결과 도착 (Handle_S_AuctionBuyResponse에서 발행)
        public static event Action<S_AuctionBuyResponse>? AuctionBuyResponded;

        // 경매 판매 취소 결과 도착 (Handle_S_AuctionCancelResponse에서 발행)
        public static event Action<S_AuctionCancelResponse>? AuctionCancelResponded;

        // 내 매물 목록 도착 (Handle_S_AuctionMyListingsResponse에서 발행)
        public static event Action<S_AuctionMyListingsResponse>? AuctionMyListingsReceived;

        // 거래소 목록 도착 (Handle_S_MarketItemsResponse에서 발행)
        public static event Action<S_MarketItemsResponse>? MarketItemsReceived;

        // 거래소 가격대 도착 (Handle_S_MarketPriceResponse에서 발행)
        public static event Action<S_MarketPriceResponse>? MarketPriceReceived;

        // 거래 기록 도착 (Handle_S_AuctionHistoryResponse에서 발행)
        public static event Action<S_AuctionHistoryResponse>? AuctionHistoryReceived;

        // 일별 시세 도착 (Handle_S_MarketPriceHistoryResponse에서 발행)
        public static event Action<S_MarketPriceHistoryResponse>? MarketPriceHistoryReceived;

        // 거래소 수량 구매 결과 도착 (Handle_S_MarketBuyResponse에서 발행)
        public static event Action<S_MarketBuyResponse>? MarketBought;

        // 인벤토리 칸 위치 도착 — 정렬이면 탭 전체, 자리 이동이면 바뀐 칸만 (Handle_S_StorageSlotsResponse에서 발행)
        public static event Action<S_StorageSlotsResponse>? StorageSlotsReceived;

        // 인벤토리 ↔ 창고 이동 결과 도착 — 양쪽 보관함의 바뀐 칸 (Handle_S_WarehouseTransferResponse에서 발행)
        public static event Action<S_WarehouseTransferResponse>? WarehouseTransferred;

        // 경매장 검색 결과 (S_AuctionSearchResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_AuctionSearchResponse(ISession session, S_AuctionSearchResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"경매 검색 결과={res.Result}, {res.Listings?.Count ?? 0}건, 더 있음={res.HasMore}");
            AuctionSearched?.Invoke(res);
        }

        // 경매 등록 결과 (S_AuctionRegisterResponse 수신 시 자동 호출)
        // ★ 성공이면 물건은 이미 인벤토리에서 빠졌다 — 자원은 ItemChangeInfos(누적 총량), 장비는 EquipId로 지운다.
        //   장비 제거는 'S_EquipSyncResponse'로 오지 않는다. 골드는 'S_CurrencyResponse'가 따로 온다.
        [PacketHandler]
        public static void Handle_S_AuctionRegisterResponse(ISession session, S_AuctionRegisterResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"경매 등록 결과={res.Result}, 매물={res.ListingId}, 등록비={res.ListingFee}");
            AuctionRegisterResponded?.Invoke(res);
        }

        // 경매 즉시구매 결과 (S_AuctionBuyResponse 수신 시 자동 호출)
        // ※ 산 물건은 우편으로, 골드는 'S_CurrencyResponse'로 따로 온다.
        [PacketHandler]
        public static void Handle_S_AuctionBuyResponse(ISession session, S_AuctionBuyResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"경매 구매 결과={res.Result}, 매물={res.ListingId}");
            AuctionBuyResponded?.Invoke(res);
        }

        // 경매 판매 취소 결과 (S_AuctionCancelResponse 수신 시 자동 호출)
        // ※ 물건은 우편으로 돌아온다. 등록비는 환급되지 않는다.
        [PacketHandler]
        public static void Handle_S_AuctionCancelResponse(ISession session, S_AuctionCancelResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"경매 취소 결과={res.Result}, 매물={res.ListingId}");
            AuctionCancelResponded?.Invoke(res);
        }

        // 내 매물 목록 (S_AuctionMyListingsResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_AuctionMyListingsResponse(ISession session, S_AuctionMyListingsResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"내 매물 결과={res.Result}, {res.Listings?.Count ?? 0}건");
            AuctionMyListingsReceived?.Invoke(res);
        }

        // 거래소 목록 (S_MarketItemsResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_MarketItemsResponse(ISession session, S_MarketItemsResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"거래소 목록 결과={res.Result}, {res.Items?.Count ?? 0}종");
            MarketItemsReceived?.Invoke(res);
        }

        // 거래소 가격대 (S_MarketPriceResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_MarketPriceResponse(ISession session, S_MarketPriceResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"거래소 가격대 결과={res.Result}, TID={res.Tid}, {res.Levels?.Count ?? 0}칸");
            MarketPriceReceived?.Invoke(res);
        }

        // 거래 기록 (S_AuctionHistoryResponse 수신 시 자동 호출) — 경매장 완료 탭 (T-156)
        // ★ PageSize 0으로 물으면 Entries 없이 UnseenCount만 온다 — 탭 배지. 탭을 열 때 MarkSeen = true로 물으면 다음부터 0이다.
        // ※ 새 기록은 푸시가 없다 — 경매 우편(판매·구매·반환)이 도착하면 배지를 다시 묻는다.
        [PacketHandler]
        public static void Handle_S_AuctionHistoryResponse(ISession session, S_AuctionHistoryResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"거래 기록 결과={res.Result}, {res.Entries?.Count ?? 0}줄 · 새 기록 {res.UnseenCount}");
            AuctionHistoryReceived?.Invoke(res);
        }

        // 일별 시세 (S_MarketPriceHistoryResponse 수신 시 자동 호출) — 시세 탭 14일 그래프 (T-118)
        // ★ Days는 오래된 날 → 오늘 순이고, 체결이 없는 날도 0으로 와서 언제나 14칸이다.
        // ※ 장비·캐릭터도 TID별로 온다 — 인챈트·레벨을 가리지 않은 참고값이다.
        [PacketHandler]
        public static void Handle_S_MarketPriceHistoryResponse(ISession session, S_MarketPriceHistoryResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"일별 시세 결과={res.Result}, {res.Kind} TID={res.Tid}, {res.Days?.Count ?? 0}일");
            MarketPriceHistoryReceived?.Invoke(res);
        }

        // 거래소 수량 구매 결과 (S_MarketBuyResponse 수신 시 자동 호출)
        // ※ 산 자원은 우편 한 통으로, 골드는 'S_CurrencyResponse'로 따로 온다.
        [PacketHandler]
        public static void Handle_S_MarketBuyResponse(ISession session, S_MarketBuyResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"거래소 구매 결과={res.Result}, TID={res.Tid}, {res.Count}개, {res.TotalPrice}G");
            MarketBought?.Invoke(res);
        }

        // 정렬·자리 이동 결과 (S_StorageSlotsResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_StorageSlotsResponse(ISession session, S_StorageSlotsResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"칸 위치 결과={res.Result}, {res.Container}/{res.Tab} {res.Slots?.Count ?? 0}칸");
            StorageSlotsReceived?.Invoke(res);
        }

        // 인벤토리 ↔ 창고 이동 결과 (S_WarehouseTransferResponse 수신 시 자동 호출, T-107)
        // ※ 거절이면 Changes가 비어 있다. 자원의 Count는 그 보관함에 남은 총량이다(0이면 칸이 비었다).
        [PacketHandler]
        public static void Handle_S_WarehouseTransferResponse(ISession session, S_WarehouseTransferResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"창고 이동 결과={res.Result}, {res.Tab} {res.Changes?.Count ?? 0}칸");
            WarehouseTransferred?.Invoke(res);
        }

        #endregion

        #region 레이드 (#136)

        // 레이드 상태 수신 — 도전권 · 충전 시각 · 저장된 편성 · 도전할 수 있는 보스 (구독: RaidModel)
        public static event Action<S_RaidStatusResponse>? RaidStatusReceived;

        // 편성 저장 결과 수신 — 거절이어도 서버에 저장된 현재 편성이 함께 온다 (구독: RaidModel)
        public static event Action<S_RaidSavePartyResponse>? RaidPartySaved;

        // 도전 결과 수신 — 전투가 끝까지 계산된 기록이 한 번에 온다 (구독: RaidModel)
        public static event Action<S_RaidChallengeResponse>? RaidChallenged;

        // 레이드 상태 (S_RaidStatusResponse 수신 시 자동 호출) — 화면을 열 때 청한 답이다. 푸시는 없다.
        [PacketHandler]
        public static void Handle_S_RaidStatusResponse(ISession session, S_RaidStatusResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"레이드 상태 결과={res.Result}, 열림={res.Unlocked}, 도전권 {res.TicketCount}장, 편성 {res.PartyCharacterIds?.Count ?? 0}명, 보스 {res.Bosses?.Count ?? 0}종");
            RaidStatusReceived?.Invoke(res);
        }

        // 레이드 편성 저장 결과 (S_RaidSavePartyResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_RaidSavePartyResponse(ISession session, S_RaidSavePartyResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"레이드 편성 저장 결과={res.Result}, {res.CharacterIds?.Count ?? 0}명");
            RaidPartySaved?.Invoke(res);
        }

        // 레이드 도전 결과 (S_RaidChallengeResponse 수신 시 자동 호출)
        // ※ 거절이면 Result · BossTID · RequestId만 채워진다. 승리 보상 상자는 우편으로 따로 온다.
        [PacketHandler]
        public static void Handle_S_RaidChallengeResponse(ISession session, S_RaidChallengeResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"레이드 도전 결과={res.Result}, 보스={res.BossTID}, {res.Outcome}, {res.DurationMs}ms, 타격 {res.Hits?.Count ?? 0}번");
            RaidChallenged?.Invoke(res);
        }

        #endregion

        #region 관리소 부스트 (T-241)

        // 부스트 상태 도착 — 로그인 직후 · 켤 때(거절 포함) · 끝날 때 (구독: PlayerDataModel)
        public static event Action<S_ActiveBoostResponse>? ActiveBoostReceived;

        // 부스트 상태 (S_ActiveBoostResponse 수신 시 자동 호출)
        // ※ 거절이어도 나머지 칸은 지금 상태다 — 캐시를 그대로 맞춘다.
        [PacketHandler]
        public static void Handle_S_ActiveBoostResponse(ISession session, S_ActiveBoostResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"부스트 상태 결과={res.Result}, 켜짐={res.ActiveTraitTID}, 남은 횟수={res.RemainingUses}");
            ActiveBoostReceived?.Invoke(res);
        }

        #endregion

        #region 테스트용 (연결 확인) — 추후 필요 없어지면 삭제

        // 에코 응답 — 왕복 연결 테스트용 (S_EchoResponse 수신 시 자동 호출)
        [PacketHandler]
        public static void Handle_S_EchoResponse(ISession session, S_EchoResponse res)
        {
            ClientLogger.Info(ClientLogger.Recv, $"에코 — {res.Message}");
        }

        #endregion
    }
}

#endif
