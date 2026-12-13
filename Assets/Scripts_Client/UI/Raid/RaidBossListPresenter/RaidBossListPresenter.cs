using MikaProtocol;
using UnityEngine;

// 레이드 화면 왼쪽 — 보스 목록(잠긴 보스 포함). 줄을 누르면 그 보스를 고르고, 가운데 상세와 [도전]이 따라 바뀐다.
// 목록과 순서(레벨 순)는 'RaidModel.Bosses' 그대로다. 잠긴 보스는 여는 조건을 적어 함께 세운다.
public class RaidBossListPresenter : MonoBehaviour
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("보스 줄 프리팹 (RaidBossRowView)")]
    private RaidBossRowView rowPrefab = null!;

    [SerializeField, Tooltip("줄이 들어가는 부모 — 스크롤 Content(VerticalLayoutGroup)")]
    private Transform rowParent = null!;

    private UIRowList<RaidBossRowView> _rows = null!;
    private RaidModel                  _raid = null!;

    private bool _isSubscribed;
    private bool _isReady; // Start 완료 여부 — OnEnable 재구독 가드

    // 참조 확보 → 구독 → 초기화 순서로 진행한다 (클라 공통 규약)
    private void Start()
    {
        this.RequireRef(rowPrefab, nameof(rowPrefab));
        this.RequireRef(rowParent, nameof(rowParent));

        _raid = Services.Get<RaidModel>();
        _rows = new UIRowList<RaidBossRowView>(rowPrefab, rowParent, row => row.Clicked += _raid.SelectBoss);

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

    // 목록 · 고른 보스 구독 (Start · OnEnable에서 호출). 목록이 바뀔 때도 'SelectionChanged'가 함께 온다.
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
        for (int i = 0; i < _raid.Bosses.Count; i++)
        {
            RaidBossInfo boss = _raid.Bosses[i];

            string? lockReason = _raid.IsBossUnlocked(boss.BossTID) ? null : _raid.DescribeLock(boss.BossTID);

            _rows.Get(i).Bind(boss, boss == _raid.SelectedBoss, lockReason);
        }

        _rows.HideFrom(_raid.Bosses.Count);
    }
}
