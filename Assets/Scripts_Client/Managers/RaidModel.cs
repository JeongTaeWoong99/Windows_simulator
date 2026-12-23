using System;
using System.Collections.Generic;
using GameData;
using MikaNetwork;
using MikaProtocol;
using UnityEngine;

// 레이드 창구 — 도전권 · 보스 목록 · 저장된 편성 · 고른 보스 · 가져갈 물약을 들고, 요청도 여기서 보낸다 (#136).
//
// ■ 왜 이 모델은 송신도 하나
// 'AuctionModel'과 같은 이유다 — 도전 요청의 'RequestId'가 응답과 짝이라, 보낸 번호와 받은 결과가 한 곳에 있어야 한다.
// 대기 표시('ServerWaitManager')는 여전히 요청을 일으킨 Presenter가 건다.
//
// ■ 상태는 화면을 열 때마다 청한다
// 서버는 레이드 상태를 먼저 보내지 않는다('C_RaidStatusRequest'에만 답한다) — 도전권 충전(한국시간 00시)도 물어볼 때 계산한다.
//
// ■ 보스 목록은 표 전체다 — 잠긴 보스도 보여 준다 (2026-12-14 사용자)
// 서버는 **열린 보스만** 보낸다. 나머지는 'RaidBossTable' 값으로 채워 레벨 순으로 세우고, 열렸는지는 'IsBossUnlocked'로 묻는다.
//
// ■ 가져갈 물약은 이 컴퓨터에만 기억한다 (#189)
// 서버에는 저장하는 칸이 없어 도전할 때마다 개수를 보낸다. 고른 수는 'PlayerPrefs'에 두고, 보유량 · 상한보다 많으면 줄여서 보낸다.
//
// ■ 전투는 이미 끝나서 온다
// 도전 응답에 타격 기록 전부와 결과가 들어 있다. 화면('RaidBattlePresenter')은 그 기록을 재생할 뿐 판정하지 않는다.
// 도전권은 응답을 받은 순간 바뀌지만 전투 화면이 머리 줄을 덮고 있어, 결과 창이 처음 보여 주는 셈이 된다.
//
// ■ 여기 없는 것
// - 승리 보상 상자: 우편으로 온다('S_MailArrivedResponse' → 'PlayerDataModel').
// - 능력치 계산: 'RaidStats'(표시용).
public class RaidModel : MonoService<RaidModel>
{
    // 편성 자리 수 · 전투 제한 시간 — 서버 'RaidBattleSimulator'(MaxPartySize · TimeLimitMs)와 같은 값이다.
    public const int PartySize       = 3;
    public const int BattleTimeLimit = 60_000;

    private const string PotionPrefKey = "Raid.Potion."; // 뒤에 물약 TID를 붙인다

    private readonly List<RaidBossInfo> _bosses     = new List<RaidBossInfo>();
    private readonly HashSet<int>       _openBosses = new HashSet<int>(); // 서버가 보내 준 보스 = 도전할 수 있는 보스
    private readonly List<long>         _party      = new List<long>();

    private NetworkManager  _network = null!;
    private PlayerDataModel _data    = null!;

    private Guid _pendingRequestId; // 보낸 도전의 번호 — 다른 번호의 응답은 버린다

    private bool _isSubscribed;
    private bool _isReady; // Start 완료 여부 — OnEnable 재구독 가드

    // 상태를 한 번이라도 받았나 — 받기 전에는 "보스가 없다"와 "아직 모른다"를 가릴 수 없다.
    public bool HasStatus { get; private set; }

    // 레이드가 열렸나. 숙소를 지으면 서버가 저절로 열어 준다(T-222).
    public bool IsUnlocked { get; private set; }

    public int TicketCount { get; private set; }

    // 다음 충전 시각(Unix ms, UTC). 가득 찼으면 0일 수 있다.
    public long NextRechargeUnixMs { get; private set; }

    // 도전권 매일 충전 상한 — 기본 + 관리소 노드(T-241). 서버가 상태에 실어 보낸다. 받기 전에는 기본값이다.
    public int TicketCap { get; private set; } = (int)Constants.RaidTicketBaseCap;

    public bool IsTicketFull => TicketCount >= TicketCap;

    // 보스 전부 — 잠긴 보스도 들어 있다. 레벨 순.
    public IReadOnlyList<RaidBossInfo> Bosses => _bosses;

    // 도전할 수 있는 보스인가
    public bool IsBossUnlocked(int bossTid) => _openBosses.Contains(bossTid);

    // 서버에 저장된 편성 — 앞에서부터 1번. 1번이 보스의 공격을 받는다.
    public IReadOnlyList<long> Party => _party;

    // 고른 보스. 목록이 비었으면 null.
    public RaidBossInfo? SelectedBoss { get; private set; }

    // 마지막 도전에 가져간 물약 — 응답에는 마신 기록만 있어, 전투 화면이 남은 수를 셀 때 쓴다.
    public IReadOnlyList<RaidPotionInfo> BroughtPotions { get; private set; } = Array.Empty<RaidPotionInfo>();

    // 응답 이벤트 — 상태를 먼저 고친 뒤 쏜다.
    public event Action?                          Changed;            // 도전권 · 편성 · 보스 목록이 바뀜
    public event Action?                          SelectionChanged;   // 고른 보스가 바뀜
    public event Action?                          PotionsChanged;     // 가져갈 물약 개수를 바꿈
    public event Action<EResultCode>?             PartySaveCompleted; // 편성 저장 결과
    public event Action<S_RaidChallengeResponse>? ChallengeCompleted; // 도전 결과 (거절 포함 — 'Result'를 먼저 본다)

    // 참조 확보 → 구독 순서로 진행한다 (클라 공통 규약)
    private void Start()
    {
        _network = NetworkManager.Instance;
        _data    = Services.Get<PlayerDataModel>();

        Subscribe();

        _isReady = true;
    }

    // 껐다 켠 경우의 재구독 (Unity 메시지)
    private void OnEnable()
    {
        if (_isReady)
        {
            Subscribe();
        }
    }

    // 구독 해제 (Unity 메시지)
    private void OnDisable()
    {
        Unsubscribe();
    }

    // 레이드 응답 구독 (Start · OnEnable에서 호출)
    private void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        _isSubscribed = true;

        ServerPacketHandler.RaidStatusReceived += OnStatusReceived;
        ServerPacketHandler.RaidPartySaved     += OnPartySaved;
        ServerPacketHandler.RaidChallenged     += OnChallenged;
    }

    // 구독 해제 (OnDisable에서 호출)
    private void Unsubscribe()
    {
        if (!_isSubscribed)
        {
            return;
        }

        _isSubscribed = false;

        ServerPacketHandler.RaidStatusReceived -= OnStatusReceived;
        ServerPacketHandler.RaidPartySaved     -= OnPartySaved;
        ServerPacketHandler.RaidChallenged     -= OnChallenged;
    }

    #region 고르기 · 조회

    // 보스를 고른다 (보스 줄을 누를 때)
    public void SelectBoss(int bossTid)
    {
        RaidBossInfo? boss = FindBoss(bossTid);

        if (boss == null || boss == SelectedBoss)
        {
            return;
        }

        SelectedBoss = boss;
        SelectionChanged?.Invoke();
    }

    public RaidBossInfo? FindBoss(int bossTid) => _bosses.Find(boss => boss.BossTID == bossTid);

    // 보스 정의('RaidBossTable') — 이름 · 보상을 읽는다. 능력치는 서버가 준 'RaidBossInfo'를 쓴다.
    public static bool TryGetBossRow(int bossTid, out RaidBossTableRow row) => GameTable.RaidBossTable.TryGet(bossTid, out row);

    public static string BossName(int bossTid)
        => TryGetBossRow(bossTid, out RaidBossTableRow row) ? Loc.Get(row.NameLocKey) : $"#{bossTid}";

    // 지금 도전할 수 없는 까닭. 할 수 있으면 null.
    // ※ 서버가 다시 판정한다 — 여기는 버튼을 미리 잠그고 이유를 적으려고 본다.
    public string? BlockedReason()
    {
        if (!HasStatus)
        {
            return "";
        }

        if (SelectedBoss == null)
        {
            return "";
        }

        if (!IsBossUnlocked(SelectedBoss.BossTID))
        {
            return DescribeLock(SelectedBoss.BossTID);
        }

        if (_party.Count == 0)
        {
            return Lang.Get("UI.Raid.NeedParty");
        }

        foreach (long characterId in _party)
        {
            if (_data.FindCharacter(characterId) == null)
            {
                return Lang.Get("UI.Raid.PartyMemberGone");
            }

            if (_data.FindSlotIndexOf(characterId) >= 0)
            {
                return Lang.Format("UI.Raid.PartyMemberWorking", _data.GetCharacterName(characterId));
            }
        }

        return TicketCount <= 0 ? Lang.Get("UI.Raid.NoTicket") : null;
    }

    // 잠긴 보스를 여는 조건 — '숙소 Lv1부터 열립니다' · '계정 Lv20부터 열립니다'.
    // 앞선 해금(레이드 자체)이 아직이면 그 조건을 먼저 적는다 — 계정 레벨을 올려도 숙소가 없으면 열리지 않는다.
    // 무엇이 모자란지 표에서 알 수 없으면 일반 거절 문구를 쓴다.
    public string DescribeLock(int bossTid)
    {
        if (TryGetBossRow(bossTid, out RaidBossTableRow row) && GameDataLoader.TryGetUnlock(row.UnlockTID, out UnlockTableRow unlock))
        {
            foreach (int requiredTid in unlock.RequiredUnlockTIDs)
            {
                if (!_data.IsUnlocked(requiredTid) && GameDataLoader.TryGetUnlock(requiredTid, out UnlockTableRow required))
                {
                    return DescribeCondition(required);
                }
            }

            return DescribeCondition(unlock);
        }

        return ResultMessages.ToText(EResultCode.UnlockLocked);
    }

    private static string DescribeCondition(UnlockTableRow unlock)
    {
        if (GameDataLoader.TryGetBuilding(unlock.BuildingTID, out BuildingTableRow building))
        {
            return Lang.Format("UI.Raid.NeedBuilding", Loc.Get(building.NameLocKey), unlock.BuildingLevel);
        }

        return unlock.AccountLevel > 0
            ? Lang.Format("UI.Raid.NeedAccountLevel", unlock.AccountLevel)
            : ResultMessages.ToText(EResultCode.UnlockLocked);
    }

    #endregion

    #region 물약 (#189)

    // 한 전투에 가져갈 수 있는 물약 합계. 서버 'User.RaidPotionCap'의 사본이다.
    public int PotionCap => (int)Constants.RaidPotionBaseCap + _data.GetTraitEffectSum(UserTraitEffect.RaidPotionCapAdd, EIndustryType.None);

    // 체력이 이 천분율 이하로 떨어지면 저절로 마신다. 서버 'User.RaidPotionThresholdPermille'의 사본이다.
    public int PotionThresholdPermille
        => (int)Constants.RaidPotionThresholdPermille
           + _data.GetTraitEffectSum(UserTraitEffect.RaidPotionThresholdAdd, EIndustryType.None)
           + _data.GetArtifactEffectSum(UserTraitEffect.RaidPotionThresholdAdd);

    // 가져갈 수 있는 물약 종류 — 회복량이 적은 것부터
    public static List<ItemUseTableRow> PotionKinds()
    {
        var kinds = new List<ItemUseTableRow>();

        foreach (ItemUseTableRow row in GameTable.ItemUseTable.All)
        {
            if (row.UseEffect == ItemUseEffect.RaidHeal)
            {
                kinds.Add(row);
            }
        }

        kinds.Sort((a, b) => a.EffectValue.CompareTo(b.EffectValue));

        return kinds;
    }

    // 이번 도전에 가져갈 물약 — 고른 수를 보유량과 상한에 맞춰 줄인 것. 큰 회복부터 자리를 준다(서버도 그 순서로 마신다).
    public List<RaidPotionInfo> PotionsToBring()
    {
        List<ItemUseTableRow> kinds  = PotionKinds();
        var                   potions = new List<RaidPotionInfo>();
        int                   left    = PotionCap;

        for (int i = kinds.Count - 1; i >= 0; i--)
        {
            int itemTid = kinds[i].ItemTID;
            int count   = Mathf.Min(left, PlayerPrefs.GetInt(PotionPrefKey + itemTid, 0), _data.GetItemCount(itemTid));

            if (count > 0)
            {
                potions.Add(new RaidPotionInfo { ItemTID = itemTid, Count = count });
                left -= count;
            }
        }

        return potions;
    }

    // 가져갈 개수를 한 개 늘리거나 줄인다 (물약 칸의 + · −). 보유량 · 상한을 넘으면 그대로 둔다.
    public void ChangePotion(int itemTid, int delta)
    {
        int total = 0;
        int count = 0;

        // 저장된 수가 아니라 실제로 가져갈 수에서 센다 — 다 써 버린 물약이 상한을 차지하지 않게
        foreach (RaidPotionInfo potion in PotionsToBring())
        {
            total += potion.Count;
            count += potion.ItemTID == itemTid ? potion.Count : 0;
        }

        int next = count + delta;

        if (next < 0 || (delta > 0 && (total + delta > PotionCap || next > _data.GetItemCount(itemTid))))
        {
            return;
        }

        PlayerPrefs.SetInt(PotionPrefKey + itemTid, next);
        PotionsChanged?.Invoke();
    }

    #endregion

    #region 요청

    // 레이드 상태를 청한다 (화면을 열 때 · 충전 시각이 지났을 때)
    public void RequestStatus()
    {
        if (!CanSend("상태"))
        {
            return;
        }

        _network.Send(new C_RaidStatusRequest());
        ClientLogger.Info(ClientLogger.Send, "레이드 상태 요청");
    }

    // 편성을 저장한다. 보냈으면 true — 부른 쪽이 대기 표시를 건다.
    public bool SaveParty(IReadOnlyList<long> characterIds)
    {
        if (!CanSend("편성 저장"))
        {
            return false;
        }

        _network.Send(new C_RaidSavePartyRequest { CharacterIds = new List<long>(characterIds) });
        ClientLogger.Info(ClientLogger.Send, $"레이드 편성 저장 요청 — {characterIds.Count}명");

        return true;
    }

    // 고른 보스에 도전한다. 보냈으면 true — 부른 쪽이 대기 표시를 건다.
    // ★ 도전마다 새 번호다. 서버는 같은 번호를 두 번 받으면 다시 싸우지 않고 저장한 결과를 돌려준다.
    public bool Challenge()
    {
        if (SelectedBoss == null || !CanSend("도전"))
        {
            return false;
        }

        List<RaidPotionInfo> potions = PotionsToBring();

        BroughtPotions    = potions;
        _pendingRequestId = Guid.NewGuid();
        _network.Send(new C_RaidChallengeRequest { BossTID = SelectedBoss.BossTID, RequestId = _pendingRequestId, Potions = potions });
        ClientLogger.Info(ClientLogger.Send, $"레이드 도전 요청 — 보스 {SelectedBoss.BossTID} · 물약 {potions.Count}종");

        return true;
    }

    // 로그인 전이면 서버가 응답 없이 버린다 — 보내지 않고 남긴다.
    private bool CanSend(string what)
    {
        if (_isReady && _data.IsLoggedIn)
        {
            return true;
        }

        ClientLogger.Warn(ClientLogger.Send, $"레이드 {what} 요청을 보내지 않았다 — 로그인이 먼저다(서버가 응답 없이 버린다)");

        return false;
    }

    #endregion

    #region 응답

    // 상태 (ServerPacketHandler.RaidStatusReceived 구독)
    private void OnStatusReceived(S_RaidStatusResponse res)
    {
        if (res.Result != EResultCode.Ok)
        {
            return; // 이유는 수신 로그에 남는다 — 화면은 앞서 받은 상태를 그대로 둔다
        }

        HasStatus          = true;
        IsUnlocked         = res.Unlocked;
        TicketCount        = res.TicketCount;
        TicketCap          = res.TicketCap > 0 ? res.TicketCap : (int)Constants.RaidTicketBaseCap;
        NextRechargeUnixMs = res.NextRechargeUnixMs;

        SetBosses(res.Bosses);
        SetParty(res.PartyCharacterIds);

        // 목록을 새로 받았다 — 고르던 보스를 새 목록에서 다시 찾고, 없으면 맨 위(레벨이 가장 낮은 보스)
        int selectedTid = SelectedBoss?.BossTID ?? 0;

        SelectedBoss = FindBoss(selectedTid) ?? (_bosses.Count > 0 ? _bosses[0] : null);

        Changed?.Invoke();
        SelectionChanged?.Invoke();
    }

    // 편성 저장 결과 (ServerPacketHandler.RaidPartySaved 구독)
    // ★ 거절이어도 서버에 저장된 현재 편성이 온다 — 그것으로 맞춘다.
    private void OnPartySaved(S_RaidSavePartyResponse res)
    {
        SetParty(res.CharacterIds);
        Changed?.Invoke();
        PartySaveCompleted?.Invoke(res.Result);
    }

    // 도전 결과 (ServerPacketHandler.RaidChallenged 구독)
    private void OnChallenged(S_RaidChallengeResponse res)
    {
        if (res.RequestId != _pendingRequestId)
        {
            ClientLogger.Warn(ClientLogger.Recv, "보낸 적 없는 번호의 레이드 결과라 버린다");

            return;
        }

        _pendingRequestId = Guid.Empty;

        // 거절 응답의 도전권 수는 채워지지 않는다(0) — 성공일 때만 받는다
        if (res.Result == EResultCode.Ok)
        {
            TicketCount = res.TicketCount;
            Changed?.Invoke();
        }

        ChallengeCompleted?.Invoke(res);
    }

    // 서버가 준 열린 보스에, 잠긴 보스를 표 값으로 더해 레벨 순으로 세운다
    private void SetBosses(List<RaidBossInfo> opened)
    {
        _bosses.Clear();
        _bosses.AddRange(opened);
        _openBosses.Clear();

        foreach (RaidBossInfo boss in opened)
        {
            _openBosses.Add(boss.BossTID);
        }

        foreach (RaidBossTableRow row in GameTable.RaidBossTable.All)
        {
            if (!_openBosses.Contains(row.RaidBossTID))
            {
                _bosses.Add(new RaidBossInfo
                {
                    BossTID          = row.RaidBossTID,
                    Name             = Loc.Get(row.NameLocKey),
                    Level            = row.Level,
                    Attack           = row.Attack,
                    Health           = row.Health,
                    AttackIntervalMs = row.AttackIntervalMs,
                });
            }
        }

        _bosses.Sort((a, b) => a.Level != b.Level ? a.Level.CompareTo(b.Level) : a.BossTID.CompareTo(b.BossTID));
    }

    private void SetParty(List<long>? characterIds)
    {
        _party.Clear();

        if (characterIds != null)
        {
            _party.AddRange(characterIds);
        }
    }

    #endregion
}
