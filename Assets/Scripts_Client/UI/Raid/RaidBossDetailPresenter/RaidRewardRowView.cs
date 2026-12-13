using TMPro;
using UnityEngine;

// 승리 보상 한 칸(2열) — 아이콘 · 이름 · 그 아래 덧붙임('우편으로' · '0.5%'). 값은 'RaidBossDetailPresenter'가 완성해 넘긴다.
public class RaidRewardRowView : MonoBehaviour
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("왼쪽 아이콘 칸 (ItemIconView 프리팹)")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("보상 이름")]
    private TMP_Text nameText = null!;

    [SerializeField, Tooltip("이름 아래 덧붙임 — 받는 길 · 확률")]
    private TMP_Text noteText = null!;

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(icon,     nameof(icon));
        this.RequireRef(nameText, nameof(nameText));
        this.RequireRef(noteText, nameof(noteText));
    }

    public void Bind(in ItemIconContent content, string displayName, string note)
    {
        icon.Bind(content);

        nameText.text = displayName;
        noteText.text = note;
    }
}
