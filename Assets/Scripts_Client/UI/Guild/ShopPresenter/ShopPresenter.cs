using System.Collections.Generic;
using GameData;
using MikaNetwork;
using MikaProtocol;
using UnityEngine;

// 상점 화면 — 길드 열의 [상점] 탭. 골드로 사는 품목마다 카드 한 장(1개 · 10개)을 둔다 (지금은 레이드 물약 3종 · T-242).
//
// ■ 품목은 'ShopTable'(Shop.xlsx)에서 읽는다
// 카드는 품목 수만큼 프리팹에서 한 번 만든다 — 엑셀에 품목이 늘면 화면도 저절로 는다.
// 뽑기권은 표에 있어도 내놓지 않는다('IsOnSale') — 캐릭터는 상자에서만 나온다(골드 뽑기 폐지 · #117).
//
// ■ 값은 서버가 정한다
// 클라는 품목과 개수만 보낸다. 10개 값은 'PriceGold × 10'으로 미리 보여 줄 뿐이다 — 서버도 같은 곱으로 받는다.
public class ShopPresenter : MonoBehaviour
{
    // 버튼 두 개의 구매 개수. 서버가 받는 범위는 1~50개다('InvalidShopRequest').
    private const int SingleCount = 1;
    private const int MultiCount  = 10;

    [CenterHeader("참조")]
    [SerializeField, Tooltip("품목 카드 프리팹 (ShopItemCardView)")]
    private ShopItemCardView cardPrefab = null!;

    [SerializeField, Tooltip("카드를 놓을 곳 (스크롤 Content)")]
    private Transform cardParent = null!;

    private readonly List<(ShopTableRow Row, ShopItemCardView Card)> _entries = new();

    private PlayerDataModel   _data    = null!;
    private NetworkManager    _network = null!;
    private ServerWaitManager _wait    = null!;

    // 진행 중인 구매 대기의 손잡이. 응답이 오면 결과를 보고하고, 무응답이면 스스로 타임아웃돼 잠금을 푼다.
    private ServerWaitHandle? _waitHandle;

    // 응답을 기다리는 중인가 — 연타로 두 번 나가면 골드가 두 번 빠지므로 버튼을 잠근다.
    private bool _isWaiting;

    // 마지막 구매의 개수 — 응답에 개수가 없어 완료 알림에 쓰려고 기억해 둔다.
    private int _lastCount;

    private bool _isSubscribed;
    private bool _isReady; // Start 완료 여부 — OnEnable 재구독 가드

    // 참조 확보 → 카드 만들기 → 구독 → 초기화 순서로 진행한다 (클라 공통 규약)
    private void Start()
    {
        this.RequireRef(cardPrefab, nameof(cardPrefab));
        this.RequireRef(cardParent, nameof(cardParent));

        _data    = Services.Get<PlayerDataModel>();
        _network = NetworkManager.Instance;
        _wait    = Services.Get<ServerWaitManager>();

        BuildCards();
        Subscribe();
        RedrawAll();

        _isReady = true;
    }

    // 껐다 켠 경우의 재구독 — 닫혀 있는 동안 골드·보유 수·언어가 바뀌었을 수 있어 다시 그린다 (Unity 메시지)
    private void OnEnable()
    {
        if (_isReady)
        {
            Subscribe();
            RedrawAll();
        }
    }

    // 구독 해제 (Unity 메시지)
    private void OnDisable()
    {
        Unsubscribe();
    }

    #region 구독

    // 구매 성공·실패 도착과 재화·인벤토리·언어 변경 구독 (Start · OnEnable에서 호출)
    private void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        _isSubscribed           = true;
        _data.ShopBuyCompleted += OnShopBuyCompleted;
        _data.ShopBuyFailed    += OnShopBuyFailed;
        _data.CurrencyChanged  += Refresh;
        _data.InventoryChanged += Refresh;
        Lang.Changed           += RedrawAll;
    }

    // 구독 해제 (OnDisable에서 호출)
    private void Unsubscribe()
    {
        if (!_isSubscribed)
        {
            return;
        }

        _isSubscribed           = false;
        _data.ShopBuyCompleted -= OnShopBuyCompleted;
        _data.ShopBuyFailed    -= OnShopBuyFailed;
        _data.CurrencyChanged  -= Refresh;
        _data.InventoryChanged -= Refresh;
        Lang.Changed           -= RedrawAll;
    }

    #endregion

    #region 초기화

    // 품목마다 카드를 만들고 버튼을 배선한다 (Start에서 한 번).
    private void BuildCards()
    {
        foreach (ShopTableRow row in GameDataLoader.GetShopItems())
        {
            if (!IsOnSale(row))
            {
                continue;
            }

            ShopItemCardView card = Instantiate(cardPrefab, cardParent);
            card.name = $"Shop Card {row.ShopTID}";

            // 반복 변수를 그대로 넘기면 모든 콜백이 마지막 값을 본다. 복사본을 캡처한다.
            int shopTid = row.ShopTID;
            card.BuyClicked += isMulti => Buy(shopTid, isMulti ? MultiCount : SingleCount);

            _entries.Add((row, card));
        }

        if (_entries.Count == 0)
        {
            ClientLogger.Error(ClientLogger.UI, "ShopTable에 팔 품목이 하나도 없다 — 상점이 빈다.", this);
        }
    }

    // 화면에 내놓는 품목인가 — 여는 풀이 있는 것(뽑기권)은 뺀다
    private static bool IsOnSale(ShopTableRow row) => GameDataLoader.GetOpenGachaId(row.ItemTID) == 0;

    #endregion

    #region 구매 요청

    // 'shopTid' 품목을 'count'개 산다 (카드의 BuyClicked에 코드로 연결).
    //
    // 로그인 전에 보내면 서버가 User를 못 찾아 조용히 버린다 — 보내기 전에 여기서 끊고 이유를 남긴다.
    private void Buy(int shopTid, int count)
    {
        if (_isWaiting)
        {
            return; // 앞 요청의 응답을 기다리는 중 — 연타 방지
        }

        if (!_data.IsLoggedIn)
        {
            ClientLogger.Warn(ClientLogger.Send, "상점 구매 요청을 보내지 않았다 — 로그인이 먼저다(서버가 응답 없이 버린다)");

            return;
        }

        _lastCount = count;

        _network.Send(new C_ShopBuyRequest { ShopTID = shopTid, Count = count });
        ClientLogger.Info(ClientLogger.Send, $"상점 구매 요청 — ShopTID={shopTid}, {count}개");

        // 대기 시작 — 로딩 표시·무응답 감시·알림은 ServerWaitManager가 공통으로 처리한다.
        _isWaiting = true;
        Refresh();
        _waitHandle = _wait.Begin(Lang.Format("UI.Shop.Wait", count), onClosed: OnWaitClosed);
    }

    // 대기가 끝났다(성공·실패·타임아웃 공통) — 버튼을 다시 연다 (ServerWaitManager.Begin의 onClosed)
    private void OnWaitClosed()
    {
        _isWaiting  = false;
        _waitHandle = null;
        Refresh();
    }

    // 구매 성공 도착 — 대기를 닫고 무엇을 샀는지 한 줄 알린다 (PlayerDataModel.ShopBuyCompleted 구독)
    private void OnShopBuyCompleted(int shopTid)
    {
        _waitHandle?.Succeed();

        string itemName = GameDataLoader.TryGetShopItem(shopTid, out ShopTableRow row)
            ? GameDataLoader.GetItemName(row.ItemTID)
            : shopTid.ToString();

        Services.Get<SoundManager>().PlaySfx(Sounds.AuctionBuy);
        _wait.RaiseToast(Lang.Format("UI.Shop.Bought", itemName, _lastCount));
    }

    // 구매 실패 도착 — 사유를 사람이 읽을 문구로 옮겨 알림에 띄운다 (PlayerDataModel.ShopBuyFailed 구독)
    private void OnShopBuyFailed(EResultCode code)
    {
        _waitHandle?.Fail(ResultMessages.ToText(code));
    }

    #endregion

    #region 표시 갱신

    // 카드 글씨까지 지금 언어로 다시 쓴다 (Start · OnEnable · Lang.Changed 구독).
    private void RedrawAll()
    {
        foreach ((ShopTableRow row, ShopItemCardView card) in _entries)
        {
            card.Bind(GameDataLoader.GetItemName(row.ItemTID), ItemUseLabel.Effect(row.ItemTID),
                      ItemIconContent.ForItem(row.ItemTID, 1L),
                      Lang.Format("UI.Shop.Count", SingleCount), row.PriceGold * SingleCount,
                      Lang.Format("UI.Shop.Count", MultiCount),  row.PriceGold * MultiCount);
        }

        Refresh();
    }

    // 보유 수와 버튼 잠금을 지금 상태에 맞춘다 (재화·인벤토리 변경 · 대기 시작/종료).
    // ※ 클라 판단은 표시용일 뿐이다. 실제 거절은 서버가 한다('NotEnoughCurrency' · 'StorageFull').
    private void Refresh()
    {
        foreach ((ShopTableRow row, ShopItemCardView card) in _entries)
        {
            card.SetState(Lang.Format("UI.Shop.Owned", $"{_data.GetItemCount(row.ItemTID):N0}"), _data.Gold, _isWaiting);
        }
    }

    #endregion
}
