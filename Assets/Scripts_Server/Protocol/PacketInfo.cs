using System.Collections.Generic;
using MemoryPack;

/// <summary>
/// 패킷 바디 안에서 재사용되는 데이터 타입(Info)들을 모아두는 파일.
/// - 패킷이 아니므로 [Packet(...)]·IPacket 은 붙이지 않는다.
/// - 단, MemoryPack 이 직렬화하려면 반드시 [MemoryPackable] partial 이어야 한다.
/// </summary>

namespace MikaProtocol
{
    // 인벤토리 아이템 한 칸 (item_id, count)
    [MemoryPackable]
    public partial class ItemInfo
    {
        public int ItemId { get; set; }
        public int Count { get; set; }
        public EContainer Container { get; set; }
        public int        Slot      { get; set; }   // 격자 안 칸 번호(0부터)
    }

    [MemoryPackable]
    public partial class ItemChangeInfo   // 칸 하나의 변경. Count는 델타가 아니라 그 칸의 갱신 후 수량 — 클라는 (Container, Slot)으로 덮어쓴다
    {
        public int ItemId { get; set; }
        public int Count  { get; set; }
        public EItemChangeKind Kind { get; set; }
        public EContainer Container { get; set; }
        public int        Slot      { get; set; }   // 격자 안 칸 번호(0부터)
    }

    // 가챠로 뽑힌 결과 1건(이번에 획득한 것). RewardType이 ItemId·CharacterTid 중 어느 것을 읽을지 정한다 — 겹쳐 담으면
    // 종류를 잘못 읽어도 조용히 지나간다. 개체 PK는 뒤따르는 S_CharacterListResponse에서 → Server/docs/데이터-카탈로그.md 3장
    [MemoryPackable]
    public partial class GachaRewardInfo
    {
        public EGachaRewardType RewardType { get; set; }
        public int ItemId       { get; set; }     // RewardType=Item일 때만 유효
        public int CharacterTid { get; set; }     // RewardType=Character일 때만 유효
        public int Count  { get; set; }           // 이번에 획득한 수량
        public EGlobalRarity Rarity { get; set; } // 연출용 등급
        public int EquipTid     { get; set; }     // RewardType=Equip일 때만 유효. 필드 순서가 직렬화 순서라 끝에 붙인다
        public int ArtifactTid  { get; set; }     // RewardType=Artifact일 때만 유효 (ArtifactTable 고유번호)
    }

    // 아티팩트 번호와 수량 — 우편 첨부(거래소 구매·반환). 받으면 아티팩트 칸(인벤토리 장비 탭)으로 간다
    [MemoryPackable]
    public partial class ArtifactInfo
    {
        public int ArtifactTid { get; set; }
        public int Count       { get; set; }
    }

    // 도감에 장착한 번호 하나(T-181). 장착은 되돌릴 수 없고, 장착한 번호는 항상 효과가 붙는다(#90)
    [MemoryPackable]
    public partial class ArtifactCodexInfo
    {
        public int ArtifactTid { get; set; }
    }

    // 산업 하나에 대한 캐릭터 적성. 값의 주인은 서버다 — 클라는 CharacterTable을 직접 읽지 않는다.
    // Value는 CharacterTable의 고정값이다. 레벨은 적성이 아니라 속도 가산으로 기여한다(이슈 #35).
    [MemoryPackable]
    public partial struct AptitudeInfo
    {
        public EIndustryType Industry { get; set; }
        public byte          Value    { get; set; }   // 0~10. 0이면 그 산업을 다루지 못한다(배치 거절)
    }

    /// <summary>
    /// 보유 캐릭터 개체 하나.
    /// <c>CharacterId</c>는 DB 발급 개체 PK, <c>CharacterTid</c>는 테이블 정의 —
    /// 같은 캐릭터(TID)를 여러 장 가질 수 있으므로 배치·식별은 반드시 <c>CharacterId</c>로 한다.
    /// 이름처럼 TID로 고정된 값은 내려보내지 않는다 — 클라이언트가 <c>CharacterTable</c>에서 읽는다.
    /// </summary>
    [MemoryPackable]
    public partial class CharacterInfo
    {
        public long CharacterId  { get; set; }
        public int  CharacterTid { get; set; }
        public int  Level        { get; set; }
        public int  Exp          { get; set; }
        // 1차 산업 5종이 값 0까지 포함해 전부 들어온다 — 배치 UI가 '적성 0 = 잠금'을 그려야 하기 때문이다.
        public List<AptitudeInfo> Aptitudes { get; set; } = new();

        public EContainer Container { get; set; }
        public int        Slot      { get; set; }   // 격자 안 칸 번호(0부터)

        // 응축(캐릭터 기획 5.5). 진행 바는 CondenseCount와 CharacterStarTable의 누적 기준으로 그린다.
        public int Star          { get; set; }
        public int CondenseCount { get; set; }      // 넣은 재료의 누적 수

        public bool IsLocked { get; set; }          // 잠금(T-137) — 판매·경매 등록·응축 재료에서 빠진다
    }

    // 작업슬롯 한 칸의 상태. 주기 대신 진행도·속도·비용을 주어 클라가 카운트다운을 직접 구한다(연출일 뿐, 개수는 서버가 정한다).
    // LastTickAtUnixMs와 ProgressUnits는 같은 순간을 가리켜야 해 밀리초로 보낸다(이슈 #11) → Server/docs/채취-정산.md 7장
    [MemoryPackable]
    public partial class WorkStationSlotInfo
    {
        public int  SlotIndex      { get; set; }
        public EIndustryType Industry { get; set; }  // None=비어 있음
        public byte IndustryLevel  { get; set; }  // 이 슬롯이 돌고 있는 산업 레벨 (1~)
        public long CharacterId    { get; set; }  // 0=비어 있음 (채취하지 않는다)
        public long LastTickAtUnixMs { get; set; }  // 마지막 정산 시각 (Unix epoch 밀리초, UTC)
        public long ProgressUnits  { get; set; }  // 마지막 정산 시점의 누적 작업량 (판정에 못 미친 자투리)
        public int  CurrentWorkSpeed { get; set; }  // 현재 작업속도 — 보정 전부 적용된 확정값 (1000 = 기준 1.0배)
        public long JudgeCostUnits { get; set; }  // 판정 1회에 필요한 작업량

        // 작업속도 내역(천분율) — CurrentWorkSpeed = 기본값 × (1 + Σ가산) × 전역 배수. 클라는 서버 식을 베끼지 않고 이 값을 그린다(T-055)
        public int BaseWorkSpeed       { get; set; }  // 적성 기본값
        public int LevelAddPermille    { get; set; }  // 캐릭터 레벨 가산
        public int TraitAddPermille    { get; set; }  // 특성 가산
        public int EquipAddPermille    { get; set; }  // 장비 가산 (인챈트 포함)
        public int StarAddPermille     { get; set; }  // ★ 가산
        public int GatherSpeedPermille { get; set; }  // 전역 배수 (1000 = ×1.0, 치트 SetGatherSpeed)
        public int BuffAddPermille     { get; set; }  // 슬롯 버프(신속의 영약) 가산 (T-195)

        // 이 슬롯에 걸린 소모품 버프(T-195) — 아이템마다 한 줄. 캐릭터를 빼도 슬롯에 남고, 이 슬롯의 판정 1회마다 1씩 준다
        public List<SlotBuffInfo>? Buffs { get; set; }

        // ON인 영약 목록. 재고가 0이어도 설정은 유지되며 보유 개수는 인벤토리·창고에서 읽는다.
        public List<SlotAutoUseInfo>? AutoUse { get; set; }
    }

    // 신속·풍요 영약 자동 사용 설정(ItemUseEffect SlotWorkSpeed·SlotYield).
    [MemoryPackable]
    public partial class SlotAutoUseInfo
    {
        public int ItemTID { get; set; }
        public bool On     { get; set; }  // ON인 영약만 목록에 포함한다
    }

    // 슬롯 버프 한 줄. 효과(속도·산출·상자 확률)와 값은 ItemUseTable[ItemTID]에서 읽는다.
    [MemoryPackable]
    public partial class SlotBuffInfo
    {
        public int ItemTID   { get; set; }
        public int Remaining { get; set; }  // 남은 판정 횟수 (> 0)
    }

    // 장비 개체 하나. 유저 소유이며 EquippedCharacterId가 0이면 창고에 있다. SlotPosition은 창고 장비 탭의 칸 번호(0부터).
    // 스탯(종류·산업·가산)은 EquipTid로 EquipTable에서 읽는다 — 개체는 위치만 나른다.
    [MemoryPackable]
    public partial class EquipInfo
    {
        public long       EquipId             { get; set; }
        public int        EquipTid            { get; set; }
        public long       EquippedCharacterId { get; set; }  // 0=창고
        public EEquipSlot EquippedSlot        { get; set; }  // 창고면 None
        public int        SlotPosition        { get; set; }
        public EContainer Container           { get; set; }
        public int        EnchantGrade        { get; set; }  // 0=인챈트 없음, 그 외 GlobalRarity
        public List<int>  EnchantOptions      { get; set; } = new();  // EnchantOptionTID. 줄 수만큼(0·2·3개)
        public int        PendingEnchantGrade   { get; set; }  // 상급 큐브의 고르기 전 결과. 0=보류 없음
        public List<int>  PendingEnchantOptions { get; set; } = new();
        public bool       IsLocked              { get; set; }  // 잠금(T-137) — 판매·경매 등록에서 빠진다
    }

    /// <summary>우편 한 통. 제목·본문·발신자는 싣지 않는다 — 클라가 <c>MailTemplateTable</c>에서 <c>TemplateTid</c>로 읽는다.</summary>
    [MemoryPackable]
    public partial class MailInfo
    {
        public long            MailId           { get; set; }
        public int             TemplateTid      { get; set; }
        public long            Gold             { get; set; }
        public List<ItemInfo>? Items            { get; set; }
        public List<int>?      CharacterTids    { get; set; }  // 한 명 = 한 원소
        public List<int>?      EquipTids        { get; set; }  // 한 개 = 한 원소
        public long            ReceivedAtUnixMs { get; set; }  // 도착 시각 (Unix epoch 밀리초, UTC)
        public long            ClaimedAtUnixMs  { get; set; }  // 받은 시각. 0 = 안 받음
        public List<EquipInfo>? Equips          { get; set; }  // 개체 장비(경매 구매·반환) — 인챈트까지 그대로 온다. 창고 칸은 받을 때 정해진다
        public List<CharacterInfo>? Characters  { get; set; }  // 개체 캐릭터(경매 구매·반환) — 레벨·적성까지 그대로 온다
        public List<ArtifactInfo>?  Artifacts   { get; set; }  // 아티팩트(거래소 구매·반환) — 받으면 아티팩트 칸(인벤토리 장비 탭)으로 간다 (T-152 · T-181)
    }

    /// <summary>거래소 목록 한 줄 — 자원 종류별 요약. 매물·체결이 없으면 해당 값은 0이다.</summary>
    [MemoryPackable]
    public partial class MarketItemInfo
    {
        public int  Tid               { get; set; }
        public long LowestUnitPrice   { get; set; }
        public long AvailableCount    { get; set; }  // 지금 살 수 있는 수량(누가 구매 중인 수량은 빠진다)
        public long RecentUnitPrice   { get; set; }  // 마지막 체결 단가
        public long YesterdayAvgPrice { get; set; }  // 전일(한국 시간 자정 기준) 수량 가중 평균 단가
    }

    /// <summary>경매 검색의 수치 속성 범위 (T-155). <see cref="Max"/>가 0이면 상한 없음 — 같은 값만 고르려면 Min = Max.</summary>
    [MemoryPackable]
    public partial class AuctionAttrRangeInfo
    {
        public EAuctionAttr Attr { get; set; }
        public long         Min  { get; set; }
        public long         Max  { get; set; }
    }

    /// <summary>거래 기록 한 줄 (T-156). 금액의 뜻은 <see cref="EAuctionHistoryType"/> 주석을 본다.</summary>
    [MemoryPackable]
    public partial class AuctionHistoryInfo
    {
        public long                HistoryId    { get; set; }
        public EAuctionHistoryType Type         { get; set; }
        public EAuctionKind        Kind         { get; set; }
        public int                 Tid          { get; set; }
        public int                 Count        { get; set; }
        public long                UnitPrice    { get; set; }  // 여러 매물에 걸친 구매는 평균(내림)
        public long                Amount       { get; set; }
        public long                Fee          { get; set; }
        public int                 EnchantGrade { get; set; }  // 장비 표시용
        public long                AtUnixMs     { get; set; }
    }

    /// <summary>일별 시세 하루치. 체결이 없는 날은 수량·가격이 모두 0이다.</summary>
    [MemoryPackable]
    public partial class MarketDailyPriceInfo
    {
        public long DayStartUnixMs { get; set; }  // 그날 시작 — 한국 자정(UTC 전날 15:00)
        public long Count          { get; set; }  // 체결 수량
        public long AvgUnitPrice   { get; set; }  // 수량 가중 평균(내림)
        public long MinUnitPrice   { get; set; }
        public long MaxUnitPrice   { get; set; }
    }

    /// <summary>거래소 가격대 한 칸 — 이 단가에 판매 중인 수량.</summary>
    [MemoryPackable]
    public partial class MarketPriceLevelInfo
    {
        public long UnitPrice { get; set; }
        public long Count     { get; set; }
    }

    /// <summary>경매 매물 한 줄. 판매자는 ID 없이 닉네임만 싣는다(등록 순간의 이름).</summary>
    [MemoryPackable]
    public partial class AuctionListingInfo
    {
        public long                 ListingId       { get; set; }
        public EAuctionKind         Kind            { get; set; }
        public int                  Tid             { get; set; }  // ItemTID 또는 EquipTID
        public int                  Category        { get; set; }  // 자원은 ItemType, 장비는 EquipKind
        public int                  Rarity          { get; set; }
        public int                  Count           { get; set; }
        public int                  EnchantGrade    { get; set; }
        public List<int>?           EnchantOptions  { get; set; }
        public long                 UnitPrice       { get; set; }
        public long                 TotalPrice      { get; set; }  // 이 값으로 산다 — 매물은 통째로만 팔린다
        public long                 ExpiresAtUnixMs { get; set; }
        public EAuctionListingState State           { get; set; }
        public string               SellerName      { get; set; } = "";
        public CharacterInfo?       Character       { get; set; }  // Kind = Character일 때만 — 레벨·경험치·적성
    }

    /// <summary>칸 하나의 자리. Key는 자원이면 ItemId, 캐릭터·장비면 개체 ID.</summary>
    [MemoryPackable]
    public partial class StorageSlotInfo
    {
        public long Key  { get; set; }
        public int  Slot { get; set; }
    }

    /// <summary>
    /// 창고 이동으로 바뀐 칸 하나. Key는 자원이면 ItemId, 캐릭터·장비면 개체 ID.
    /// 자원의 Count는 그 칸의 수량이고 0이면 칸이 빈 것이다(T-160 — 같은 자원이 여러 칸일 수 있다). 캐릭터·장비는 1 — 그 개체가 Container의 Slot으로 옮겨졌다.
    /// </summary>
    [MemoryPackable]
    public partial class WarehouseChangeInfo
    {
        public EContainer Container { get; set; }
        public long       Key       { get; set; }
        public int        Slot      { get; set; }
        public int        Count     { get; set; }
    }

    /// <summary>특성 하나의 레벨.</summary>
    [MemoryPackable]
    public partial class UserTraitInfo
    {
        public int UserTraitTID { get; set; }
        public int Level        { get; set; }
    }

    /// <summary>건물 하나의 레벨(T-183).</summary>
    [MemoryPackable]
    public partial class BuildingInfo
    {
        public int BuildingTID { get; set; }
        public int Level       { get; set; }
    }

    [MemoryPackable]
    public partial class RaidBossInfo
    {
        public int    BossTID          { get; set; }
        public string Name             { get; set; } = "";  // 보스 이름의 다국어 키
        public int    Level            { get; set; }
        public int    Attack           { get; set; }
        public int    Health           { get; set; }
        public int    AttackIntervalMs { get; set; }
    }

    [MemoryPackable]
    public partial class RaidParticipantInfo
    {
        public long CharacterId     { get; set; }
        public int  InitialHealth   { get; set; }
        public int  RemainingHealth { get; set; }
    }

    /// <summary>인덱스는 파티 순서 0부터 시작한다. 보스의 인덱스는 파티 인원수다.</summary>
    [MemoryPackable]
    public partial class RaidHitInfo
    {
        public int ElapsedMs     { get; set; }
        public int AttackerIndex { get; set; }
        public int TargetIndex   { get; set; }
        public int Damage        { get; set; }
        public int TargetHealth  { get; set; }
        public int SkillTID      { get; set; }  // 0이면 평타, 아니면 SkillTable의 스킬
        public int AttackerHeal  { get; set; }  // 때린 쪽이 흡혈로 회복한 양 — 0이면 회복 없음 (T-228)
    }

    /// <summary>레이드에 가져갈 물약 한 종류(T-221). 편성 전체가 같이 쓴다.</summary>
    [MemoryPackable]
    public partial class RaidPotionInfo
    {
        public int ItemTID { get; set; }
        public int Count   { get; set; }
    }

    /// <summary>물약 사용 기록 — 같은 시각의 타격 바로 뒤에 재생한다. TargetIndex는 편성 순서다.</summary>
    [MemoryPackable]
    public partial class RaidPotionUseInfo
    {
        public int ElapsedMs    { get; set; }
        public int TargetIndex  { get; set; }
        public int ItemTID      { get; set; }
        public int Heal         { get; set; }
        public int TargetHealth { get; set; }
    }
}
