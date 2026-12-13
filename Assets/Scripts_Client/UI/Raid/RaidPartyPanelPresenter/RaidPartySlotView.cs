using TMPro;
using UnityEngine;

// 편성 요약의 한 칸 — '1번 이름'과 아이콘. 빈 자리면 점선 칸과 '빈 칸'.
public class RaidPartySlotView : MonoBehaviour
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("캐릭터 아이콘 (ItemIconView 프리팹) — 빈 자리면 꺼진다")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("빈 자리 칸 — 사람이 없을 때만 켜진다")]
    private GameObject emptyBox = null!;

    [SerializeField, Tooltip("칸 아래 이름 — '1번 이름'")]
    private TMP_Text nameText = null!;

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(icon,     nameof(icon));
        this.RequireRef(emptyBox, nameof(emptyBox));
        this.RequireRef(nameText, nameof(nameText));
    }

    public void Bind(in ItemIconContent content, string label)
    {
        icon.gameObject.SetActive(true);
        emptyBox.SetActive(false);

        icon.Bind(content);
        nameText.text = label;
    }

    public void BindEmpty()
    {
        icon.gameObject.SetActive(false);
        emptyBox.SetActive(true);

        nameText.text = UIRichText.Paint(Lang.Get("UI.Raid.EmptySlot"), UIThemeRole.TextDisabled);
    }
}
