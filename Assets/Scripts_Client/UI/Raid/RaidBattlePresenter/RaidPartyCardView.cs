using TMPro;
using UnityEngine;

// 전투 화면 왼쪽 아래의 파티 카드 하나 — 아이콘 · '1번 이름' · 체력. 쓰러지면 흐려진다.
public class RaidPartyCardView : MonoBehaviour
{
    private const float FallenAlpha = 0.45f;

    [CenterHeader("참조")]
    [SerializeField, Tooltip("캐릭터 아이콘 (ItemIconView 프리팹)")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("'1번 이름'")]
    private TMP_Text nameText = null!;

    [SerializeField, Tooltip("'80 / 100'")]
    private TMP_Text healthText = null!;

    [SerializeField, Tooltip("체력 막대")]
    private RaidHealthBarView healthBar = null!;

    [SerializeField, Tooltip("쓰러지면 흐려지는 카드 전체")]
    private CanvasGroup group = null!;

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(icon,       nameof(icon));
        this.RequireRef(nameText,   nameof(nameText));
        this.RequireRef(healthText, nameof(healthText));
        this.RequireRef(healthBar,  nameof(healthBar));
        this.RequireRef(group,      nameof(group));
    }

    public void Bind(in ItemIconContent content, string label, int maxHealth)
    {
        icon.Bind(content);
        nameText.text = label;

        SetHealth(maxHealth, maxHealth, instant: true);
    }

    public void SetHealth(int health, int maxHealth, bool instant = false)
    {
        healthText.text = $"{health:N0} / {maxHealth:N0}";
        healthBar.Set(maxHealth > 0 ? (float)health / maxHealth : 0f, instant);
        group.alpha = health > 0 ? 1f : FallenAlpha;
    }
}
