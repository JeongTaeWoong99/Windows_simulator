using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 물약 한 종류의 칸 — 아이콘(오른쪽 위 = 보유 수) · 가져갈 개수 · [−] [+]. 몇 개까지 되는지는 'RaidModel'이 정한다.
public class RaidPotionSlotView : MonoBehaviour
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("물약 아이콘 (ItemIconView 프리팹)")]
    private ItemIconView icon = null!;

    [SerializeField, Tooltip("아이콘에 마우스를 올리면 뜨는 설명 — 이름 · 회복량 · 보유")]
    private TooltipTrigger tooltip = null!;

    [SerializeField, Tooltip("가져갈 개수")]
    private TMP_Text countText = null!;

    [SerializeField, Tooltip("[−]. OnClick은 코드가 연결한다")]
    private Button minusButton = null!;

    [SerializeField, Tooltip("[+]. OnClick은 코드가 연결한다")]
    private Button plusButton = null!;

    // [−] · [+]를 누름 — 물약 TID · 늘릴 수(±1)
    public event Action<int, int>? StepClicked;

    private int _itemTid;

    // 필수 참조 검증 · 배선 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(icon,        nameof(icon));
        this.RequireRef(tooltip,     nameof(tooltip));
        this.RequireRef(countText,   nameof(countText));
        this.RequireRef(minusButton, nameof(minusButton));
        this.RequireRef(plusButton,  nameof(plusButton));

        minusButton.onClick.AddListener(() => StepClicked?.Invoke(_itemTid, -1));
        plusButton.onClick.AddListener(() => StepClicked?.Invoke(_itemTid, 1));
        tooltip.SetProvider(BuildTooltip);
    }

    // count — 가져갈 수 · owned — 보유 수 · canAdd — 하나 더 가져갈 수 있나(상한 · 보유량)
    public void Bind(int itemTid, int count, int owned, bool canAdd)
    {
        _itemTid = itemTid;

        icon.Bind(ItemIconContent.ForItem(itemTid, owned));

        countText.text           = UIRichText.Paint($"{count}", count > 0 ? UIThemeRole.TextDark : UIThemeRole.TextDisabled);
        minusButton.interactable = count > 0;
        plusButton.interactable  = canAdd;
    }

    private TooltipContent BuildTooltip()
        => new TooltipContent(GameDataLoader.GetItemName(_itemTid))
            .Grade(GameDataLoader.GetItemRarity(_itemTid))
            .Row(ItemUseLabel.Effect(_itemTid), "")
            .Row(Lang.Get("UI.Inventory.Owned"),
                 Lang.Format("UI.Inventory.CountUnit", $"{Services.Get<PlayerDataModel>().GetItemCount(_itemTid):N0}"));
}
