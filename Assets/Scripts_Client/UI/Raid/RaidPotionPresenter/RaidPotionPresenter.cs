using System.Collections.Generic;
using GameData;
using MikaProtocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 레이드 화면 오른쪽의 물약 칸 — 종류마다 가져갈 개수를 고른다 (#189).
// 고른 수는 'RaidModel'이 이 컴퓨터에 기억하고 도전할 때 함께 보낸다. 마시는 것은 서버가 정한다 — 체력이 기준 아래로 떨어지면 큰 회복부터 하나씩.
public class RaidPotionPresenter : MonoBehaviour
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("제목 — '물약 2 / 5'")]
    private TMP_Text titleText = null!;

    [SerializeField, Tooltip("언제 마시는지 한 줄 — '체력이 30% 이하가 되면 저절로 마십니다'")]
    private TMP_Text noticeText = null!;

    [SerializeField, Tooltip("물약 칸 — 왼쪽부터 회복이 적은 것. 종류보다 많으면 남는 칸은 꺼진다")]
    private RaidPotionSlotView[] slots = null!;

    [SerializeField, Tooltip("[물약 사기] — 길드 열의 상점 탭을 연다. OnClick은 코드가 연결하므로 인스펙터에서 비워 둔다")]
    private Button shopButton = null!;

    private RaidModel       _raid = null!;
    private PlayerDataModel _data = null!;

    private bool _isSubscribed;
    private bool _isReady; // Start 완료 여부 — OnEnable 재구독 가드

    // 참조 확보 → 구독 → 배선 → 초기화 순서로 진행한다 (클라 공통 규약)
    private void Start()
    {
        this.RequireRef(titleText,  nameof(titleText));
        this.RequireRef(noticeText, nameof(noticeText));
        this.RequireRef(shopButton, nameof(shopButton));

        _raid = Services.Get<RaidModel>();
        _data = Services.Get<PlayerDataModel>();

        Subscribe();

        foreach (RaidPotionSlotView slot in slots)
        {
            slot.StepClicked += _raid.ChangePotion;
        }

        shopButton.onClick.AddListener(() => Services.Get<UIManager>().OpenShop());

        Redraw();

        _isReady = true;
    }

    // 껐다 켠 경우의 재구독 (Unity 메시지)
    private void OnEnable()
    {
        if (_isReady)
        {
            Subscribe();
            Redraw();
        }
    }

    // 구독 해제 (Unity 메시지)
    private void OnDisable()
    {
        Unsubscribe();
    }

    // 고른 개수 · 보유량 · 상한과 기준을 올리는 특성 · 아티팩트 구독 (Start · OnEnable에서 호출)
    private void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        _isSubscribed = true;

        _raid.PotionsChanged   += Redraw;
        _data.InventoryChanged += Redraw;
        _data.TraitsChanged    += Redraw;
        _data.ArtifactsChanged += Redraw;
        Lang.Changed           += Redraw;
    }

    // 구독 해제 (OnDisable에서 호출)
    private void Unsubscribe()
    {
        if (!_isSubscribed)
        {
            return;
        }

        _isSubscribed = false;

        _raid.PotionsChanged   -= Redraw;
        _data.InventoryChanged -= Redraw;
        _data.TraitsChanged    -= Redraw;
        _data.ArtifactsChanged -= Redraw;
        Lang.Changed           -= Redraw;
    }

    private void Redraw()
    {
        List<ItemUseTableRow> kinds   = RaidModel.PotionKinds();
        List<RaidPotionInfo>  potions = _raid.PotionsToBring();

        int cap   = _raid.PotionCap;
        int total = 0;

        foreach (RaidPotionInfo potion in potions)
        {
            total += potion.Count;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            bool used = i < kinds.Count;

            slots[i].gameObject.SetActive(used);

            if (used)
            {
                int itemTid = kinds[i].ItemTID;
                int count   = potions.Find(potion => potion.ItemTID == itemTid)?.Count ?? 0;
                int owned   = _data.GetItemCount(itemTid);

                slots[i].Bind(itemTid, count, owned, canAdd: total < cap && count < owned);
            }
        }

        titleText.text  = Lang.Format("UI.Raid.PotionTitle", total, cap);
        noticeText.text = Lang.Format("UI.Raid.PotionNotice", $"{_raid.PotionThresholdPermille / 10f:0.#}");
    }
}
