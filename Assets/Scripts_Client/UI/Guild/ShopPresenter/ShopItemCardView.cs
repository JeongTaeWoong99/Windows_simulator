using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 상점 품목 카드 한 장 — 아이콘 · 이름 · 효과 · 보유 수 · [1개] · [10개] ('ShopPresenter'가 Bind한다).
// 무엇을 팔지 · 값 · 잠금은 Presenter가 정하고, 카드는 받은 값을 그리고 누름을 위로 던지기만 한다.
public class ShopItemCardView : MonoBehaviour
{
    [CenterHeader("품목")]
    [SerializeField, Tooltip("품목 아이콘 (ItemIconView 프리팹)")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("품목 이름")]
    private TMP_Text nameText = null!;

    [SerializeField, Tooltip("효과 한 줄 — '레이드 체력 +15%'")]
    private TMP_Text effectText = null!;

    [SerializeField, Tooltip("보유 수 — '보유 3개'")]
    private TMP_Text ownedText = null!;

    [CenterHeader("1개")]
    [SerializeField, Tooltip("1개 사기. OnClick은 코드가 연결하므로 인스펙터에서 비워 둔다")]
    private Button singleButton = null!;

    [SerializeField, Tooltip("버튼 머리줄 — '1개'")]
    private TMP_Text singleCountText = null!;

    [SerializeField, Tooltip("1개 값")]
    private TMP_Text singleCostText = null!;

    [CenterHeader("10개")]
    [SerializeField, Tooltip("10개 사기. OnClick은 코드가 연결하므로 인스펙터에서 비워 둔다")]
    private Button multiButton = null!;

    [SerializeField, Tooltip("버튼 머리줄 — '10개'")]
    private TMP_Text multiCountText = null!;

    [SerializeField, Tooltip("10개 값")]
    private TMP_Text multiCostText = null!;

    // 사기 버튼을 눌렀다 — true면 10개 쪽이다
    public event Action<bool>? BuyClicked;

    private long _singleCost;
    private long _multiCost;

    // 필수 참조 검증 · 버튼 배선 — Presenter가 Bind를 부르기 전에 끝나 있어야 한다 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(icon,            nameof(icon));
        this.RequireRef(nameText,        nameof(nameText));
        this.RequireRef(effectText,      nameof(effectText));
        this.RequireRef(ownedText,       nameof(ownedText));
        this.RequireRef(singleButton,    nameof(singleButton));
        this.RequireRef(singleCountText, nameof(singleCountText));
        this.RequireRef(singleCostText,  nameof(singleCostText));
        this.RequireRef(multiButton,     nameof(multiButton));
        this.RequireRef(multiCountText,  nameof(multiCountText));
        this.RequireRef(multiCostText,   nameof(multiCostText));

        singleButton.onClick.AddListener(() => BuyClicked?.Invoke(false));
        multiButton.onClick.AddListener(() => BuyClicked?.Invoke(true));

        // 실행 중에 프리팹으로 만들어져 씬 시작 때의 틀 입히기를 놓친다 — 여기서 입힌다
        UiSkin.Apply(this);
    }

    // 품목 하나를 그린다 (처음과 언어 변경 때).
    //   singleLabel · multiLabel : 버튼 머리줄 — '1개' · '10개'
    public void Bind(string itemName, string effect, in ItemIconContent iconContent,
                     string singleLabel, long singleCost, string multiLabel, long multiCost)
    {
        nameText.text        = itemName;
        effectText.text      = effect;
        singleCountText.text = singleLabel;
        multiCountText.text  = multiLabel;

        icon.Bind(iconContent);

        _singleCost = singleCost;
        _multiCost  = multiCost;
    }

    // 보유 수 · 버튼 잠금 · 값 색을 지금 상태에 맞춘다 (골드·인벤토리 변경 · 대기 시작/종료).
    //   isWaiting : 앞 요청의 응답을 기다리는 중 — 둘 다 잠근다. 값 색은 골드만 본다
    public void SetState(string owned, long gold, bool isWaiting)
    {
        ownedText.text = owned;

        singleButton.interactable = !isWaiting && gold >= _singleCost;
        multiButton.interactable  = !isWaiting && gold >= _multiCost;

        singleCostText.text = CostText(_singleCost, gold);
        multiCostText.text  = CostText(_multiCost, gold);
    }

    // 값 글자 — 골드가 모자라면 경고색, 아니면 재화색 (양피지 버튼 위 — 진한 금)
    private static string CostText(long cost, long gold)
        => UIRichText.Paint($"{cost:N0} G", gold < cost ? UIThemeRole.Negative : UIThemeRole.HighlightDark);
}
