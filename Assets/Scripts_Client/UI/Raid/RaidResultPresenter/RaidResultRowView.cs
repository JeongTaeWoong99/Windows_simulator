using TMPro;
using UnityEngine;

// 결과 표의 한 줄 — 아이콘 · 이름 · 준 피해 · 남은 체력. 캐릭터와 보스(졌을 때만)가 같은 줄을 쓴다.
public class RaidResultRowView : MonoBehaviour
{
    private const float FallenAlpha = 0.55f;

    [CenterHeader("참조")]
    [SerializeField, Tooltip("아이콘 (ItemIconView 프리팹)")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("이름")]
    private TMP_Text nameText = null!;

    [SerializeField, Tooltip("준 피해")]
    private TMP_Text damageText = null!;

    [SerializeField, Tooltip("남은 체력 — '80 / 100'")]
    private TMP_Text healthText = null!;

    [SerializeField, Tooltip("쓰러졌으면 흐려지는 줄 전체")]
    private CanvasGroup group = null!;

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(icon,       nameof(icon));
        this.RequireRef(nameText,   nameof(nameText));
        this.RequireRef(damageText, nameof(damageText));
        this.RequireRef(healthText, nameof(healthText));
        this.RequireRef(group,      nameof(group));
    }

    public void Bind(in ItemIconContent content, string displayName, int damageDealt, int health, int maxHealth)
    {
        icon.Bind(content);

        nameText.text   = displayName;
        damageText.text = $"{damageDealt:N0}";
        healthText.text = $"{health:N0} / {maxHealth:N0}";
        group.alpha     = health > 0 ? 1f : FallenAlpha;
    }
}
