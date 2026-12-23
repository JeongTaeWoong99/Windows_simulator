using System;
using MikaProtocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 전투 결과 창 — 승패 · 까닭 · 누가 얼마나 때리고 얼마나 남았는지 · 보상과 도전권 · [확인] · [다시 도전].
// 전투 화면('RaidBattlePresenter') 위에 뜬다. 보상 상자는 이미 우편으로 갔다 — 여기서 받는 것은 없다.
public class RaidResultPresenter : MonoBehaviour
{
    [CenterHeader("승패")]
    [SerializeField, Tooltip("'승리' · '패배'")]
    private TMP_Text titleText = null!;

    [SerializeField, Tooltip("까닭 — '18.4초 만에 쓰러뜨렸다'")]
    private TMP_Text reasonText = null!;

    [SerializeField, Tooltip("승리 글자색")]
    private Color victoryColor = new Color32(0xF2, 0xC1, 0x4E, 0xFF);

    [SerializeField, Tooltip("패배 글자색")]
    private Color defeatColor = new Color32(0xD8, 0xC8, 0xA4, 0xFF);

    [CenterHeader("표")]
    [SerializeField, Tooltip("결과 줄 프리팹 (RaidResultRowView)")]
    private RaidResultRowView rowPrefab = null!;

    [SerializeField, Tooltip("줄이 들어가는 부모")]
    private Transform rowParent = null!;

    [CenterHeader("보상 · 버튼")]
    [SerializeField, Tooltip("보상과 남은 도전권")]
    private TMP_Text rewardText = null!;

    [SerializeField, Tooltip("[확인]. OnClick은 코드가 연결한다")]
    private Button confirmButton = null!;

    [SerializeField, Tooltip("[다시 도전]. OnClick은 코드가 연결한다")]
    private Button retryButton = null!;

    [SerializeField, Tooltip("어두운 바탕 위의 창 판 — 열릴 때 튀어나온다")]
    private RectTransform panel = null!;

    private UIRowList<RaidResultRowView>? _rows;

    public bool IsOpen => gameObject.activeSelf;

    public event Action? Closed;         // [확인]
    public event Action? RetryRequested; // [다시 도전]

    // 결과를 채우고 띄운다 (재생이 끝난 RaidBattlePresenter)
    public void Show(S_RaidChallengeResponse battle, RaidBattleTimeline timeline)
    {
        Wire();

        bool won = battle.Outcome == ERaidBattleOutcome.Victory;

        titleText.text  = Lang.Get(won ? "UI.Raid.Victory" : "UI.Raid.Defeat");
        titleText.color = won ? victoryColor : defeatColor;
        reasonText.text = ReasonOf(battle);
        rewardText.text = RewardOf(battle, won);

        retryButton.interactable = battle.TicketCount > 0;

        DrawRows(battle, timeline);
        PanelTransition.SetActive(gameObject, true, panel);
    }

    // 연출 없이 치운다 — 다음 전투를 시작할 때 (RaidBattlePresenter.Play)
    public void Hide() => gameObject.SetActive(false);

    // 참조 확보 → 배선 (Show에서 한 번)
    private void Wire()
    {
        if (_rows != null)
        {
            return;
        }

        this.RequireRef(titleText,     nameof(titleText));
        this.RequireRef(reasonText,    nameof(reasonText));
        this.RequireRef(rowPrefab,     nameof(rowPrefab));
        this.RequireRef(rowParent,     nameof(rowParent));
        this.RequireRef(rewardText,    nameof(rewardText));
        this.RequireRef(confirmButton, nameof(confirmButton));
        this.RequireRef(retryButton,   nameof(retryButton));
        this.RequireRef(panel,         nameof(panel));

        _rows = new UIRowList<RaidResultRowView>(rowPrefab, rowParent);

        confirmButton.onClick.AddListener(() => Closed?.Invoke());
        retryButton.onClick.AddListener(() => RetryRequested?.Invoke());
    }

    private static string ReasonOf(S_RaidChallengeResponse battle) => battle.Outcome switch
    {
        ERaidBattleOutcome.Victory       => Lang.Format("UI.Raid.ReasonVictory", $"{battle.DurationMs / 1000f:0.0}"),
        ERaidBattleOutcome.PartyDefeated => Lang.Get("UI.Raid.ReasonDefeated"),
        _                                => Lang.Format("UI.Raid.ReasonTimeout", RaidModel.BattleTimeLimit / 1000),
    };

    // '돌문 수호자 보상 상자 × 1을 우편으로 보냈다 · 도전권 2 / 3'
    private static string RewardOf(S_RaidChallengeResponse battle, bool won)
    {
        string tickets = Lang.Format("UI.Raid.TicketLeft", battle.TicketCount, Services.Get<RaidModel>().TicketCap);

        if (!won)
        {
            return $"{Lang.Get("UI.Raid.TicketKept")} · {tickets}";
        }

        return battle.RewardBoxItemTID > 0
            ? $"{Lang.Format("UI.Raid.RewardSent", GameDataLoader.GetItemName(battle.RewardBoxItemTID))} · {tickets}"
            : tickets;
    }

    // 편성 순서대로. 졌을 때만 맨 아래에 보스를 더한다 — 얼마나 남았는지가 다음 편성의 기준이다.
    // 이기면 보스는 늘 체력 0이라 줄이 알려 주는 것이 없다(2026-12-13 사용자).
    private void DrawRows(S_RaidChallengeResponse battle, RaidBattleTimeline timeline)
    {
        PlayerDataModel data = Services.Get<PlayerDataModel>();

        for (int i = 0; i < battle.Party.Count; i++)
        {
            RaidParticipantInfo member = battle.Party[i];

            _rows!.Get(i).Bind(ItemIconContent.ForCharacter(data.GetCharacterTid(member.CharacterId)),
                               data.GetCharacterName(member.CharacterId),
                               timeline.DamageDealtBy(i), member.RemainingHealth, member.InitialHealth);
        }

        int shown = battle.Party.Count;

        if (battle.Outcome != ERaidBattleOutcome.Victory)
        {
            _rows!.Get(shown++).Bind(RaidText.BossIcon(battle.BossTID), RaidModel.BossName(battle.BossTID),
                                     timeline.DamageDealtBy(timeline.BossIndex), battle.BossRemainingHealth, battle.BossInitialHealth);
        }

        _rows!.HideFrom(shown);
    }
}
