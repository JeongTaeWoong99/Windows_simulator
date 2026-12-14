using MikaNetwork;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 클라이언트 요청 핸들러. 전부 <b>로직 스레드</b>에서 실행된다.
///
/// <para>
/// "무슨 패킷이 언제 어느 스레드로 들어왔는가"는 패킷 로그(<see cref="PacketLogger"/>)가 이미 남긴다.
/// 여기서는 <b>요청의 내용</b>만 덧붙인다 — 같은 정보를 두 줄로 찍지 않는다.
/// </para>
/// </summary>
public static class ClientPacketHandler
{
    [PacketHandler]
    public static void Handle_C_EchoRequest(ISession session, C_EchoRequest req)
    {
        ServerLog.Debug("에코", $"sid={session.SessionId} \"{req.Message}\"");

        // 응답도 객체로 송신 (직렬화/프레이밍은 SendPacket이 처리)
        session.SendPacket(new S_EchoResponse { Message = req.Message });
    }

    [PacketHandler]
    public static void Handle_C_PingRequest(ISession session, C_PingRequest req)
    {
        session.SendPacket(new S_PongResponse());
    }

    [PacketHandler]
    public static void Handle_C_RaidStatusRequest(ISession session, C_RaidStatusRequest req)
    {
        var user = session.GetUser();
        if (user is not { IsLoggedIn: true })
        {
            session.SendPacket(new S_RaidStatusResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.SendRaidStatus(GameClock.Instance.UtcNow);
    }

    [PacketHandler]
    public static void Handle_C_RaidSavePartyRequest(ISession session, C_RaidSavePartyRequest req)
    {
        var user = session.GetUser();
        if (user is not { IsLoggedIn: true })
        {
            session.SendPacket(new S_RaidSavePartyResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.SaveRaidParty(req.CharacterIds, GameClock.Instance.UtcNow);
    }

    [PacketHandler]
    public static void Handle_C_RaidChallengeRequest(ISession session, C_RaidChallengeRequest req)
    {
        var user = session.GetUser();
        if (user is not { IsLoggedIn: true })
        {
            session.SendPacket(new S_RaidChallengeResponse
            {
                Result = EResultCode.NotLoggedIn, RequestId = req.RequestId, BossTID = req.BossTID,
            });
            return;
        }

        user.ChallengeRaid(req.BossTID, req.RequestId, GameClock.Instance.UtcNow, req.Potions);
    }


    [PacketHandler]
    public static void Handle_C_LoginRequest(ISession session, C_LoginRequest req)
    {
        // 관문이 계정(pid)을 정한다 — 스팀 티켓은 스팀에 확인한 뒤, 개발용 Id는 설정이 허락할 때만(T-207).
        // 그 뒤는 그대로: DB 스레드에서 조회/자동가입 → 로직 스레드에서 User 등록·응답 (LoginRepository.Apply)
        var hasTicket = !string.IsNullOrEmpty(req.SteamTicket);
        ServerLog.Info("로그인", $"요청 {(hasTicket ? "스팀 티켓" : $"Id={req.Id}")} sessionId={session.SessionId}");

        // 스팀 확인은 HTTP를 기다린다 — 로직 스레드를 붙잡지 않게 끝을 기다리지 않는다. 예외만 남긴다.
        _ = LoginGate.Current!.HandleAsync(session, req).ContinueWith(
            t => ServerLog.Error("로그인", $"로그인 처리 예외 sid={session.SessionId}", t.Exception!),
            TaskContinuationOptions.OnlyOnFaulted);
    }

    [PacketHandler]
    public static void Handle_C_AddItemRequest(ISession session, C_AddItemRequest req)
    {
        ServerLog.Debug("아이템", $"지급 요청 ItemId={req.ItemId} 개수={req.Count} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_UpdateItemResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.AddItem(req.ItemId, req.Count);
    }

    [PacketHandler]
    public static void Handle_C_GachaDrawRequest(ISession session, C_GachaDrawRequest req)
    {
        ServerLog.Debug("가챠", $"뽑기 요청 GachaId={req.GachaId} 횟수={req.DrawCount} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_GachaDrawResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        GachaService.Instance.Draw(user, req.GachaId, req.DrawCount);
    }

    /// <summary>치트 — 권한 검사와 실행은 User가 한다. 여기서는 로그인 여부만 본다.</summary>
    [PacketHandler]
    public static void Handle_C_CheatRequest(ISession session, C_CheatRequest req)
    {
        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_CheatResponse { Result = EResultCode.NotLoggedIn, Command = req.Command });
            return;
        }

        user.ExecuteCheat(req, GameClock.Instance.UtcNow);
    }

    /// <summary>
    /// 작업슬롯에 산업·캐릭터를 배치한다.
    /// <b>클라이언트가 요청하는 것은 "배치"뿐이고, 무엇이 몇 개 나오는지는 서버가 정한다.</b>
    /// </summary>
    [PacketHandler]
    public static void Handle_C_WorkStationAssignRequest(ISession session, C_WorkStationAssignRequest req)
    {
        ServerLog.Debug("작업슬롯",
            $"배치 요청 슬롯={req.SlotIndex} 산업={(GameData.IndustryType)req.Industry} Lv{req.IndustryLevel} " +
            $"캐릭터={req.CharacterId} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_WorkStationAssignResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        // 레벨 필드를 채우지 않는 구 클라이언트는 0을 보낸다. 0은 "미지정"으로 보고 기본 레벨로 돌린다 —
        // 우회가 아니다(기본 레벨은 항상 열려 있다). 그 위의 값은 User가 해금 여부를 검증한다.
        var industryLevel = req.IndustryLevel == 0
            ? WorkStationSlot.DefaultIndustryLevel
            : req.IndustryLevel;

        user.AssignWorkStation(req.SlotIndex, (GameData.IndustryType)req.Industry, req.CharacterId,
                               GameClock.Instance.UtcNow, industryLevel);
    }

    /// <summary>아이템 사용 — 지금은 상자 개봉뿐이다. 보유·개수 검증과 지급은 GachaService가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_ItemUseRequest(ISession session, C_ItemUseRequest req)
    {
        ServerLog.Debug("상자", $"요청 ItemTID={req.ItemTID} Count={req.Count} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_ItemUseResponse { Result = EResultCode.NotLoggedIn, ItemTID = req.ItemTID });
            return;
        }

        // 소모품(ItemUseTable에 있는 아이템)이 아니면 상자다 — 상자 검사가 ItemNotUsable로 답한다.
        var now = GameClock.Instance.UtcNow;
        if (user.TryUseConsumable(req.ItemTID, req.Count, req.TargetCharacterId, req.TargetSlotIndexes, now))
        {
            return;
        }

        GachaService.Instance.OpenBox(user, req.ItemTID, req.Count, now);
    }

    /// <summary>슬롯·영약별 자동 사용을 켜거나 끈다.</summary>
    [PacketHandler]
    public static void Handle_C_SlotAutoUseRequest(ISession session, C_SlotAutoUseRequest req)
    {
        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_SlotAutoUseResponse { Result = EResultCode.NotLoggedIn, SlotIndex = req.SlotIndex, ItemTID = req.ItemTID });
            return;
        }

        user.SetSlotAutoUse(req.SlotIndex, req.ItemTID, req.On, GameClock.Instance.UtcNow);
    }

    /// <summary>건물 업그레이드. 상한·골드·자원 판정과 차감은 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_BuildingUpgradeRequest(ISession session, C_BuildingUpgradeRequest req)
    {
        ServerLog.Debug("건물", $"요청 BuildingTID={req.BuildingTID} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_BuildingUpgradeResponse { Result = EResultCode.NotLoggedIn, BuildingTID = req.BuildingTID });
            return;
        }

        user.TryUpgradeBuilding(req.BuildingTID);
    }

    /// <summary>건물 트리 노드(특성) 찍기. 선행·포인트 판정은 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_UserTraitLearnRequest(ISession session, C_UserTraitLearnRequest req)
    {
        ServerLog.Debug("특성", $"요청 UserTraitTID={req.UserTraitTID} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_UserTraitLearnResponse { Result = EResultCode.NotLoggedIn, UserTraitTID = req.UserTraitTID });
            return;
        }

        user.TryLearnTrait(req.UserTraitTID, GameClock.Instance.UtcNow);
    }

    /// <summary>관리소 액티브 부스트를 켠다(T-241). 해금 · 횟수 · 겹침은 User가 본다.</summary>
    [PacketHandler]
    public static void Handle_C_ActiveBoostUseRequest(ISession session, C_ActiveBoostUseRequest req)
    {
        ServerLog.Debug("부스트", $"요청 UserTraitTID={req.UserTraitTID} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_ActiveBoostResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.TryActivateBoost(req.UserTraitTID, GameClock.Instance.UtcNow);
    }

    /// <summary>해금 요청. 조건 판정·차감은 User가 한다 — 클라가 "열 수 있다"고 그렸어도 여기서 다시 검사한다.</summary>
    [PacketHandler]
    public static void Handle_C_UnlockRequest(ISession session, C_UnlockRequest req)
    {
        ServerLog.Debug("해금", $"요청 UnlockTID={req.UnlockTID} 재화={req.Currency} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_UnlockResponse { Result = EResultCode.NotLoggedIn, UnlockTID = req.UnlockTID });
            return;
        }

        user.TryUnlock(req.UnlockTID, (GameData.CurrencyType)req.Currency, GameClock.Instance.UtcNow);
    }

    /// <summary>장비 장착. 보유·칸·종류 검증과 정산 순서는 User가 맡는다.</summary>
    [PacketHandler]
    public static void Handle_C_EquipRequest(ISession session, C_EquipRequest req)
    {
        ServerLog.Debug("장비", $"장착 요청 캐릭터={req.CharacterId} 장비={req.EquipId} 칸={req.Slot} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_EquipResponse { Result = EResultCode.NotLoggedIn, CharacterId = req.CharacterId, Slot = req.Slot });
            return;
        }

        user.TryEquip(req.CharacterId, req.EquipId, (GameData.EquipSlot)req.Slot, GameClock.Instance.UtcNow);
    }

    /// <summary>장비 해제.</summary>
    [PacketHandler]
    public static void Handle_C_UnequipRequest(ISession session, C_UnequipRequest req)
    {
        ServerLog.Debug("장비", $"해제 요청 캐릭터={req.CharacterId} 칸={req.Slot} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_EquipResponse { Result = EResultCode.NotLoggedIn, CharacterId = req.CharacterId, Slot = req.Slot });
            return;
        }

        user.TryUnequip(req.CharacterId, (GameData.EquipSlot)req.Slot, GameClock.Instance.UtcNow);
    }

    /// <summary>인벤토리 칸 자리 이동.</summary>
    [PacketHandler]
    public static void Handle_C_StorageMoveSlotRequest(ISession session, C_StorageMoveSlotRequest req)
    {
        ServerLog.Debug("인벤토리", $"자리 이동 {req.Container}/{req.Tab} {req.FromSlot}→{req.ToSlot} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_StorageSlotsResponse { Result = EResultCode.NotLoggedIn, Container = req.Container, Tab = req.Tab });
            return;
        }

        user.MoveStorageSlot(req.Container, req.Tab, req.FromSlot, req.ToSlot);
    }

    /// <summary>인벤토리 탭 정렬. 서버가 순서를 계산해 격자 전체를 돌려준다.</summary>
    [PacketHandler]
    public static void Handle_C_StorageSortRequest(ISession session, C_StorageSortRequest req)
    {
        ServerLog.Debug("인벤토리", $"정렬 {req.Container}/{req.Tab} {req.SortKey} {req.Order} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_StorageSlotsResponse { Result = EResultCode.NotLoggedIn, Container = req.Container, Tab = req.Tab });
            return;
        }

        user.SortStorage(req.Container, req.Tab, req.SortKey, req.Order);
    }

    /// <summary>인벤토리 ↔ 창고 이동(T-107). 놓은 칸이 비었으면 이동, 차 있으면 스왑.</summary>
    [PacketHandler]
    public static void Handle_C_WarehouseTransferRequest(ISession session, C_WarehouseTransferRequest req)
    {
        ServerLog.Debug("창고", $"이동 {req.From}/{req.Tab} {req.FromSlot}→{req.ToSlot} x{req.Count} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_WarehouseTransferResponse { Result = EResultCode.NotLoggedIn, Tab = req.Tab });
            return;
        }

        user.TransferWarehouse(req.From, req.Tab, req.FromSlot, req.ToSlot, req.Count);
    }

    /// <summary>한 보관함 안의 같은 자원 칸 합치기(T-175). 칸 순서는 바꾸지 않는다.</summary>
    [PacketHandler]
    public static void Handle_C_StorageMergeRequest(ISession session, C_StorageMergeRequest req)
    {
        ServerLog.Debug("인벤토리", $"합치기 {req.Container} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_StorageSlotsResponse { Result = EResultCode.NotLoggedIn, Container = req.Container, Tab = req.Tab });
            return;
        }

        user.MergeStorage(req.Container, req.Tab);
    }

    /// <summary>창고에 이미 있는 자원만 인벤토리에서 창고로 쌓는다(T-175).</summary>
    [PacketHandler]
    public static void Handle_C_WarehouseStackRequest(ISession session, C_WarehouseStackRequest req)
    {
        ServerLog.Debug("창고", $"창고에 쌓기 sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_WarehouseTransferResponse { Result = EResultCode.NotLoggedIn, Tab = EStorageTab.Resource });
            return;
        }

        user.StackToWarehouse();
    }

    /// <summary>큐브 사용. 보유·착용 검증은 User가 맡는다.</summary>
    [PacketHandler]
    public static void Handle_C_EquipEnchantRequest(ISession session, C_EquipEnchantRequest req)
    {
        ServerLog.Debug("인챈트", $"요청 장비={req.EquipId} 큐브={req.ItemTid} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_EquipEnchantResponse { Result = EResultCode.NotLoggedIn, EquipId = req.EquipId });
            return;
        }

        user.TryEnchant(req.EquipId, req.ItemTid);
    }

    [PacketHandler]
    public static void Handle_C_EquipEnchantChooseRequest(ISession session, C_EquipEnchantChooseRequest req)
    {
        ServerLog.Debug("인챈트", $"고르기 요청 장비={req.EquipId} 새 값={req.KeepNew} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_EquipEnchantChooseResponse { Result = EResultCode.NotLoggedIn, EquipId = req.EquipId, KeepNew = req.KeepNew });
            return;
        }

        user.TryChooseEnchant(req.EquipId, req.KeepNew);
    }

    /// <summary>골드 상점에서 산다(#78). <b>가격은 서버가 정한다</b> — 클라이언트는 품목과 개수만 보낸다.</summary>
    [PacketHandler]
    public static void Handle_C_ShopBuyRequest(ISession session, C_ShopBuyRequest req)
    {
        ServerLog.Debug("상점", $"구매 요청 ShopTID={req.ShopTID} Count={req.Count} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_ShopBuyResponse { Result = EResultCode.NotLoggedIn, ShopTID = req.ShopTID });
            return;
        }

        ShopService.Instance.Buy(user, req.ShopTID, req.Count);
    }

    /// <summary>
    /// 아이템을 즉시 판매한다. <b>가격은 서버가 정한다</b> — 클라이언트는 무엇을 몇 개 팔지만 보낸다.
    /// </summary>
    [PacketHandler]
    public static void Handle_C_ItemSellRequest(ISession session, C_ItemSellRequest req)
    {
        ServerLog.Debug("상점", $"판매 요청 종류={req.Items?.Count ?? 0} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_ItemSellResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        ShopService.Instance.Sell(user, req.Items);
    }

    /// <summary>인벤토리 아티팩트 즉시 판매(T-181). 가격은 서버가 정한다.</summary>
    [PacketHandler]
    public static void Handle_C_ArtifactSellRequest(ISession session, C_ArtifactSellRequest req)
    {
        ServerLog.Debug("상점", $"아티팩트 판매 요청 종류={req.Artifacts?.Count ?? 0} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_ArtifactSellResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.TrySellArtifacts(req.Artifacts ?? new List<ArtifactInfo>());
    }

    /// <summary>인벤토리의 아티팩트 1개를 도감에 장착한다(T-181).</summary>
    [PacketHandler]
    public static void Handle_C_ArtifactEquipRequest(ISession session, C_ArtifactEquipRequest req)
    {
        ServerLog.Debug("아티팩트", $"장착 요청 번호={req.ArtifactTid} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_ArtifactEquipResponse { Result = EResultCode.NotLoggedIn, ArtifactTid = req.ArtifactTid });
            return;
        }

        user.TryEquipArtifact(req.ArtifactTid, GameClock.Instance.UtcNow);
    }

    /// <summary>캐릭터·장비 개체 판매. 보유·착용·배치 검증은 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_EntitySellRequest(ISession session, C_EntitySellRequest req)
    {
        ServerLog.Debug("상점", $"개체 판매 요청 캐릭터={req.CharacterIds?.Count ?? 0} 장비={req.EquipIds?.Count ?? 0} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_EntitySellResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.TrySellEntities(req.CharacterIds ?? new List<long>(), req.EquipIds ?? new List<long>());
    }

    /// <summary>분해 — 장비 · 아티팩트를 재료로 바꾼다. 보유·착용·칸 검증은 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_EquipDisassembleRequest(ISession session, C_EquipDisassembleRequest req)
    {
        ServerLog.Debug("분해", $"분해 요청 장비={req.EquipIds?.Count ?? 0} 아티팩트={req.Artifacts?.Count ?? 0} sid={session.SessionId}");

        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_EquipDisassembleResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.TryDisassemble(req.EquipIds ?? new List<long>(), req.Artifacts ?? new List<ArtifactInfo>());
    }

    /// <summary>응축 — 같은 캐릭터 재료로 ★을 올린다. 검증·차감은 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_CharacterCondenseRequest(ISession session, C_CharacterCondenseRequest req)
    {
        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_CharacterCondenseResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.TryCondenseCharacter(req.CharacterId, req.MaterialIds ?? new List<long>(), GameClock.Instance.UtcNow);
    }

    /// <summary>캐릭터·장비 잠금 켜기/끄기(T-137). 검증은 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_EntityLockRequest(ISession session, C_EntityLockRequest req)
    {
        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_EntityLockResponse { Result = EResultCode.NotLoggedIn, Target = req.Target, Id = req.Id });
            return;
        }

        user.TrySetLock(req.Target, req.Id, req.Locked);
    }

    /// <summary>우편 수령. MailId = 0이면 모두 받기. 창고 검사·지급은 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_MailClaimRequest(ISession session, C_MailClaimRequest req)
    {
        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_MailClaimResponse { Result = EResultCode.NotLoggedIn });
            return;
        }

        user.TryClaimMail(req.MailId, GameClock.Instance.UtcNow);
    }

    /// <summary>받은 우편 삭제. 안 받은 우편은 거절한다.</summary>
    [PacketHandler]
    public static void Handle_C_MailDeleteRequest(ISession session, C_MailDeleteRequest req)
    {
        var user = session.GetUser();
        if (user == null)
        {
            session.SendPacket(new S_MailDeleteResponse { Result = EResultCode.NotLoggedIn, MailId = req.MailId });
            return;
        }

        user.TryDeleteMail(req.MailId);
    }
    internal static EResultCode CheckAuctionAccess(User? user)
    {
        if (user is null)
        {
            return EResultCode.NotLoggedIn;
        }

        if (user.AccountLevel < GameData.Constants.AuctionMinAccountLevel)
        {
            return EResultCode.AuctionAccountLevelLocked;
        }

        return EResultCode.Ok;
    }

    private static User? GetAuctionUser(ISession session, out EResultCode result)
    {
        var user = session.GetUser();
        result = CheckAuctionAccess(user);
        return result == EResultCode.Ok ? user : null;
    }

    [PacketHandler]
    public static void Handle_C_AuctionSearchRequest(ISession session, C_AuctionSearchRequest req)
    {
        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_AuctionSearchResponse { Result = result });
            return;
        }

        user.TrySearchAuction(req, GameClock.Instance.UtcNow);
    }

    [PacketHandler]
    public static void Handle_C_AuctionRegisterRequest(ISession session, C_AuctionRegisterRequest req)
    {
        ServerLog.Debug("경매", $"등록 요청 {req.Kind} TID {req.ItemTid}×{req.Count} 장비 {req.EquipId} 캐릭터 {req.CharacterId} 단가 {req.UnitPrice} sid={session.SessionId}");

        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_AuctionRegisterResponse { Result = result });
            return;
        }

        user.TryRegisterAuction(req.Kind, req.ItemTid, req.Count, req.EquipId, req.UnitPrice, GameClock.Instance.UtcNow, req.CharacterId);
    }

    [PacketHandler]
    public static void Handle_C_AuctionBuyRequest(ISession session, C_AuctionBuyRequest req)
    {
        ServerLog.Debug("경매", $"구매 요청 매물 {req.ListingId} 총액 {req.ExpectedTotalPrice} sid={session.SessionId}");

        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_AuctionBuyResponse { Result = result, ListingId = req.ListingId });
            return;
        }

        user.TryBuyAuction(req.ListingId, req.ExpectedTotalPrice, GameClock.Instance.UtcNow);
    }

    [PacketHandler]
    public static void Handle_C_AuctionCancelRequest(ISession session, C_AuctionCancelRequest req)
    {
        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_AuctionCancelResponse { Result = result, ListingId = req.ListingId });
            return;
        }

        user.TryCancelAuction(req.ListingId);
    }

    [PacketHandler]
    public static void Handle_C_AuctionMyListingsRequest(ISession session, C_AuctionMyListingsRequest req)
    {
        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_AuctionMyListingsResponse { Result = result });
            return;
        }

        user.TryGetMyAuctionListings();
    }
    [PacketHandler]
    public static void Handle_C_MarketItemsRequest(ISession session, C_MarketItemsRequest req)
    {
        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_MarketItemsResponse { Result = result });
            return;
        }

        user.TryGetMarketItems(req.Category, req.Tids, GameClock.Instance.UtcNow, req.Kind);
    }

    [PacketHandler]
    public static void Handle_C_MarketPriceRequest(ISession session, C_MarketPriceRequest req)
    {
        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_MarketPriceResponse { Result = result, Tid = req.Tid });
            return;
        }

        user.TryGetMarketPrice(req.Tid, GameClock.Instance.UtcNow, req.Kind);
    }

    /// <summary>거래 기록(완료 탭). 빈도 제한·조회는 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_AuctionHistoryRequest(ISession session, C_AuctionHistoryRequest req)
    {
        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_AuctionHistoryResponse { Result = result });
            return;
        }

        user.TryGetAuctionHistory(req, GameClock.Instance.UtcNow);
    }

    /// <summary>일별 시세(시세 탭 그래프). 빈도 제한·중계는 User가 한다.</summary>
    [PacketHandler]
    public static void Handle_C_MarketPriceHistoryRequest(ISession session, C_MarketPriceHistoryRequest req)
    {
        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_MarketPriceHistoryResponse { Result = result, Kind = req.Kind, Tid = req.Tid });
            return;
        }

        user.TryGetMarketPriceHistory(req.Tid, GameClock.Instance.UtcNow, req.Kind);
    }

    [PacketHandler]
    public static void Handle_C_MarketBuyRequest(ISession session, C_MarketBuyRequest req)
    {
        ServerLog.Debug("경매", $"거래소 구매 요청 TID {req.Tid}×{req.Count} 상한 {req.MaxUnitPrice} sid={session.SessionId}");

        var user = GetAuctionUser(session, out var result);
        if (user == null)
        {
            session.SendPacket(new S_MarketBuyResponse { Result = result, Tid = req.Tid, Count = req.Count });
            return;
        }

        user.TryBuyMarket(req.Tid, req.Count, req.MaxUnitPrice, GameClock.Instance.UtcNow, req.Kind);
    }
}
