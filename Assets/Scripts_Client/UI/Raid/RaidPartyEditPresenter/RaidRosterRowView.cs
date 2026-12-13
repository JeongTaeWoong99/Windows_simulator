using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 편성 창 아래쪽의 보유 캐릭터 하나 — 아이콘 · 이름 · 능력치. 편성된 칸은 금 테두리와 'n번', 작업 중이면 흐리게.
public class RaidRosterRowView : MonoBehaviour
{
    private const float WorkingAlpha = 0.5f;

    [CenterHeader("참조")]
    [SerializeField, Tooltip("캐릭터 아이콘 (ItemIconView 프리팹)")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("이름 · 레벨")]
    private TMP_Text nameText = null!;

    [SerializeField, Tooltip("공격력 · 체력 · 속도 (작업 중이면 '작업 중')")]
    private TMP_Text statText = null!;

    [SerializeField, Tooltip("'1번' — 편성된 칸에만")]
    private TMP_Text orderText = null!;

    [SerializeField, Tooltip("편성된 칸에만 켜는 금 테두리")]
    private GameObject selectedFrame = null!;

    [SerializeField, Tooltip("칸 전체 버튼 — 넣기 · 빼기")]
    private Button button = null!;

    [SerializeField, Tooltip("작업 중이면 흐려지는 내용 묶음")]
    private CanvasGroup content = null!;

    // 이 칸을 누름 — 캐릭터 번호
    public event Action<long>? Clicked;

    private long _characterId;

    // 필수 참조 검증 · 배선 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(icon,          nameof(icon));
        this.RequireRef(nameText,      nameof(nameText));
        this.RequireRef(statText,      nameof(statText));
        this.RequireRef(orderText,     nameof(orderText));
        this.RequireRef(selectedFrame, nameof(selectedFrame));
        this.RequireRef(button,        nameof(button));
        this.RequireRef(content,       nameof(content));

        button.onClick.AddListener(() => Clicked?.Invoke(_characterId));
    }

    //   order     : 편성 자리(1부터). 편성되지 않았으면 0
    //   isWorking : 작업슬롯에 있다 — 흐리게. 누를 수는 있다(누르면 이유를 알린다)
    public void Bind(long characterId, in ItemIconContent iconContent, string title, string stat, int order, bool isWorking)
    {
        _characterId = characterId;

        icon.Bind(iconContent);

        nameText.text  = title;
        statText.text  = stat;
        orderText.text = order > 0 ? Lang.Format("UI.Raid.Order", order) : "";
        content.alpha  = isWorking ? WorkingAlpha : 1f;

        selectedFrame.SetActive(order > 0);
    }
}
