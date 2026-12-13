using System.Collections.Generic;
using MikaProtocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CharacterInfo = MikaProtocol.CharacterInfo; // UnityEngine에도 같은 이름이 있다

// 레이드 화면 오른쪽 — 저장된 편성 요약 · [편성] · 도전할 수 없는 까닭 · [도전].
// 도전 요청과 그 대기 표시를 이 화면이 맡고, 결과가 오면 전투 화면에 넘긴다. 결과 창의 [다시 도전]도 같은 길로 온다.
public class RaidPartyPanelPresenter : MonoBehaviour
{
    [CenterHeader("편성")]
    [SerializeField, Tooltip("능력치 세 칸의 줄 — 편성이 비면 끄고 'emptyText'를 켠다")]
    private GameObject statRow = null!;

    [SerializeField, Tooltip("편성 전체의 공격력 합")]
    private TMP_Text attackText = null!;

    [SerializeField, Tooltip("편성 전체의 체력 합")]
    private TMP_Text healthText = null!;

    [SerializeField, Tooltip("편성 전체의 초당 피해 합")]
    private TMP_Text dpsText = null!;

    [SerializeField, Tooltip("편성이 비었을 때의 안내")]
    private TMP_Text emptyText = null!;

    [SerializeField, Tooltip("편성 칸 3개 — 왼쪽이 1번(맨 앞)")]
    private RaidPartySlotView[] slots = null!;

    [SerializeField, Tooltip("[편성]. OnClick은 코드가 연결한다")]
    private Button editButton = null!;

    [CenterHeader("도전")]
    [SerializeField, Tooltip("도전할 수 없는 까닭 · 할 수 있으면 도전권 안내")]
    private TMP_Text noticeText = null!;

    [SerializeField, Tooltip("[도전]. OnClick은 코드가 연결한다")]
    private Button challengeButton = null!;

    [CenterHeader("여는 창")]
    [SerializeField, Tooltip("편성 창")]
    private RaidPartyEditPresenter partyEdit = null!;

    [SerializeField, Tooltip("전투 화면")]
    private RaidBattlePresenter battle = null!;

    private RaidModel         _raid = null!;
    private PlayerDataModel   _data = null!;
    private ServerWaitManager _wait = null!;

    // 보낸 도전의 대기. null이면 기다리는 요청이 없다.
    private ServerWaitHandle? _challengeWait;

    private bool _isSubscribed;
    private bool _isReady; // Start 완료 여부 — OnEnable 재구독 가드

    // 참조 확보 → 구독 → 배선 → 초기화 순서로 진행한다 (클라 공통 규약)
    private void Start()
    {
        this.RequireRef(statRow,         nameof(statRow));
        this.RequireRef(attackText,      nameof(attackText));
        this.RequireRef(healthText,      nameof(healthText));
        this.RequireRef(dpsText,         nameof(dpsText));
        this.RequireRef(emptyText,       nameof(emptyText));
        this.RequireRef(editButton,      nameof(editButton));
        this.RequireRef(noticeText,      nameof(noticeText));
        this.RequireRef(challengeButton, nameof(challengeButton));
        this.RequireRef(partyEdit,       nameof(partyEdit));
        this.RequireRef(battle,          nameof(battle));

        _raid = Services.Get<RaidModel>();
        _data = Services.Get<PlayerDataModel>();
        _wait = Services.Get<ServerWaitManager>();

        Subscribe();

        editButton.onClick.AddListener(partyEdit.Open);
        challengeButton.onClick.AddListener(Challenge);

        Redraw();

        _isReady = true;
    }

    // 껐다 켠 경우의 재구독 (Unity 메시지)
    private void OnEnable()
    {
        if (_isReady)
        {
            Subscribe();
            Redraw();
        }
    }

    // 구독 해제 (Unity 메시지)
    private void OnDisable()
    {
        Unsubscribe();
    }

    // 편성 · 도전권 · 캐릭터 능력치(장비 · 레벨) · 배치 구독 (Start · OnEnable에서 호출)
    private void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        _isSubscribed = true;

        _raid.Changed                += Redraw;
        _raid.SelectionChanged       += Redraw;
        _raid.ChallengeCompleted     += OnChallengeCompleted;
        _data.CharactersChanged      += Redraw;
        _data.EquipsChanged          += Redraw;
        _data.WorkStationSlotsChanged += Redraw;
        Lang.Changed                 += Redraw;
        battle.RetryRequested        += Challenge;
    }

    // 구독 해제 (OnDisable에서 호출)
    private void Unsubscribe()
    {
        if (!_isSubscribed)
        {
            return;
        }

        _isSubscribed = false;

        _raid.Changed                -= Redraw;
        _raid.SelectionChanged       -= Redraw;
        _raid.ChallengeCompleted     -= OnChallengeCompleted;
        _data.CharactersChanged      -= Redraw;
        _data.EquipsChanged          -= Redraw;
        _data.WorkStationSlotsChanged -= Redraw;
        Lang.Changed                 -= Redraw;
        battle.RetryRequested        -= Challenge;
    }

    #region 그리기

    private void Redraw()
    {
        IReadOnlyList<long> party = _raid.Party;

        int   attack = 0;
        int   health = 0;
        float dps    = 0f;

        for (int i = 0; i < slots.Length; i++)
        {
            CharacterInfo? character = i < party.Count ? _data.FindCharacter(party[i]) : null;

            if (character == null)
            {
                slots[i].BindEmpty();

                continue;
            }

            RaidStat stat = RaidStats.Of(_data, party[i]);

            attack += stat.Attack;
            health += stat.Health;
            dps    += stat.DamagePerSecond;

            slots[i].Bind(ItemIconContent.ForCharacter(character.CharacterTid),
                          $"{Lang.Format("UI.Raid.Order", i + 1)} {_data.GetCharacterName(party[i])}");
        }

        bool hasParty = party.Count > 0;

        statRow.SetActive(hasParty);
        emptyText.gameObject.SetActive(!hasParty);

        attackText.text = $"{attack:N0}";
        healthText.text = $"{health:N0}";
        dpsText.text    = $"{dps:N1}";
        emptyText.text  = Lang.Get("UI.Raid.PartyEmpty");

        string? blocked = _raid.BlockedReason();

        noticeText.text = blocked ?? Lang.Get("UI.Raid.TicketUseNotice");

        challengeButton.interactable = blocked == null && _challengeWait == null;
        editButton.interactable      = _raid.IsUnlocked;
    }

    #endregion

    #region 도전

    // 고른 보스에 도전한다 (challengeButton.onClick · RaidBattlePresenter.RetryRequested)
    private void Challenge()
    {
        if (_challengeWait != null)
        {
            return;
        }

        // [다시 도전]은 이 화면의 버튼 상태를 거치지 않는다 — 그사이 막혔으면 이유를 알린다
        string? blocked = _raid.BlockedReason();

        if (blocked != null)
        {
            _wait.RaiseRefusal(blocked);

            return;
        }

        if (!_raid.Challenge())
        {
            return;
        }

        _challengeWait = _wait.Begin(Lang.Get("UI.Raid.WaitChallenge"), onClosed: OnChallengeWaitClosed);
        Redraw();
    }

    // 도전 결과 — 성공이면 전투를 재생하고, 거절이면 이유를 알린다 (RaidModel.ChallengeCompleted 구독)
    private void OnChallengeCompleted(S_RaidChallengeResponse res)
    {
        if (res.Result != EResultCode.Ok)
        {
            _challengeWait?.Fail(ResultMessages.ToText(res.Result));

            // 거절 이유가 서버 쪽 상태(도전권 · 편성)라면 화면이 낡은 것이다
            _raid.RequestStatus();

            return;
        }

        _challengeWait?.Succeed();
        battle.Play(res);
    }

    // 대기가 닫힘 — 성공 · 실패 · 시간 초과 공통
    private void OnChallengeWaitClosed()
    {
        _challengeWait = null;
        Redraw();
    }

    #endregion
}
