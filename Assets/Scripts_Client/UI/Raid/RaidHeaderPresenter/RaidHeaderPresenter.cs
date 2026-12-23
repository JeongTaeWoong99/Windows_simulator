using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 레이드 화면 머리 줄 — 제목 · 도전권(칸 · n/상한 · 충전 안내) · [X]. 상한이 깔린 칸보다 크면 칸을 복제해 늘린다.
// 열어 둔 채 충전 시각(한국시간 00시)이 지나면 상태를 다시 청한다 — 서버는 물어봐야 충전을 계산한다.
public class RaidHeaderPresenter : MonoBehaviour
{
    // 다시 청하는 가장 짧은 간격 — PC 시계가 서버보다 빠르면 "이미 지났다"가 되풀이돼 요청이 쏟아진다
    private const int MinRetryMs = 30_000;

    [CenterHeader("참조")]
    [SerializeField, Tooltip("도전권 칸 — 왼쪽부터. 가진 만큼 켜진 색으로 칠한다")]
    private Image[] ticketPips = null!;

    [SerializeField, Tooltip("'3/3  가득 참'")]
    private TMP_Text ticketText = null!;

    [SerializeField, Tooltip("닫기 버튼. OnClick은 코드가 연결하므로 인스펙터에서 비워 둔다")]
    private Button closeButton = null!;

    [SerializeField, Tooltip("제목 옆 도움말 아이콘(HelpIcon 프리팹)의 툴팁 트리거 — 편성 · 전투 · 도전권 · 보상")]
    private TooltipTrigger helpTooltip = null!;

    [CenterHeader("색")]
    [SerializeField, Tooltip("가진 도전권")]
    private Color filledColor = new Color32(0xF2, 0xC1, 0x4E, 0xFF);

    [SerializeField, Tooltip("쓴 도전권")]
    private Color emptyColor = new Color32(0x4A, 0x34, 0x20, 0xFF);

    private RaidModel _raid = null!;

    private CancellationTokenSource? _recharge; // 충전 시각을 기다리는 흐름

    private bool _isSubscribed;
    private bool _isReady; // Start 완료 여부 — OnEnable 재구독 가드

    // 참조 확보 → 구독 → 배선 → 초기화 순서로 진행한다 (클라 공통 규약)
    private void Start()
    {
        this.RequireRef(ticketText,  nameof(ticketText));
        this.RequireRef(closeButton, nameof(closeButton));
        this.RequireRef(helpTooltip, nameof(helpTooltip));

        _raid = Services.Get<RaidModel>();

        UIManager ui = Services.Get<UIManager>();

        Subscribe();

        closeButton.onClick.AddListener(() => ui.ShowRaid(false));
        helpTooltip.SetProvider(BuildGuideTooltip);

        Refresh();

        _isReady = true;
    }

    // 껐다 켠 경우의 재구독 (Unity 메시지)
    private void OnEnable()
    {
        if (_isReady)
        {
            Subscribe();
            Refresh();
        }
    }

    // 구독 해제 (Unity 메시지)
    private void OnDisable()
    {
        Unsubscribe();
        StopRechargeWait();
    }

    // 도전권 구독 (Start · OnEnable에서 호출)
    private void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        _isSubscribed = true;

        _raid.Changed += Refresh;
        Lang.Changed  += Refresh;
    }

    // 구독 해제 (OnDisable에서 호출)
    private void Unsubscribe()
    {
        if (!_isSubscribed)
        {
            return;
        }

        _isSubscribed = false;

        _raid.Changed -= Refresh;
        Lang.Changed  -= Refresh;
    }

    // 상한(관리소 노드로 늘어난다)이 깔린 칸보다 많으면 마지막 칸을 복제해 채운다 (Refresh)
    private void EnsurePipCount(int count)
    {
        if (ticketPips.Length == 0 || count <= ticketPips.Length)
        {
            return;
        }

        var pips = new Image[count];
        Array.Copy(ticketPips, pips, ticketPips.Length);

        Image last = ticketPips[^1];
        for (int i = ticketPips.Length; i < count; i++)
        {
            pips[i] = Instantiate(last, last.transform.parent);
            pips[i].name = $"{last.name} ({i})";
            // 머리 줄은 가로 배치라 형제 순서가 곧 위치다 — 끝에 붙으면 [X] 뒤로 간다
            pips[i].transform.SetSiblingIndex(pips[i - 1].transform.GetSiblingIndex() + 1);
        }

        ticketPips = pips;
    }

    // 도전권을 그린다 (Start · OnEnable · RaidModel.Changed 구독)
    private void Refresh()
    {
        EnsurePipCount(_raid.TicketCap);

        // 상한보다 많은 칸은 끈다 — 상한이 줄 일은 없지만 접속 직후 기본값(3)에서 시작한다
        for (int i = 0; i < ticketPips.Length; i++)
        {
            ticketPips[i].gameObject.SetActive(i < _raid.TicketCap);
            ticketPips[i].color = i < _raid.TicketCount ? filledColor : emptyColor;
        }

        ticketText.text = _raid.HasStatus
            ? $"{_raid.TicketCount}/{_raid.TicketCap}  {Lang.Get(_raid.IsTicketFull ? "UI.Raid.TicketFull" : "UI.Raid.TicketRecharge")}"
            : "";

        StopRechargeWait();

        if (_raid.HasStatus && !_raid.IsTicketFull && _raid.NextRechargeUnixMs > 0)
        {
            _recharge = new CancellationTokenSource();
            RequestAfterRechargeAsync(_recharge.Token).Forget();
        }
    }

    // 충전 시각까지 기다렸다 상태를 다시 청한다 — 응답이 오면 'Refresh'가 다음 기다림을 새로 건다.
    private async UniTaskVoid RequestAfterRechargeAsync(CancellationToken ct)
    {
        long remaining = _raid.NextRechargeUnixMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        await UniTask.Delay(TimeSpan.FromMilliseconds(Math.Max(MinRetryMs, remaining + 1000)), ignoreTimeScale: true, cancellationToken: ct);

        _raid.RequestStatus();
    }

    private void StopRechargeWait()
    {
        _recharge?.Cancel();
        _recharge?.Dispose();
        _recharge = null;
    }

    // 도움말 — 편성 · 전투 · 도전권 · 보상
    private static TooltipContent BuildGuideTooltip()
        => new TooltipContent(Lang.Get("UI.Raid.HelpTitle"))
            .Row(Lang.Get("UI.Raid.HelpParty"), "")
            .Row(Lang.Get("UI.Raid.HelpBattle"), "")
            .Row(Lang.Get("UI.Raid.HelpTicket"), "")
            .Row(Lang.Get("UI.Raid.HelpReward"), "");
}
