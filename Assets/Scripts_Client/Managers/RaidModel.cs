using System;
using System.Collections.Generic;
using GameData;
using MikaNetwork;
using MikaProtocol;

// 레이드 창구 — 도전권 · 보스 목록 · 저장된 편성 · 고른 보스를 들고, 요청도 여기서 보낸다 (#136).
//
// ■ 왜 이 모델은 송신도 하나
// 'AuctionModel'과 같은 이유다 — 도전 요청의 'RequestId'가 응답과 짝이라, 보낸 번호와 받은 결과가 한 곳에 있어야 한다.
// 대기 표시('ServerWaitManager')는 여전히 요청을 일으킨 Presenter가 건다.
//
// ■ 상태는 화면을 열 때마다 청한다
// 서버는 레이드 상태를 먼저 보내지 않는다('C_RaidStatusRequest'에만 답한다) — 도전권 충전(한국시간 00시)도 물어볼 때 계산한다.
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
    // 편성 자리 수 · 도전권 최대 장수 · 전투 제한 시간 — 서버 'RaidBattleSimulator'(MaxPartySize · TimeLimitMs) · 'RaidTicketState'(Capacity)와 같은 값이다.
    public const int PartySize       = 3;
    public const int MaxTickets      = 3;
    public const int BattleTimeLimit = 60_000;

    private readonly List<RaidBossInfo> _bosses = new List<RaidBossInfo>();
    private readonly List<long>         _party  = new List<long>();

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

    public bool IsTicketFull => TicketCount >= MaxTickets;

    public IReadOnlyList<RaidBossInfo> Bosses => _bosses;

    // 서버에 저장된 편성 — 앞에서부터 1번. 1번이 보스의 공격을 받는다.
    public IReadOnlyList<long> Party => _party;

    // 고른 보스. 목록이 비었으면 null.
    public RaidBossInfo? SelectedBoss { get; private set; }

    // 응답 이벤트 — 상태를 먼저 고친 뒤 쏜다.
    public event Action?                          Changed;            // 도전권 · 편성 · 보스 목록이 바뀜
    public event Action?                          SelectionChanged;   // 고른 보스가 바뀜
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

        // 보스보다 먼저 본다 — 잠긴 계정에는 서버가 보스 목록을 비워 보낸다
        if (!IsUnlocked)
        {
            return DescribeUnlock();
        }

        if (SelectedBoss == null)
        {
            return "";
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

    // 레이드를 여는 조건 — '숙소 Lv1부터 열립니다'. 레이드는 레벨이 가장 낮은 보스의 해금으로 열린다(서버 'RaidCatalog.StartingBoss').
    // 건물 조건이 없으면 무엇이 모자란지 모르므로 일반 거절 문구를 쓴다.
    private static string DescribeUnlock()
    {
        RaidBossTableRow? first = null;

        foreach (RaidBossTableRow row in GameTable.RaidBossTable.All)
        {
            if (first == null || row.Level < first.Level)
            {
                first = row;
            }
        }

        if (first != null
            && GameDataLoader.TryGetUnlock(first.UnlockTID, out UnlockTableRow unlock)
            && GameDataLoader.TryGetBuilding(unlock.BuildingTID, out BuildingTableRow building))
        {
            return Lang.Format("UI.Raid.NeedBuilding", Loc.Get(building.NameLocKey), unlock.BuildingLevel);
        }

        return ResultMessages.ToText(EResultCode.UnlockLocked);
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

        _pendingRequestId = Guid.NewGuid();
        _network.Send(new C_RaidChallengeRequest { BossTID = SelectedBoss.BossTID, RequestId = _pendingRequestId });
        ClientLogger.Info(ClientLogger.Send, $"레이드 도전 요청 — 보스 {SelectedBoss.BossTID}");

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
        NextRechargeUnixMs = res.NextRechargeUnixMs;

        _bosses.Clear();
        _bosses.AddRange(res.Bosses);
        SetParty(res.PartyCharacterIds);

        // 목록을 새로 받았다 — 고르던 보스를 새 목록에서 다시 찾고, 없으면 맨 위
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
