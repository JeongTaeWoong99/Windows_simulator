namespace MikaProtocol
{
    /// <summary>
    /// 요청 1:1 응답 패킷의 처리 결과. 응답 패킷의 <b>첫 프로퍼티</b>로 들어간다.
    /// <b>Ok가 아니면 그 응답의 payload는 전부 null</b>이다 — 클라이언트는 읽지 않는다.
    /// 서버 푸시 패킷(스냅샷·채취 결과 등)에는 넣지 않는다(실패 개념이 없다).
    /// 값 대역: 1~99 공통 / 100~ 가챠 / 200~ 작업슬롯 / 300~ 상점. 도메인이 늘면 대역을 이어서 판다.
    /// </summary>
    public enum EResultCode : ushort
    {
        Ok = 0,

        // ── 1~99: 공통 ──
        NotLoggedIn     = 1,    // 로그인(User 생성) 전에 보낸 요청
        AlreadyLoggedIn = 2,    // 이미 로그인된 세션이 로그인을 다시 요청
        Banned          = 3,    // 밴된 계정 — 서버가 세션을 끊는다
        Deleted         = 4,    // 삭제된 계정 — 서버가 세션을 끊는다
        DbError         = 5,    // 로그인 중 DB 작업 실패 — 서버가 세션을 끊는다. 재접속하면 된다
        SteamAuthFailed  = 6,   // 스팀 티켓이 없거나·틀렸거나·만료됐다 — 새 티켓으로 다시 로그인한다 (T-207)
        SteamUnavailable = 7,   // 스팀 확인 서버에 닿지 못했다(시간 초과·서버 설정) — 잠시 뒤 다시 시도한다 (T-207)

        // ── 100~: 가챠 ──
        InvalidDrawCount   = 100, // 허용되지 않는 뽑기 횟수 (1·10만 허용)
        InvalidGachaId     = 101, // 존재하지 않는 가챠 풀
        NotEnoughCurrency  = 102, // 비용을 낼 재화가 모자람 — 아무것도 지급하지 않는다
        StorageFull        = 103, // 인벤토리 칸(자원 종류·캐릭터·장비 각 50)이 모자람 — 뽑기·상자 개봉 모두. 아무것도 바꾸지 않는다

        // ── 200~: 작업슬롯 ──
        InvalidSlotIndex    = 200, // 보유하지 않은 슬롯 번호
        CharacterNotOwned   = 201, // 미보유 캐릭터 배치 시도
        NoAptitude          = 202, // 해당 산업 적성이 0인 캐릭터 배치 시도
        IndustryLevelLocked = 203, // 해금하지 않은(또는 범위 밖) 산업 레벨 배치 시도

        // ── 300~: 상점 ──
        InvalidSellRequest = 300, // 빈 목록·수량 0 이하·존재하지 않는 아이템
        NotEnoughItem      = 301, // 보유량보다 많이 팔려는(열려는) 시도
        ItemNotUsable      = 302, // 쓸 수 없는 아이템 (상자가 아님 · 테이블에 없음)
        InvalidUseCount    = 303, // 한 번에 쓰는 개수가 1~99 밖
        SellEquipWorn      = 304, // 착용 중인 장비 판매 — 벗겨야 판다
        SellCharacterBusy  = 305, // 슬롯에 배치됐거나 장비를 낀 캐릭터 판매 — 빼고·벗겨야 판다
        SellLastCharacter  = 306, // 캐릭터를 하나도 남기지 않는 판매
        InvalidShopRequest = 307, // 상점 — ShopTable에 없는 품목 · 개수가 1~50 밖. 골드 부족은 NotEnoughCurrency · 칸 부족은 StorageFull

        // ── 400~: 치트 ──
        NoPermission        = 400, // admin_level이 0인 유저의 치트 요청 — 아무것도 바꾸지 않는다
        InvalidCheatCommand = 401, // 정의되지 않은 명령
        InvalidCheatArgs    = 402, // 인자 범위·존재 검사 실패 (없는 TID, 0 이하 수량 등)

        // ── 500~: 해금 ──
        InvalidUnlockTID = 500, // UnlockTable에 없는 TID
        AlreadyUnlocked  = 501, // 이미 열린 해금을 다시 요청
        UnlockLocked     = 502, // 선행 미충족 · 계정 레벨 미달 · 이 해금에 없는 재화 선택. 골드 부족은 NotEnoughCurrency

        // ── 600~: 장비 ──
        EquipNotOwned      = 600, // 미보유 장비 개체
        InvalidEquipSlot   = 601, // None·범위 밖 칸
        EquipKindMismatch  = 602, // 종류가 칸에 맞지 않음 (무기를 보석 칸에 등)
        EquipSlotEmpty     = 603, // 해제할 장비가 없는 칸
        EquipLevelTooLow   = 604, // 캐릭터 레벨이 아이템 레벨보다 낮다 (T-200)

        // ── 610~: 인챈트 ──
        EnchantItemNotOwned  = 610, // 큐브 미보유. 611~613은 옛 인챈트(부여·재롤·확장)의 퇴역 번호다
        EnchantEquipped      = 614, // 착용 중 — 벗겨야 큐브를 쓸 수 있다
        EnchantPending       = 615, // 상급 큐브 결과를 고르기 전 — 장착·큐브·판매·경매 등록 불가
        EnchantNoPending     = 616, // 고를 보류 결과가 없다

        // ── 700~: 캐릭터 ── 700·701은 옛 적성 포인트(NoAptitudePoint·AptitudeAtCap)의 결번이다 — 2026-10-06 철거(이슈 #35)
        CondenseInvalidRequest = 702, // 재료가 없거나 · 겹치거나 · 대상 자신이 재료에 섞였다
        CondenseTidMismatch    = 703, // 대상과 다른 캐릭터가 재료에 섞였다
        CondenseMaterialBusy   = 704, // 슬롯에 배치됐거나 장비를 낀 재료 — 빼고·벗겨야 녹인다
        CondenseMaxStar        = 705, // 이미 최고 ★ — 아무것도 바꾸지 않는다

        // ── 800~: 특성 ──
        InvalidUserTraitTID = 800, // UserTraitTable에 없는 TID. 최대 레벨 → TraitMaxLevel · 앞 노드 미완 → TraitPrerequisite
        NotEnoughTraitPoint = 801, // 그 건물의 남은 포인트(건물 레벨 − 찍은 노드)가 비용보다 적다 — 아무것도 바꾸지 않는다
        TraitOnlyUnlock     = 802, // (쓰지 않음) 특성이 해금 노드이던 시절의 값 — 번호는 결번으로 남긴다
        TraitMaxLevel       = 803, // 이미 최대 레벨 — 아무것도 바꾸지 않는다
        TraitPrerequisite   = 804, // 앞 노드(RequiredTraitTIDs)를 최대 레벨까지 찍지 않았다 (T-183)

        // ── 900~: 우편 ── 창고가 모자라 못 받으면 StorageFull(103)
        MailNotFound       = 900, // 없는(남의) 우편
        MailAlreadyClaimed = 901, // 이미 받은 우편을 다시 받으려 했다
        MailNotClaimed     = 902, // 안 받은 우편을 지우려 했다 — 보상을 실수로 버리지 않게 막는다

        // ── 1000~: 경매 ── 골드 부족은 NotEnoughCurrency(102) · 보유 부족은 NotEnoughItem(301) · 미보유 장비는 EquipNotOwned(600)
        AuctionUnavailable     = 1000, // 경매장에 닿지 않는다(점검·장애) 또는 로그인 직후 준비 전 — 아무것도 바뀌지 않았다
        AuctionInvalidRequest  = 1001, // 종류·수량·TID가 잘못됐다
        AuctionPriceOutOfBand  = 1002, // 단가가 가격 밴드(하한 BasePrice ~ 상한) 밖
        AuctionListingLimit    = 1003, // 판매 중 매물이 상한에 닿았다
        AuctionEquipped        = 1004, // 착용 중인 장비 — 벗겨야 올릴 수 있다
        AuctionNotFound        = 1005, // 없는 매물
        AuctionInProgress      = 1006, // 다른 유저가 구매 중 — 그쪽이 실패하면 다시 풀릴 수 있다
        AuctionSoldOut         = 1007, // 이미 팔렸다
        AuctionClosed          = 1008, // 취소·만료된 매물
        AuctionPriceChanged    = 1009, // 본 가격과 지금 가격이 다르다 — 다시 검색한다
        AuctionOwnListing      = 1010, // 자기 매물은 살 수 없다
        AuctionNotOwner        = 1011, // 남의 매물은 취소할 수 없다
        AuctionTooManyRequests = 1012, // 검색이 너무 잦다 — 잠시 뒤 다시
        MarketNotEnough        = 1013, // 거래소 — 단가 상한 안에서 원하는 수량을 다 채울 수 없다(누가 먼저 샀거나 가격이 올랐다). 아무것도 사지 않았다
        AuctionCharacterBusy   = 1014, // 슬롯에 배치됐거나 장비를 낀 캐릭터 — 빼고·벗겨야 올릴 수 있다
        AuctionLastCharacter   = 1015, // 캐릭터를 하나도 남기지 않는 등록
        AuctionSearchNoCondition = 1016, // 종류도 TID(이름)도 없는 검색 — 판매 중 전부를 훑는다. 종류를 고르거나 이름을 넣어야 한다
        AuctionAccountLevelLocked = 1017, // 거래소 개방 계정 레벨에 아직 도달하지 않았다
        AuctionNotTradable     = 1018, // 거래 불가 아티팩트(ArtifactTable.Tradable = false) — 즉시 판매·분해는 된다 (T-221)

        // ── 1100~: 인벤토리 칸 (T-058) ──
        StorageSlotOutOfRange = 1100, // 칸 번호가 격자 칸 수 밖
        StorageSlotEmpty      = 1101, // 자리 이동의 출발 칸이 비어 있음
        InvalidStorageSortKey = 1102, // 그 탭에 쓸 수 없는 정렬 기준 (캐릭터·장비 탭의 수량순)
        StorageSlotPending    = 1103, // 도착 칸이 지급 대기(뽑기·우편 수령 응답 전)로 예약돼 있음 — 잠시 뒤 다시
        StorageEntityBusy     = 1104, // 창고로 못 보낸다 — 배치 중 캐릭터 · 장비를 입은 캐릭터 · 장착 중 장비
        WarehousePartialSwap  = 1105, // 다른 자원 칸에 일부 수량을 놓았다 — 스왑은 전량일 때만
        StorageOverMaxStack   = 1106, // 합치면 그 자원의 최대 수량(ItemTable.MaxStack)을 넘는다
        StorageSlotArtifact   = 1107, // 도착 칸에 아티팩트가 있다 — 아티팩트는 창고에 못 가 맞바꿀 수 없다 (T-188)

        // ── 1200~: 잠금 (T-137) ── 미보유는 CharacterNotOwned(201) · EquipNotOwned(600)
        EntityLocked      = 1200, // 잠긴 개체 — 판매·경매 등록·응축 재료로 쓸 수 없다. 아무것도 바꾸지 않았다
        InvalidLockTarget = 1201, // 잠글 수 없는 대상 — 없는 대상 종류 · 아이템 테이블에 없는 자원 TID · 아티팩트 표에 없는 번호

        // ── 1300~: 분해 (T-131) ── 미보유 EquipNotOwned(600) · 잠김 EntityLocked(1200) · 고르기 전 EnchantPending(615) · 재료 칸 부족 StorageFull(103)
        InvalidDisassembleRequest = 1300, // 빈 목록 · 중복 장비
        DisassembleEquipWorn      = 1301, // 착용 중인 장비 — 벗겨야 분해한다

        // ── 1400~: 아티팩트 도감 (T-181) ── 인벤토리에 없으면 NotEnoughItem · 표에 없는 번호 InvalidArtifact
        ArtifactAlreadyEquipped = 1400, // 그 번호는 이미 도감에 장착했다 — 남는 것은 판매·거래소로
        // 1401은 옛 켜고 끄기 거절(ArtifactNotEquipped)의 결번이다 — 2026-11-20 철거(이슈 #90)
        InvalidArtifact         = 1402, // ArtifactTable에 없는 번호 · 빈 목록 · 0개 이하

        // ── 1500~: 건물 (T-183) ── 골드 부족은 NotEnoughCurrency(102) · 자원 부족은 NotEnoughItem(301)
        InvalidBuildingTID      = 1500, // BuildingTable에 없는 건물
        BuildingMaxLevel        = 1501, // 이미 최대 레벨 — 아무것도 바꾸지 않는다
        BuildingAccountLevelCap = 1502, // 다음 레벨이 계정 레벨을 넘는다 — 건물 레벨의 상한은 계정 레벨이다

        // ── 1600~: 소모품 사용 (T-195) ── 개수는 InvalidUseCount(303) · 보유 부족은 NotEnoughItem(301)
        InvalidUseTarget  = 1600, // 대상이 없거나 잘못됐다 — 미보유 캐릭터 · 없는 슬롯 · 슬롯 수가 0개이거나 SlotCount 초과 · 중복
        UseTargetIdle     = 1601, // 보물 지도 — 돌고 있지 않은(산업·캐릭터가 없는) 슬롯
        CharacterMaxLevel = 1602, // 성장의 비약 — 이미 만렙
        NothingToReset    = 1603, // 망각의 묘약 — 기본 레벨보다 올린 노드가 하나도 없다
        NotAutoUsable     = 1604, // 자동 사용 대상인 신속·풍요의 영약이 아니다
        RaidOnlyItem      = 1605, // 레이드 물약 — 인벤토리에서 직접 쓸 수 없다, 레이드 도전에 가져간다 (T-221)
        // 1605는 이전 자동 사용 보관 칸 한도 오류의 결번이다.

        // ── 1700~: 레이드 ──
        InvalidRaidBossTID    = 1700, // 등록되지 않은 보스
        InvalidRaidParty      = 1701, // 인원 범위·중복 등 편성 오류
        RaidCharacterBusy     = 1702, // 작업슬롯에 배치된 캐릭터
        NotEnoughRaidTicket   = 1703, // 남은 도전권 없음
        InvalidRaidRequestId  = 1704, // 비어 있거나 다른 도전에 이미 사용한 요청 ID
        RaidInProgress        = 1705, // 이전 레이드 요청의 저장이 진행 중
        InvalidRaidPotion     = 1706, // 레이드 물약이 아니거나 개수 0 이하 · 같은 물약 중복 (T-221)
        RaidPotionOverCap     = 1707, // 가져갈 물약 합계가 상한(기본 + 숙소 물약 주머니)을 넘는다 (T-221)

        // ── 1800~: 관리소 액티브 부스트 (T-240) ──
        InvalidActiveBoost      = 1800, // 부스트 노드가 아닌 TID
        ActiveBoostLocked       = 1801, // 그 부스트 노드가 Lv0 — 관리소 트리에서 Lv1을 찍어야 열린다
        ActiveBoostRunning      = 1802, // 다른 부스트가 켜져 있다 — 한 번에 하나만
        NotEnoughActiveBoostUse = 1803, // 오늘 횟수를 다 썼다 — 한국시간 00시에 돌아온다
    }

    public enum ERaidBattleOutcome : byte
    {
        None             = 0,
        Victory          = 1,
        PartyDefeated    = 2,
        TimeLimitReached = 3,
    }

    // 지불 재화 선택. GameData.CurrencyType(Enum.xlsx)과 이름·값이 1:1이어야 한다 —
    // 서버가 byte 캐스팅으로 그대로 옮긴다(PacketEnumTest가 어긋남을 잡는다).
    public enum ECurrencyType : byte
    {
        None = 0,

        Gold = 1,
    }

    // 장비 칸. GameData.EquipSlot(Enum.xlsx)과 이름·값이 1:1이어야 한다 — 서버가 byte 캐스팅으로 옮기고 DB에 저장한다.
    public enum EEquipSlot : byte
    {
        None       = 0,

        Weapon     = 1,
        Accessory1 = 2,
        Accessory2 = 3,
        Gem        = 4,
    }

    /// <summary>
    /// 치트 명령. 문자열 파싱 대신 enum이다 — 오타가 컴파일에서 잡힌다. <b>뒤에만 추가한다.</b>
    /// 인자 의미와 거절 조건은 <c>Server/docs/치트.md</c> 2장.
    /// </summary>
    public enum ECheatCommand : byte
    {
        None             = 0,
        GiveGold         = 1,  // Arg1 = 금액 (음수면 차감)
        // 2 = GiveDia — 다이아 폐지(2026-09-28, #41). 번호는 재사용하지 않는다
        GiveItem         = 3,  // Arg1 = ItemTID · Arg2 = 개수
        GiveCharacter    = 4,  // Arg1 = CharacterTID · Arg2 = 장수 (1~10)
        GiveCharacterExp = 5,  // Arg1 = CharacterId(개체) · Arg2 = 경험치
        Settle           = 6,  // 작업슬롯 판정을 Arg1회 앞당겨 정산 (0이면 1회)
        Unlock           = 7,  // Arg1 = UnlockTID — 조건·차감 없이 연다(GrantUnlock)
        GiveEquip        = 8,  // Arg1 = EquipTID — 개체 1개 지급, 창고 첫 빈 칸
        GiveAccountExp   = 9,  // Arg1 = 계정 경험치 — 레벨업까지 실제 경로와 같다
        SendMail         = 10, // Arg1 = MailTemplateTID · Arg2 = 받는 UID(0이면 전체 우편 — 템플릿의 PeriodDays 동안)
        SetTraitLevel    = 11, // Arg1 = UserTraitTID(0이면 전 특성) · Arg2 = 레벨 — 조건·포인트 없이 정한다. 기본~최대로 자른다
        AdvanceTime      = 12, // Arg1 = 넘길 초 (> 0, 누적) — 서버 전체의 게임 시계를 앞으로. 채취는 쌓이지 않는다
        ResetTime        = 13, // 게임 시계 오프셋을 0으로 — 미래 시각으로 저장된 데이터는 남는다
        SetCondenseCount = 14, // Arg1 = CharacterId(개체) · Arg2 = 응축 누적 재료 수 — 재료 없이 정한다. 0~최고 ★ 기준으로 자른다
        SetGatherSpeed   = 15, // Arg1 = 채취 전역 배수 천분율 (1000 = ×1.0) — 서버 전체 · 저장 안 함(재시작하면 ×1.0)
        SeedAuctionListings = 16, // Arg1 = 더미 매물 개수 (0이면 더미 매물 전부 삭제) · Arg2 = 0 전체 섞기 · 1~4 그 종류만(EAuctionKind) · 그 밖 = 그 ItemTID 하나 (T-204)
        SetBuildingLevel = 17, // Arg1 = BuildingTID(0이면 전 건물) · Arg2 = 레벨 — 계정 상한·비용 없이 정한다. 0~최대로 자른다
        GiveAllCharacters = 18, // 인자 없음 — CharacterTable 전 종류 1장씩 · 창고 → 인벤토리 → 우편 (T-190)
        GiveArtifact     = 19, // Arg1 = ArtifactTID · Arg2 = 개수 (1~칸 하나 상한) — 아티팩트 칸, 없으면 우편 (T-198)
        SimulateBoxOpen  = 20, // Arg1 = 상자 ItemTID · Arg2 = 개수 — 추첨만 하고 지급·차감하지 않는다
        SetCharacterLevel = 21, // Arg1 = CharacterId(0이면 전체) · Arg2 = 레벨 — 해당 레벨의 경험치 0
        ClearItems       = 22, // Arg1 = 0 전체·1 자원·2 장비·3 캐릭터 · Arg2 = 0 인벤토리·1 창고·2 둘 다
        SimulateRaid     = 23, // Arg1 = BossTID · Arg2 = RaidSkillTID(0이면 보스 데이터의 스킬) — 저장된 편성으로 계산만 한다 (T-220)
    }

    public enum EItemChangeKind : byte
    {
        None = 0,
        Add = 1,
        Update = 2,
        Remove = 3,
    }

    // 배치·적성의 대상이 되는 1차 산업. GameData.IndustryType(Enum.xlsx)과 이름·값이 1:1이어야 한다 —
    // 서버가 byte 캐스팅으로 그대로 실어 보낸다(PacketEnumTest가 어긋남을 잡는다).
    public enum EIndustryType : byte
    {
        None = 0,   // 미지정 — 빈 슬롯·배치 해제

        Farming = 1,
        Excavation = 2,
        Mining  = 3,
        Logging = 4,
        Hunting = 5,
    }

    // 가챠 보상이 무엇인지. GameData.GachaRewardType(Enum.xlsx)과 이름·값이 1:1이어야 한다 —
    // 서버가 byte 캐스팅으로 그대로 실어 보낸다(PacketEnumTest가 어긋남을 잡는다).
    public enum EGachaRewardType : byte
    {
        None = 0,

        Item      = 1,   // GachaRewardInfo.ItemId를 읽는다
        Character = 2,   // GachaRewardInfo.CharacterTid를 읽는다
        Equip     = 3,   // GachaRewardInfo.EquipTid를 읽는다
        Gold      = 4,   // GachaRewardInfo.Count가 골드 양이다 (상자 전용)
        Artifact  = 5,   // GachaRewardInfo.ArtifactTid를 읽는다 (유물 감정 전용 — 아티팩트 칸(인벤토리 장비 탭)으로 · T-181)
    }

    // 아이템 등급(전역 공통). GameData.GlobalRarity(Enum.xlsx)와 값이 1:1이어야 한다 —
    // 서버가 테이블 값을 byte 캐스팅으로 그대로 실어 보내기 때문이다.
    public enum EGlobalRarity : byte
    {
        None = 0,
        Common = 1,
        Uncommon = 2,
        Rare = 3,
        Epic = 4,
        Legendary = 5,
        Mythic = 6,
        Special = 7,
    }

    // 경매 매물 종류. 경매장 서버(auction.proto의 kind)와 값이 같아야 한다.
    public enum EAuctionKind : byte
    {
        None  = 0,
        Item  = 1,   // 자원(스택) — 매물은 통째로만 팔린다
        Equip = 2,   // 장비 개체 — 인챈트까지 그대로 넘어간다
        Character = 3,   // 캐릭터 개체 — 레벨·경험치·찍은 적성까지 그대로 넘어간다
        Artifact  = 4,   // 아티팩트(스택) — 아티팩트 칸(인벤토리 장비 탭)에서 빠져 거래소에서 수량으로 팔린다 (T-152 · T-181)
    }

    // 진행 중 매물의 상태. 경매장 서버(auction.proto의 ListingState)와 값이 같아야 한다.
    public enum EAuctionListingState : byte
    {
        None     = 0,
        Listed   = 1,
        Reserved = 2,   // 누군가 구매 중 — 취소할 수 없다
    }

    /// <summary>보관함. 칸 격자는 보관함 × 탭이다.</summary>
    public enum EContainer : byte
    {
        Inventory = 0,
        Warehouse = 1,   // 창고 (T-107)
    }

    public enum EStorageTab : byte
    {
        Resource  = 0,
        Character = 1,
        Equip     = 2,
        Artifact  = 3,   // 아티팩트 스택(T-181) — 인벤토리에만 있다. 칸 키는 아티팩트 번호(ArtifactTID)
    }

    /// <summary>정렬 기준. 서버 StorageSortKey와 이름·값이 같아야 한다(PacketEnumTest).</summary>
    public enum EStorageSortKey : byte
    {
        Rarity = 0,
        Name   = 1,
        Count  = 2,   // 자원 탭만
    }

    // 경매 검색 정렬 (T-155). 같은 값이면 매물 ID 순이다.
    public enum EAuctionSort : byte
    {
        PriceAsc    = 0,   // 단가 낮은순 (기본)
        PriceDesc   = 1,   // 단가 높은순
        ExpiresSoon = 2,   // 마감 임박순
        RarityDesc  = 3,   // 등급 높은순
        AttrDesc    = 4,   // 속성 큰 순 — SortAttr (작업속도 · 레벨 …)
    }

    // 경매 매물의 검색용 수치 속성 (T-155). 메인이 등록 때 계산해 싣는다 — 경매장은 숫자로만 비교한다. 없으면 0으로 본다.
    // 값은 경매장 DB에 남으니 바꾸지 않는다 — 뒤에만 더한다.
    public enum EAuctionAttr : int
    {
        None = 0,

        // 장비
        EquipIndustry       = 1,   // 장비의 산업(EIndustryType). 0 = 전 산업
        EquipSpeed          = 2,   // 작업속도 천분율 = 기본 + 인챈트 속도 옵션 합 (산업 한정 옵션도 더한다)
        EnchantSpeed        = 3,   // 인챈트 속도 옵션 합(천분율)
        EnchantCharacterExp = 4,   // 인챈트 경험치 옵션 합(천분율)

        // 캐릭터
        CharacterLevel = 10,
        CharacterStar  = 11,
        AptitudeFarming    = 21,   // 산업별 적성 = 20 + EIndustryType
        AptitudeExcavation = 22,
        AptitudeMining     = 23,
        AptitudeLogging    = 24,
        AptitudeHunting    = 25,
    }

    // 거래 기록 구분 (T-156 · 경매장 완료 탭). 값은 DB(t_auction_history.type)에 남으니 바꾸지 않는다.
    public enum EAuctionHistoryType : byte
    {
        None      = 0,   // 요청에서는 "전부"
        Sold      = 1,   // 판매 완료 — Amount = 받은 대금(수수료 뺀), Fee = 수수료
        Bought    = 2,   // 구매 완료 — Amount = 낸 금액
        Expired   = 3,   // 기간 만료 — Amount = 돌려받은 등록비
        Cancelled = 4,   // 취소 — 등록비는 돌려받지 않는다(Amount 0)
        Returned  = 5,   // 반환 — 경매장이 거부했거나 잃어버린 매물(드물다). Amount = 돌려받은 등록비
    }

    // 잠금 대상 (T-137). 자원은 개체가 없어 종류(TID) 단위로 잠근다 (T-159).
    public enum ELockTarget : byte
    {
        None      = 0,
        Character = 1,
        Equip     = 2,
        Resource  = 3,   // Id = 아이템 TID. 보유가 0개여도 잠금은 남는다
        Artifact  = 4,   // Id = 아티팩트 번호(ArtifactTID). 자원 잠금과 번호 공간이 따로다 (T-188)
    }

    public enum EStorageSortOrder : byte
    {
        Descending = 0,   // 규칙 그대로 (기본)
        Ascending  = 1,   // 규칙 전체를 뒤집는다 — 나가 있는 것은 그래도 맨 뒤
    }
}
