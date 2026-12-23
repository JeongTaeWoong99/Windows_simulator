using GameData;
using MikaProtocol;
using TMPro;
using UnityEngine;

// 레이드 화면 가운데 — 고른 보스의 초상 · 체력/공격력/공격 주기 · 승리 보상.
// 능력치는 서버가 준 값('RaidBossInfo'), 보상은 'RaidBossTable'에서 읽는다 — 상자는 우편으로 오고, 나머지는 그 상자에서 나온다.
public class RaidBossDetailPresenter : MonoBehaviour
{
    [CenterHeader("보스")]
    [SerializeField, Tooltip("구획 제목 — '돌문 수호자  Lv 1'")]
    private TMP_Text titleText = null!;

    [SerializeField, Tooltip("초상 무대")]
    private RaidBossPortraitView portrait = null!;

    [SerializeField, Tooltip("체력 값")]
    private TMP_Text healthText = null!;

    [SerializeField, Tooltip("공격력 값")]
    private TMP_Text attackText = null!;

    [SerializeField, Tooltip("공격 주기 값 — '3.2초'")]
    private TMP_Text intervalText = null!;

    [CenterHeader("승리 보상")]
    [SerializeField, Tooltip("보상 줄 프리팹 (RaidRewardRowView)")]
    private RaidRewardRowView rewardPrefab = null!;

    [SerializeField, Tooltip("보상 줄이 들어가는 부모 (GridLayoutGroup 2열)")]
    private Transform rewardParent = null!;

    private UIRowList<RaidRewardRowView> _rewards = null!;
    private RaidModel                    _raid    = null!;

    private bool _isSubscribed;
    private bool _isReady; // Start 완료 여부 — OnEnable 재구독 가드

    // 참조 확보 → 구독 → 초기화 순서로 진행한다 (클라 공통 규약)
    private void Start()
    {
        this.RequireRef(titleText,    nameof(titleText));
        this.RequireRef(portrait,     nameof(portrait));
        this.RequireRef(healthText,   nameof(healthText));
        this.RequireRef(attackText,   nameof(attackText));
        this.RequireRef(intervalText, nameof(intervalText));
        this.RequireRef(rewardPrefab, nameof(rewardPrefab));
        this.RequireRef(rewardParent, nameof(rewardParent));

        _raid    = Services.Get<RaidModel>();
        _rewards = new UIRowList<RaidRewardRowView>(rewardPrefab, rewardParent);

        Subscribe();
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

    // 고른 보스 구독 (Start · OnEnable에서 호출)
    private void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        _isSubscribed = true;

        _raid.SelectionChanged += Redraw;
        Lang.Changed           += Redraw;
    }

    // 구독 해제 (OnDisable에서 호출)
    private void Unsubscribe()
    {
        if (!_isSubscribed)
        {
            return;
        }

        _isSubscribed = false;

        _raid.SelectionChanged -= Redraw;
        Lang.Changed           -= Redraw;
    }

    private void Redraw()
    {
        RaidBossInfo? boss = _raid.SelectedBoss;

        if (boss == null)
        {
            titleText.text    = "";
            healthText.text   = "-";
            attackText.text   = "-";
            intervalText.text = "-";

            portrait.Bind(null, isStandIn: false);
            _rewards.HideFrom(0);

            return;
        }

        titleText.text    = $"{RaidModel.BossName(boss.BossTID)}  <size=75%>Lv {boss.Level}</size>";
        healthText.text   = $"{boss.Health:N0}";
        attackText.text   = $"{boss.Attack:N0}";
        intervalText.text = RaidText.Seconds(boss.AttackIntervalMs);

        portrait.Bind(VisualCatalog.RaidBossBodyOf(boss.BossTID, out bool isStandIn), isStandIn);
        DrawRewards(boss.BossTID);
    }

    // 상자 → 상자에서 나오는 골드 · 보스 전용 재료 · 추가 아이템 · 등급별 아티팩트
    private void DrawRewards(int bossTid)
    {
        int used = 0;

        if (RaidModel.TryGetBossRow(bossTid, out RaidBossTableRow row))
        {
            if (row.RewardBoxItemTID > 0)
            {
                _rewards.Get(used++).Bind(ItemIconContent.ForItem(row.RewardBoxItemTID, 1),
                                          GameDataLoader.GetItemName(row.RewardBoxItemTID),
                                          Lang.Get("UI.Raid.RewardByMail"));
            }

            if (row.RewardGold > 0)
            {
                _rewards.Get(used++).Bind(ItemIconContent.ForGold(), $"{row.RewardGold:N0} G", Lang.Get("UI.Raid.RewardSure"));
            }

            if (row.RewardMaterialTID > 0)
            {
                // 수량은 상자마다 굴린다(T-253) — 아이콘에는 수량을 싣지 않고, 보조 줄에 '2~4개'로 적는다
                _rewards.Get(used++).Bind(ItemIconContent.ForItem(row.RewardMaterialTID, 1),
                                          GameDataLoader.GetItemName(row.RewardMaterialTID),
                                          MaterialCountText(row.RewardMaterialCounts));
            }

            // 추가 아이템(큰 회복 물약 등) — 아티팩트와 따로 굴린다. 0이면 없는 보스다
            if (row.RewardBonusItemTID > 0)
            {
                _rewards.Get(used++).Bind(ItemIconContent.ForItem(row.RewardBonusItemTID, 1),
                                          GameDataLoader.GetItemName(row.RewardBonusItemTID),
                                          $"{row.BonusItemChancePermille / 10f:0.#}%");
            }

            // 아티팩트는 상자 1개에서 최대 1개 — 확률은 같은 칸의 '‰'
            for (int i = 0; i < row.RewardArtifactTIDs.Length; i++)
            {
                _rewards.Get(used++).Bind(ItemIconContent.ForArtifact(row.RewardArtifactTIDs[i], 1),
                                          GameDataLoader.GetArtifactName(row.RewardArtifactTIDs[i]),
                                          $"{row.ArtifactChancePermilles[i] / 10f:0.#}%");
            }
        }

        _rewards.HideFrom(used);
    }

    // 재료 수량 후보 → '2~4개 · 상자에서 확정'. 후보가 하나뿐이면 범위 없이 그 수량만 적는다
    private static string MaterialCountText(int[] counts)
    {
        if (counts.Length == 0)
        {
            return Lang.Get("UI.Raid.RewardSure");
        }

        int min = counts[0];
        int max = counts[0];

        foreach (int count in counts)
        {
            min = Mathf.Min(min, count);
            max = Mathf.Max(max, count);
        }

        return min == max
            ? Lang.Format("UI.Raid.RewardSureCount", min)
            : Lang.Format("UI.Raid.RewardSureRange", min, max);
    }
}
