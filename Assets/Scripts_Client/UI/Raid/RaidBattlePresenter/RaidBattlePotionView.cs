using System.Collections.Generic;
using DG.Tweening;
using MikaProtocol;
using TMPro;
using UnityEngine;

// 전투 화면 오른쪽 아래 — 가져온 물약과 남은 수. 하나 마실 때마다 그 칸이 튀고 수가 준다 (2026-12-14 사용자).
// 하나도 가져오지 않았으면 통째로 꺼진다.
public class RaidBattlePotionView : MonoBehaviour
{
    private const float EmptyAlpha   = 0.35f; // 다 마신 칸
    private const float PunchScale   = 0.35f;
    private const float PunchSeconds = 0.4f;

    [CenterHeader("참조")]
    [SerializeField, Tooltip("제목 — '물약 2 / 5' (남은 수 / 가져온 수)")]
    private TMP_Text titleText = null!;

    [SerializeField, Tooltip("물약 아이콘 (ItemIconView 프리팹) — 가져온 종류 순서. 남는 칸은 꺼진다")]
    private ItemIconView[] icons = null!;

    [SerializeField, Tooltip("다 마시면 흐려지는 칸 — 'icons'와 같은 순서")]
    private CanvasGroup[] iconGroups = null!;

    private readonly List<int> _itemTids = new List<int>(); // 칸 순서
    private readonly List<int> _lefts    = new List<int>(); // 칸마다 남은 수

    private int _total;

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(titleText, nameof(titleText));
    }

    // 전투를 시작할 때 한 번 (RaidBattlePresenter.SetupHud)
    public void Bind(IReadOnlyList<RaidPotionInfo> brought)
    {
        _itemTids.Clear();
        _lefts.Clear();
        _total = 0;

        foreach (RaidPotionInfo potion in brought)
        {
            _itemTids.Add(potion.ItemTID);
            _lefts.Add(potion.Count);
            _total += potion.Count;
        }

        gameObject.SetActive(_total > 0);

        for (int i = 0; i < icons.Length; i++)
        {
            bool used = i < _itemTids.Count;

            icons[i].gameObject.SetActive(used);

            if (used)
            {
                DrawSlot(i);
            }
        }

        DrawTitle();
    }

    // 하나 마셨다 (RaidBattlePresenter.ApplySip)
    public void Use(int itemTid)
    {
        int index = _itemTids.IndexOf(itemTid);

        if (index < 0 || index >= icons.Length || _lefts[index] <= 0)
        {
            return;
        }

        _lefts[index]--;
        DrawSlot(index);
        DrawTitle();

        Transform icon = icons[index].transform;

        icon.DOKill(complete: true);
        icon.DOPunchScale(Vector3.one * PunchScale, PunchSeconds, vibrato: 6).SetUpdate(true).SetLink(icon.gameObject);
    }

    private void DrawSlot(int index)
    {
        // 한 개 · 0개도 수를 적는다 — 'ForItem'은 1개면 수를 숨긴다
        ItemIconContent item = ItemIconContent.ForItem(_itemTids[index], 1);

        icons[index].Bind(new ItemIconContent(item.Rarity, item.Glyph, $"x{_lefts[index]}", null, item.Icon));
        iconGroups[index].alpha = _lefts[index] > 0 ? 1f : EmptyAlpha;
    }

    private void DrawTitle()
    {
        int left = 0;

        foreach (int count in _lefts)
        {
            left += count;
        }

        titleText.text = Lang.Format("UI.Raid.PotionTitle", left, _total);
    }
}
