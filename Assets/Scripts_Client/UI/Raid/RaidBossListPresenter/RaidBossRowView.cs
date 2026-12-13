using System;
using MikaProtocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 보스 목록의 한 줄 — 초상 · 이름 · 'Lv 1 · 체력 230 · 공격력 8'. 누르면 고른다.
public class RaidBossRowView : MonoBehaviour
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("초상 칸 (ItemIconView 프리팹)")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("보스 이름")]
    private TMP_Text nameText = null!;

    [SerializeField, Tooltip("레벨 · 체력 · 공격력")]
    private TMP_Text statText = null!;

    [SerializeField, Tooltip("줄 전체 버튼")]
    private Button button = null!;

    [SerializeField, Tooltip("고른 줄에만 켜는 금 테두리")]
    private GameObject selectedFrame = null!;

    // 이 줄을 누름 — 보스 TID
    public event Action<int>? Clicked;

    private int _bossTid;

    // 필수 참조 검증 · 배선 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(icon,          nameof(icon));
        this.RequireRef(nameText,      nameof(nameText));
        this.RequireRef(statText,      nameof(statText));
        this.RequireRef(button,        nameof(button));
        this.RequireRef(selectedFrame, nameof(selectedFrame));

        button.onClick.AddListener(() => Clicked?.Invoke(_bossTid));
    }

    public void Bind(RaidBossInfo boss, bool isSelected)
    {
        _bossTid = boss.BossTID;

        icon.Bind(RaidText.BossIcon(boss.BossTID));

        nameText.text = RaidModel.BossName(boss.BossTID);
        statText.text = $"Lv {boss.Level} · {Lang.Get("UI.Raid.Health")} {boss.Health:N0} · {Lang.Get("UI.Raid.Attack")} {boss.Attack:N0}";

        selectedFrame.SetActive(isSelected);
    }
}
