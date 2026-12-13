using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 편성 창 위쪽의 자리 하나 — 번호 · 아이콘 · 이름 · 능력치 · [◀](앞으로). 자리를 누르면 뺀다.
public class RaidPartyEditSlotView : MonoBehaviour
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("사람이 있을 때 켜지는 묶음 — 아이콘 · 이름 · 능력치")]
    private GameObject filledBox = null!;

    [SerializeField, Tooltip("빈 자리일 때 켜지는 안내 — '비어 있음'")]
    private GameObject emptyBox = null!;

    [SerializeField, Tooltip("캐릭터 아이콘 (ItemIconView 프리팹)")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("캐릭터 이름")]
    private TMP_Text nameText = null!;

    [SerializeField, Tooltip("공격력 · 체력 · 속도")]
    private TMP_Text statText = null!;

    [SerializeField, Tooltip("[◀] 한 자리 앞으로 — 1번 자리에는 없다")]
    private Button forwardButton = null!;

    [SerializeField, Tooltip("자리 전체 버튼 — 누르면 뺀다")]
    private Button removeButton = null!;

    public event Action? ForwardClicked;
    public event Action? RemoveClicked;

    // 필수 참조 검증 · 배선 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(filledBox,     nameof(filledBox));
        this.RequireRef(emptyBox,      nameof(emptyBox));
        this.RequireRef(icon,          nameof(icon));
        this.RequireRef(nameText,      nameof(nameText));
        this.RequireRef(statText,      nameof(statText));
        this.RequireRef(forwardButton, nameof(forwardButton));
        this.RequireRef(removeButton,  nameof(removeButton));

        forwardButton.onClick.AddListener(() => ForwardClicked?.Invoke());
        removeButton.onClick.AddListener(() => RemoveClicked?.Invoke());
    }

    public void Bind(in ItemIconContent content, string characterName, string stat, bool canMoveForward)
    {
        ShowFilled(true);

        icon.Bind(content);

        nameText.text = characterName;
        statText.text = stat;

        forwardButton.gameObject.SetActive(canMoveForward);
    }

    public void BindEmpty()
    {
        ShowFilled(false);
        forwardButton.gameObject.SetActive(false);
    }

    private void ShowFilled(bool on)
    {
        filledBox.SetActive(on);
        emptyBox.SetActive(!on);

        removeButton.interactable = on;
    }
}
