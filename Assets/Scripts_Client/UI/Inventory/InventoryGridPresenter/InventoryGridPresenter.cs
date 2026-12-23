using System;
using System.Collections.Generic;
using DG.Tweening;
using GameData;
using MikaNetwork;
using MikaProtocol;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 인벤토리의 칸 격자. 탭이 무엇이든 **같은 격자 하나**가 그린다 —
// 지금 켜진 탭의 공급자('InventorySlotSource')에게 칸 배치를 받아 그대로 옮긴다.
//
// ■ 왜 탭마다 격자를 두지 않는가
// 자원·캐릭터·장비의 격자·스크롤·레이아웃이 완전히 같다. 같아야 할 것을 세 벌로 두면
// 한쪽만 고쳐지고, 씬 오브젝트도 세 배가 된다('Inventory 규칙.md'의 "탭이 달라도 격자는 하나다").
// 탭마다 다른 것은 **데이터와 표시 문구뿐**이라 그쪽만 공급자로 갈라 두었다.
//
// ■ 칸 프레임은 씬에 미리 깔려 있고, 칸 수만큼만 연다 (2026-10-15)
//   'Content' 아래의 'Slot (N)' 들이 프레임이고, 아이템 프리팹은 그 프레임의 자식으로
//   들어간다. Content 직속으로 만들면 프레임을 벗어나 레이아웃이 무너진다.
//   몇 칸을 열지는 'PlayerDataModel.GetStorageCapacity'가 답한다('ApplyCapacity') —
//   깔린 프레임이 모자라면 첫 프레임을 본뜬 원본으로 더 만들고, 넘는 프레임은 끈다. 지우지는 않는다.
//   씬에는 기본 칸 수(50)만큼 깔아 둔다 — 유저마다 칸이 늘어나는 확장(특성 등)이 와도 이 격자는 고칠 것이 없다.
//
// ■ 격자는 자리를 정하지 않는다 — i번째 칸에 i번째 프레임을 쓸 뿐이다
//   어느 개체가 몇 번 칸인지는 **서버**가 정하고(T-058), 공급자가 그 번호대로 앉힌다('InventorySlotSource.Arrange').
//   격자는 [정렬]·칸 이동을 **요청만** 한다 — 응답이 오면 'PlayerDataModel'이 칸 번호를 덮어쓰고 다시 그려진다.
//
// ■ 배치·장착 중인 개체도 **인벤토리에 남는다** (2026-09-25)
//   나가 있다고 목록에서 빼지 않는다 — 딤 처리 + '배' 마크로 구분하고, [정렬]에서만 맨 뒤로 민다.
//   나가 있는지는 공급자가 답한다('InventorySlotSource.IsAway') — 뜻이 탭마다 다르기 때문이다.
//
// ■ 빈 칸은 'Get'이 null로 답한다 (2026-09-25 · T-044)
//   장착·배치·판매로 개체가 빠져도 **그 칸은 비워 둔다** — 뒤의 것을 당겨 오지 않는다.
//   당겨 오면 장비 하나를 끼울 때마다 인벤토리 전체가 한 칸씩 밀려 보던 자리를 잃는다.
//
// ■ 칸은 파괴하지 않고 풀로 되돌린다
//   탭을 오갈 때마다 칸 수십 개를 만들고 부수면 상주 앱에서 GC가 쌓인다.
//   남는 칸은 'Clear()' 후 꺼 두었다가 다음 탭에서 다시 쓴다.
//
// ■ 칸의 표시 중 탭을 타는 것은 격자가 정한다
//   적성 스트립 · 레벨 배지 · 경험치 게이지는 캐릭터 탭에서만 켜진다. 판매 담김 표시는 탭마다 카트의 다른 목록을 본다.
//   '배' 마크는 캐릭터 탭에서 '배치 중', 장비 탭에서 '장착 중'으로 뜻이 갈린다 — 판정도 탭마다 다르다.
//   칸은 이 판단을 모른다 — 공급자가 만드는 완성값(`SlotData`)에 캐릭터 전용 필드를 끼우면
//   자원·가챠 칸까지 따라 두꺼워지므로, 탭을 아는 격자가 읽어서 넘긴다.
//
// ■ 우클릭 = 판매 목록에 담기 · 빼기 (자원·캐릭터·장비 탭)
//   칸('SlotView')은 우클릭을 이벤트로 던지기만 하고 무슨 뜻인지 모른다.
//   그것을 판매로 읽는 것이 여기다 — 자원은 TID, 캐릭터·장비는 개체 번호로 카트의 다른 목록에 담는다(T-075).
//   팔 수 없는 개체(일하는 캐릭터·끼고 있는 장비·마지막 캐릭터)는 담지 않고 사유를 알린다('EntityBlockText').
//   동선은 'Inventory 규칙.md'.
//
// ■ Ctrl+우클릭 = 경매 등록 (2026-10-03)
//   경매장을 열어 등록 화면에 그 물건을 골라 둔다('AuctionCanvasView.OpenRegister').
//   우클릭(즉시 판매)과 같은 손가락에 둔 이유 — 둘 다 "이것을 판다"이고, 값을 정할지만 다르다.
//
// ■ Ctrl+좌클릭 = 잠금 켜기·끄기 (캐릭터·장비 탭 · 2026-10-15 사용자 결정 · T-137 · 자원 탭 T-159)
//   잠긴 개체는 판매·경매 등록·응축 재료에서 빠진다(판정은 서버 — 클라는 'EntityBlockText'로 미리 막는다). 장착·배치는 그대로 된다.
//   자원은 칸이 아니라 종류(TID) 단위로 잠근다 — 수량 전부가 판매·경매에서 빠지고, 개봉·큐브 같은 사용은 그대로 된다.
//   목록이 다시 오지 않아 응답으로 캐시를 고친다('PlayerDataModel.OnEntityLockResponded'). 응축 창이 열려 있어도 Ctrl이면 잠금이 먼저다.
//
// ■ 끌어 놓기 = 칸 이동 (세 탭 · 2026-10-06 · T-044)
//   빈 칸에 놓으면 옮기고, 찬 칸에 놓으면 자리를 바꾼다. **서버 승인 뒤에 옮긴다** —
//   놓는 순간에는 이동 요청만 보내고, 칸은 응답이 온 뒤에 바뀐다(낙관적 갱신 없음 · 자리의 주인은 서버 DB).
//   찾기 중에는 막는다 — 거르는 동안 보이는 순서는 칸 번호가 아니다. 입력은 'InventorySlotDrag'가 받는다.
//
// ■ 좌클릭 = 상자 개봉 (자원 탭의 상자 칸) · 큐브 창 (장비 탭의 장비 칸 · T-095) · 응축 창 (캐릭터 탭 · T-130)
//   우클릭과 같은 구조다. 판매와 **입력 축을 나눠 쓰는 것**이 요점이다 —
//   한 조작에 두 뜻을 겹치면 눌러 보기 전에는 무엇이 일어날지 알 수 없다.
//   큐브 창·응축 창은 판매 목록 자리를 빌려 쓴다 — 우클릭(판매 담기)을 하면 닫아 판매 목록을 돌려준다.
//
// ■ 장비 탭의 아티팩트 칸 (T-151 · 2026-10-25 사용자 결정 — 'EquipSlotSource' 머리 주석)
//   우클릭(판매 담기) · Ctrl+좌클릭(잠금 — 번호 단위) · Ctrl+우클릭(경매 등록) · 끌어 옮기기는 장비와 같고,
//   좌클릭만 큐브 창 대신 **아티팩트 창**('ArtifactEquipPresenter')이다. 칸 번호는 장비와 한 격자다(T-188 · #87).
//   응축 창이 열린 동안 캐릭터 칸 좌클릭은 **재료 고르기**다 — 무엇을 할지는 응축 창이 정하고('OnCharacterClicked'),
//   칸이 대상·재료·못 넣음 중 무엇인지도 응축 창이 답한다('GetMark'). 격자는 그대로 그린다.
//
// ■ 들어온 칸은 한 번 반짝인다 (2026-10-10)
//   자원이 늘거나 새 개체가 생기면 숫자만 바뀌어 눈에 안 띄었다. 무엇이 들어왔는지는 공급자가 안다('InventorySlotSource' 획득 감지) —
//   격자는 칸을 그릴 때 'TakeGain'으로 꺼내 그 칸에 'SlotGainShine'을 한 번 돌린다.
//   - 한꺼번에 여럿이면 칸 순서대로 'ShineStagger'씩 늦춰 물결지게 한다 — 같은 프레임에 다 터지면 어디가 들어왔는지 안 읽힌다.
//     지연은 'MaxShineStagger'칸에서 멈춘다(10연차가 1초 넘게 이어지지 않게).
//   - 보이는 칸만 돈다(T-138) — 화면 밖 칸은 표시만 남았다가 스크롤로 들어올 때 반짝인다. 칸 하나 = 그림 둘 + Sequence 하나.
//   - 칸이 다른 개체로 다시 묶이거나(정렬 응답) 꺼지면 끊는다 — 남의 칸에서 반짝임이 이어지지 않게.
//   - 캐릭터 칸은 레벨이 올라도 반짝인다 — 금색 + 솟는 화살표('SlotGainShine.PlayLevelUp' · T-052).
//
// ■ 창고 격자도 이 클래스다 (2026-10-15 · T-126)
//   창고 화면(길드 열 창고 탭)의 격자는 **같은 컴포넌트를 'container = Warehouse'로 둔 것**이다. 칸·스크롤·끌기·정렬이 완전히 같고,
//   다른 것은 어느 보관함을 그리고 어디로 요청하는가뿐이다 — 공급자에 보관함을 넘기고('InventorySlotSource.Container') 요청에 실어 보낸다.
//   - 클릭 조작(판매·개봉·큐브·응축·잠금·경매)도 인벤토리 칸과 같다 — 창고는 칸의 위치일 뿐이다(T-163 · 이슈 #74). 큐브 창·응축 창도 같은 것을 가리킨다.
//   - 탭은 창고 화면('WarehousePresenter')이 인벤토리 탭을 따라 넘긴다 — 맞닿은 두 격자가 늘 같은 종류여야 끌어 넘길 수 있다.
//
// ■ 다른 격자에 놓으면 보관함 사이 이동이다 (T-126)
//   켜져 있는 격자들은 서로를 안다('Grids'). 끄는 동안 포인터가 **같은 탭인 다른 보관함 격자** 위에 있으면 그 칸을 덮고,
//   놓으면 'C_WarehouseTransferRequest'를 보낸다 — 빈 칸이면 그대로 들어가고, 찬 칸이면 서버가 스왑한다.
//   자원은 2개 이상이면 수량을 묻는다(판매 담기와 같은 팝업). 칸은 응답(양쪽 보관함의 바뀐 칸)이 온 뒤에 바뀐다.
//   칸이 아니라 격자 빈 곳에 놓으면 그 격자의 첫 빈 칸으로 보낸다.
public class InventoryGridPresenter : MonoBehaviour
{
    [CenterHeader("보관함")]
    [SerializeField, Tooltip("이 격자가 그리는 보관함 — 인벤토리 열의 격자는 Inventory, 창고 화면의 격자는 Warehouse")]
    private EContainer container = EContainer.Inventory;

    [CenterHeader("참조")]
    [SerializeField, Tooltip("칸 프리팹 (SlotView 포함) — 자원·캐릭터 어느 탭이든 같은 칸이다. 빈 프레임 안에 생성된다")]
    private SlotView slotPrefab = null!;

    [SerializeField, Tooltip("칸 프레임(Slot)들이 들어 있는 부모 — Inventory Scroll View Panel > Viewport > Content")]
    private Transform slotParent = null!;

    [SerializeField, Tooltip("찾기 결과가 0건일 때 격자 위에 겹치는 안내(바탕 + 문구). 흑백 칸만 남으면 고장과 구분되지 않는다")]
    private GameObject emptyNotice = null!;

    [SerializeField, Tooltip("이 격자의 스크롤. 찾기 조건이 바뀌면 맨 위로 올린다 — 결과는 앞으로 모인다")]
    private ScrollRect scrollRect = null!;

    // ※ 창고 격자도 같은 창 하나를 가리킨다 — 창고 것도 클릭 조작이 인벤토리와 같다(T-163 · 이슈 #74).
    [SerializeField, Tooltip("큐브 창 — 장비 칸을 좌클릭하면 그 장비로 연다 (창고 격자도 인벤토리 열의 같은 창을 넣는다)")]
    private EquipEnchantPresenter equipEnchant = null!;

    [SerializeField, Tooltip("응축 창 — 캐릭터 칸을 좌클릭하면 그 캐릭터로 열고, 열린 동안은 재료를 고른다 (창고 격자도 인벤토리 열의 같은 창을 넣는다)")]
    private CharacterCondensePresenter characterCondense = null!;

    [SerializeField, Tooltip("아티팩트 창 — 장비 탭의 아티팩트 칸을 좌클릭하면 연다 (창고 격자도 인벤토리 열의 같은 창을 넣는다)")]
    private ArtifactEquipPresenter artifactWindow = null!;

    // ※ 셋 다 이 오브젝트 자신에 붙는다 — 공급자가 없는 탭에서 격자를 끄지 않고 숨기는 데 쓴다('SetShown').
    [SerializeField, Tooltip("격자 자신의 하위 Canvas — 숨길 때 그리기만 끈다(Override Sorting 끔)")]
    private Canvas gridCanvas = null!;

    [SerializeField, Tooltip("격자 자신의 GraphicRaycaster — 숨기는 동안 클릭·휠을 받지 않게 함께 끈다")]
    private GraphicRaycaster gridRaycaster = null!;

    [SerializeField, Tooltip("격자 자신의 LayoutElement — 숨기는 동안 자리를 비운다(ignoreLayout)")]
    private LayoutElement gridLayout = null!;

    // 칸 프레임들 — 씬에 깔린 것 + 칸 수가 늘어 더 만든 것. 순서 = 칸 번호. 한 번 모아 두고 늘기만 한다.
    private readonly List<Transform> _frames = new List<Transform>();

    // 지금 연 프레임 수 = 칸 수. 그 뒤의 프레임은 꺼져 있다('ApplyCapacity').
    private int _openFrames;

    // 프레임을 더 만들 때 본뜨는 원본 — 칸(SlotView)이 들어가기 전의 첫 프레임을 복제해 꺼 둔다('CacheFrames').
    private Transform? _frameTemplate;

    // 프레임 i 안에 만들어 둔 칸. 아직 안 만들었으면 null이고, 안 쓰는 동안에는 꺼 둔다.
    private readonly List<SlotView?> _views = new List<SlotView?>();

    // 프레임 i 칸의 획득 반짝임. 처음 반짝일 때 붙이고 칸과 함께 돌려쓴다.
    private readonly List<SlotGainShine?> _shines = new List<SlotGainShine?>();

    // 한 번에 그리는 동안 이미 반짝이기 시작한 칸 수 — 다음 칸의 물결 지연을 정한다('Redraw' · 'OnScrollChanged' 첫머리에서 0)
    private int _shineOrder;

    // 물결 지연 한 칸 (초) · 지연이 더 늘지 않는 칸 수
    private const float ShineStagger    = 0.06f;
    private const int   MaxShineStagger = 8;

    // 지금 그려 둔 프레임 번호 범위 — 뷰포트에 걸치는 줄과 위아래 한 줄('ComputeVisibleRange'). 없으면 first > last.
    private int _visibleFirst = int.MaxValue;
    private int _visibleLast  = -1;

    // 'GetWorldCorners' 결과를 받는 칸 — 스크롤마다 배열을 새로 만들지 않는다.
    private static readonly Vector3[] Corners = new Vector3[4];

    // 캐릭터 칸에 넘길 적성 5종. 칸마다 새 배열을 만들지 않으려고 하나를 들고 재사용한다
    // — 칸이 받아 그리는 즉시 쓰임이 끝나므로 들고 있는 쪽이 하나여도 된다.
    private readonly byte[] _aptitudes = new byte[SlotView.AptitudeCount];

    // 적성 칸의 순서 = 산업. 화면 공용 표시 순서('IndustryLabel.DisplayOrder' — 발굴이 맨 끝)이고, 배치 화면의 산업 버튼도
    // 같은 순서로 만들어진다('WorkStationSelectPresenter.BuildIndustryList') — 두 화면이 맞아야 한다.
    // ※ 칸 툴팁의 적성 줄('CharacterSlotSource.BuildTooltip')도 이 순서를 탄다 — 스트립과 위아래가 같게 읽힌다.
    public static readonly EIndustryType[] StripIndustries = IndustryLabel.DisplayOrder;

    // 탭별 공급자. 여기 없는 탭은 "아직 데이터가 없는 탭"이고, 탭 줄이 그 버튼을 잠근다.
    private readonly Dictionary<InventoryTab, InventorySlotSource> _sources =
        new Dictionary<InventoryTab, InventorySlotSource>();

    private InventorySlotSource? _current;

    // 지금 열린 탭. 우클릭을 판매로 읽어도 되는 탭인지 여기서 가른다.
    private InventoryTab _currentTab = InventoryTab.Resource;

    // 판매 창이 칸을 모을 때 같은 것을 거르는 버퍼 — 모을 때마다 새로 만들지 않는다
    private readonly HashSet<long> _sellSeen = new HashSet<long>();

    // 칸을 다시 그렸다 — 판매 창이 자기 칸 목록을 따라 그린다('SellCartPresenter').
    public event Action? Redrawn;

    // 이 격자에서 우클릭으로 판매 목록에 담았다 — 판매 창이 이 격자의 칸을 늘어놓는다('SellCartPresenter').
    public event Action<InventoryGridPresenter>? SellToggled;

    private PlayerDataModel   _data    = null!;
    private SellCartModel     _cart    = null!;
    private UIManager         _ui      = null!;
    private KeyInputManager   _keys    = null!; // Ctrl+우클릭(경매 등록)·Ctrl+좌클릭(잠금) 판별 — 키는 이 매니저만 읽는다
    private NetworkManager    _network = null!;
    private ServerWaitManager _wait    = null!;

    // 진행 중인 개봉 대기의 손잡이. 응답이 오면 결과를 보고하고, 무응답이면 스스로 타임아웃된다.
    private ServerWaitHandle? _waitHandle;

    private bool _isOpeningBox;   // 개봉 응답을 기다리는 중인가 — 연타로 두 번 나가면 상자가 두 번 빠진다

    private long _useTargetCharacterId; // 비약을 먹인 캐릭터 — 성공 알림에 '어떤 캐릭터가 몇 레벨이 됐나'를 적는다(0 = 캐릭터 대상 아님)

    // 잠금 응답을 기다리는 개체 — 같은 개체를 연타하면 응답 전에 같은 값을 두 번 보낸다(T-137).
    // ※ 대상 종류와 짝으로 둔다 — 자원 TID와 캐릭터·장비 번호는 서로 겹칠 수 있다(T-159).
    private readonly HashSet<(ELockTarget, long)> _lockPending = new HashSet<(ELockTarget, long)>();

    // 진행 중인 [정렬]·칸 이동·보관함 사이 이동 요청의 대기. 응답 전에는 다음 요청을 보내지 않는다 —
    // 앞 응답이 오기 전의 칸 번호로 다시 보내면 서버와 화면이 엇갈린 칸을 가리킨다.
    // ※ 격자끼리 함께 쓴다(static) — 보관함 사이 이동은 두 보관함의 칸을 함께 바꾸므로 한쪽 대기 중에 다른 쪽도 보내면 안 된다.
    private static ServerWaitHandle? s_slotWaitHandle;

    // 지금 살아 있는 격자들 — 다른 격자 위에 놓았는지 찾을 때 본다('FindDropTarget'). 초기화 때 넣고 파괴될 때 뺀다.
    private static readonly List<InventoryGridPresenter> Grids = new List<InventoryGridPresenter>();

    // 지금 끌고 있는 칸의 프레임 번호. 끌지 않으면 -1.
    private int _dragFrom = -1;

    // 놓을 칸 덮개를 지금 띄운 격자 — 다른 보관함 격자 위를 지나면 그 격자다. 없으면 null.
    private InventoryGridPresenter? _highlightGrid;

    // 끌리는 칸 그림 — 처음 끌 때 한 번 만들어 계속 쓴다. 포인터를 가리지 않게 레이캐스트를 막지 않는다.
    private SlotView?      _ghost;
    private RectTransform? _ghostRoot;   // 그림을 띄우는 최상위 캔버스 — 스크롤 영역의 마스크에 잘리지 않게
    private Canvas?        _ghostCanvas;
    private CanvasGroup?   _ghostGroup;
    private Sequence?      _ghostSeq;    // 놓은 뒤 그림이 칸으로 날아가는 연출 ('FlyGhost')

    // 이동 요청이 성공하면 튈 칸 — 놓은 격자와 프레임 (T-177). 대기가 하나라 격자끼리 함께 쓴다.
    private static (InventoryGridPresenter Grid, int Frame)? s_landing;

    // 끌리는 그림의 투명도 · 놓은 칸으로 빨려 드는 시간 · 원래 칸으로 돌아가는 시간 (T-177)
    private const float GhostAlpha      = 0.85f;
    private const float GhostLandTime   = 0.12f;
    private const float GhostReturnTime = 0.2f;

    // 놓을 칸 위에 씌우는 어두운 덮개 — 처음 끌 때 한 번 만들어 계속 쓴다. 지금 덮은 프레임 번호(없으면 -1).
    private RectTransform? _dropHighlight;
    private int            _highlightedFrame = -1;

    // 끌리는 그림의 정렬 순서 — 열 캔버스(0)·'!Overlay Canvas'(100) 위에 그린다.
    // ※ 열 캔버스가 각자 'overrideSorting'이라 루트에 붙이기만 하면 **그 뒤에 깔려 안 보인다**(2026-10-06 실측).
    private const int GhostSortingOrder = 200;

    // 놓을 칸 덮개 색 — "여기 놓인다"만 느껴지게 살짝. 칸 내용이 비쳐야 무엇과 바뀌는지 보인다.
    private static readonly Color DropHighlightColor = new Color(0f, 0f, 0f, 0.5f);
    private bool _isCartSubscribed;
    private bool _isReady; // Start 완료 여부 — OnEnable 재구독 가드


    // 이 탭의 칸이 캐릭터인가. 적성 스트립·레벨 배지·경험치 게이지는 여기서만 켜진다.
    private bool IsCharacterTab => _currentTab == InventoryTab.Character;

    // 이 탭의 'Key'가 아이템 TID인가. 상자 개봉은 여기서만 연다.
    //
    // ⚠️ 캐릭터·장비 탭의 'Key'는 **개체 PK**라 상자 TID와 우연히 겹칠 수 있다 — 판매처럼 탭을 넓히지 않는다.
    private bool IsItemKeyTab => _currentTab == InventoryTab.Resource;

    // 인벤토리 격자인가 — 끌어 옮길 때의 방향 문구에만 쓴다. 클릭 조작은 두 격자가 같다(T-163).
    private bool IsInventory => container == EContainer.Inventory;

    // 사람이 읽는 보관함 이름 — 로그·대기 문구에 쓴다(지금 언어).
    private string ContainerLabel => Lang.Get(IsInventory ? "UI.Main.Inventory" : "UI.Inventory.Warehouse");

    // 이 격자가 지금 보이고 끌어 놓을 수 있나 — 다른 격자가 놓을 곳을 찾을 때 본다(숨은 격자는 빠진다 · 'SetShown').
    private bool IsDropReady => _isReady && isActiveAndEnabled && gridCanvas.enabled && _current != null;

    // 플레이마다 격자끼리 함께 쓰는 값을 비운다 (Unity 런타임 초기화 훅)
    // ※ 도메인 리로드를 끈 플레이에서도 지난 플레이의 격자·대기가 남지 않게 한다('ServerClock'과 같다).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        Grids.Clear();
        s_slotWaitHandle = null;
        s_landing        = null;
        s_lastOpener     = null;
    }

    // 마지막으로 상자·유물을 연 격자 — 결과 창의 [1개 더 감정]이 같은 격자에 다시 맡긴다('AppraiseAgain')
    private static InventoryGridPresenter? s_lastOpener;

    // 유물 1개를 다시 감정한다 (결과 창 [1개 더 감정]에서 호출 · 2026-11-22 사용자 — 창을 나갔다 다시 누르기가 번거롭다).
    //   from : 거절(골드 부족) 문구를 띄울 자리
    // ※ 확인을 다시 묻지 않는다 — 버튼에 비용이 적혀 있고, 누른 것 자체가 다시 하겠다는 뜻이다.
    //   첫 감정만 묻는 것은 인벤토리에서 잘못 누른 한 번을 막기 위해서다('OnSlotLeftClicked').
    // 보낼 격자가 없거나 앞 요청을 기다리는 중이면 false.
    public static bool AppraiseAgain(int itemId, Transform from)
    {
        InventoryGridPresenter? grid = s_lastOpener != null ? s_lastOpener : Grids.Find(g => g.IsInventory);

        return grid != null && grid.TryAppraiseOne(itemId, from);
    }

    // 유물 1개 감정을 보낸다 — 보유·골드를 미리 보고, 모자라면 보내지 않는다 ('AppraiseAgain'에서 호출)
    private bool TryAppraiseOne(int itemId, Transform from)
    {
        if (_isOpeningBox || _data.GetItemCount(itemId) <= 0)
        {
            return false;
        }

        long unitCost = _data.GetAppraiseCost(itemId);

        if (_data.Gold < unitCost)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Inventory.AppraiseNoGold", $"{unitCost:N0}"), from);

            return false;
        }

        OpenBox(itemId, 1);

        return true;
    }

    // 참조 확보 → 공급자 등록 (클라 공통 규약)
    private void Start()
    {
        EnsureInitialized();

        // 탭 줄이 먼저 돌아 이미 탭을 정해 줬으면 그 화면이 그려져 있다. 아직이면 빈 격자로 시작한다.
        if (_current == null)
        {
            Redraw();
        }
    }

    // 공급자 등록까지 끝났음을 보장한다 (자기 Start · 탭 줄이 먼저 물어볼 때).
    //
    // ⚠️ 'Start' 실행 순서는 보장되지 않는다 — 탭 줄이 먼저 돌면 공급자가 아직 비어 있어
    //   'HasSource'가 전부 false를 돌려주고 **모든 탭이 잠긴 채로 굳는다.**
    //   그래서 양쪽에서 부를 수 있게 열어 두고, 두 번 불려도 한 번만 돌게 막는다.
    // ※ 서비스 조회를 Awake에 두지 않는 이유는 그쪽은 등록 순서가 보장되지 않아서다(MonoService 주석).
    //   이 메서드는 언제나 Start 단계 이후에 불린다.
    public void EnsureInitialized()
    {
        if (_isReady)
        {
            return;
        }

        // 필수 참조 검증 — 미연결이면 여기서 멈춘다. 안 그러면 아이템이 처음 들어오는 순간
        // Instantiate에서 NRE가 나는데, 그때는 원인이 인스펙터라는 게 드러나지 않는다.
        this.RequireRef(slotPrefab, nameof(slotPrefab));
        this.RequireRef(slotParent, nameof(slotParent));
        this.RequireRef(emptyNotice, nameof(emptyNotice));
        this.RequireRef(scrollRect,  nameof(scrollRect));
        this.RequireRef(gridCanvas,    nameof(gridCanvas));
        this.RequireRef(gridRaycaster, nameof(gridRaycaster));
        this.RequireRef(gridLayout,    nameof(gridLayout));

        this.RequireRef(equipEnchant,      nameof(equipEnchant));
        this.RequireRef(characterCondense, nameof(characterCondense));
        this.RequireRef(artifactWindow,    nameof(artifactWindow));

        CacheFrames();

        var data = Services.Get<PlayerDataModel>();

        _data    = data;
        _cart    = Services.Get<SellCartModel>();
        _ui      = Services.Get<UIManager>();
        _keys    = Services.Get<KeyInputManager>();
        _network = NetworkManager.Instance;
        _wait    = Services.Get<ServerWaitManager>();

        // ★ 탭을 하나 채우는 일은 여기 한 줄로 끝난다 — 공급자를 만들어 등록하면
        //   전환·잠금·격자는 그대로다 ('Inventory 규칙.md'의 "탭 하나를 채우는 절차").
        //
        _sources.Add(InventoryTab.Resource,  new ResourceSlotSource(data, container));
        _sources.Add(InventoryTab.Character, new CharacterSlotSource(data, container));
        _sources.Add(InventoryTab.Equipment, new EquipSlotSource(data, container));

        // ★ 끝까지 왔을 때만 세운다 — 위에서 예외가 나면(참조 미연결·서비스 미등록) 플래그가
        //   안 켜져 다음 호출이 다시 시도하고, 원인도 매번 같은 예외로 드러난다.
        //   먼저 세우면 초기화가 중단됐는데도 격자가 조용히 빈 채로 굳는다.
        _isReady = true;

        // ※ 개봉·칸 위치 결과는 켜고 끌 때 풀지 않는다 — 파괴될 때만 푼다.
        //   응답이 늦게 오는 사이 인벤토리를 닫으면 대기 손잡이가 영영 안 닫혀 로딩이 남는다.
        _data.ItemUseCompleted      += OnItemUseCompleted;
        _data.ItemUseFailed         += OnItemUseFailed;
        _data.ConsumableUsed        += OnConsumableUsed;
        _data.StorageSlotsResponded      += OnStorageSlotsResponded;
        _data.WarehouseTransferResponded += OnStorageSlotsResponded; // 대기를 닫는 일은 같다
        _data.EntityLockCompleted        += OnEntityLockCompleted;
        _data.TraitsChanged              += OnTraitsChanged; // 관리소 칸 노드가 칸 수를 바꾼다 (T-241)

        // 응축 창의 대상·재료가 바뀌면 칸 표시(테두리·체크·흑백)를 다시 그린다.
        // ※ 켜고 끌 때 풀지 않는다 — 응축 창이 닫힐 때의 알림(표시 걷기)을 격자가 꺼져 있어도 놓치면 안 된다.
        characterCondense.SelectionChanged += Redraw;

        // 큐브 창이 장비를 띄우면 그 장비만 색을 남기고 나머지는 흑백으로 — 무엇을 강화하는지 격자에서 보인다(2026-10-11).
        // 응축 창과 같은 이유로 켜고 끌 때 풀지 않는다 — 닫힐 때 흑백을 걷는 알림을 놓치면 안 된다.
        equipEnchant.TargetChanged += Redraw;

        Grids.Add(this);

        // 보이는 칸만 그리므로 스크롤·창 크기가 바뀌면 새로 들어온 칸을 그린다('Redraw' 주석).
        scrollRect.onValueChanged.AddListener(OnScrollChanged);

        // ※ 카트 구독은 여기서 시작한다 — 'OnEnable'은 'EnsureInitialized'보다 먼저 돌 수 있어
        //   (탭 줄의 Start가 우리를 깨우는 경로) 거기에만 두면 첫 판이 구독을 놓친다.
        SubscribeCart();
    }

    // 껐다 켠 경우의 재구독 (Unity 메시지)
    //
    // ★ 재구독만으로는 부족하다 — 인벤토리를 닫아 둔 사이 채취·가챠로 수량이 바뀌었을 수 있다.
    //   'Subscribe'가 목록을 다시 채우므로 여기서는 다시 그리기만 하면 맞는다.
    private void OnEnable()
    {
        if (!_isReady)
        {
            return;
        }

        SubscribeCart();

        if (_current == null)
        {
            return;
        }

        _current.Subscribe();
        Redraw();
    }

    // 구독 해제 (Unity 메시지)
    private void OnDisable()
    {
        UnsubscribeCart();
        CancelSlotDrag();

        if (_current == null)
        {
            return;
        }

        _current.Unsubscribe();
    }

    // 로그인 구독 해제 (Unity 메시지)
    private void OnDestroy()
    {
        if (!_isReady)
        {
            return;
        }

        _data.ItemUseCompleted      -= OnItemUseCompleted;
        _data.ItemUseFailed         -= OnItemUseFailed;
        _data.ConsumableUsed        -= OnConsumableUsed;
        _data.StorageSlotsResponded      -= OnStorageSlotsResponded;
        _data.WarehouseTransferResponded -= OnStorageSlotsResponded;
        _data.EntityLockCompleted        -= OnEntityLockCompleted;
        _data.TraitsChanged              -= OnTraitsChanged;

        characterCondense.SelectionChanged -= Redraw;
        equipEnchant.TargetChanged         -= Redraw;

        scrollRect.onValueChanged.RemoveListener(OnScrollChanged);
        Grids.Remove(this);
    }

    // 특성 레벨이 바뀌었다 — 칸 노드면 칸 수가 바뀐다 (PlayerDataModel.TraitsChanged 구독).
    // 꺼져 있으면 그리지 않는다 — 켜질 때 'OnEnable'이 다시 그린다.
    private void OnTraitsChanged()
    {
        if (isActiveAndEnabled)
        {
            Redraw();
        }
    }

    #region 구독

    // 판매 목록 변경 구독 (EnsureInitialized · OnEnable에서 호출).
    //
    // 담김 표시는 칸이 아니라 카트가 주인이다 — 격자가 자체 플래그를 들면 정보 칸에서
    // 뺐을 때 표시만 남는다.
    private void SubscribeCart()
    {
        if (_isCartSubscribed)
        {
            return;
        }

        _isCartSubscribed = true;
        _cart.Changed    += Redraw;
    }

    // 구독 해제 (OnDisable에서 호출)
    private void UnsubscribeCart()
    {
        if (!_isCartSubscribed)
        {
            return;
        }

        _isCartSubscribed = false;
        _cart.Changed    -= Redraw;
    }

    #endregion

    #region 탭 전환

    // 이 탭의 데이터가 준비돼 있나 (탭 줄이 버튼을 잠글지 정할 때 호출).
    //
    // 잠금을 탭마다 손으로 켜고 끄지 않는 이유 — 공급자가 생기면 그 탭은 저절로 열려야 한다.
    // 두 곳에 적어 두면 공급자를 붙이고도 버튼이 잠긴 채 남는다.
    public bool HasSource(InventoryTab tab)
    {
        EnsureInitialized();

        return _sources.ContainsKey(tab);
    }

    // 이 탭의 내용으로 갈아 끼운다 ('InventoryTabPresenter'가 호출).
    public void ShowTab(InventoryTab tab)
    {
        EnsureInitialized();

        // 끌던 칸이 있으면 잊는다 — 놓기가 다른 탭의 칸 번호로 읽히면 엉뚱한 것이 옮겨진다.
        CancelSlotDrag();

        // ★ 아래 조기 반환보다 먼저 기억한다 — 공급자가 없는 탭끼리 오가면
        //   'next'가 둘 다 null이라 조기 반환에 걸리는데, 그때도 지금 탭은 바뀌어 있다.
        _currentTab = tab;

        _sources.TryGetValue(tab, out InventorySlotSource? next);

        // 공급자가 없는 탭에서는 격자가 통째로 물러난다 — 지금은 그런 탭이 없다(옛 특성 탭 · T-182).
        // ★ 조기 반환보다 먼저 한다. 칸을 하나씩 끄지 않고, 격자 오브젝트도 끄지 않는다('SetShown').
        SetShown(next != null);

        if (_current == next)
        {
            return;
        }

        if (_current != null)
        {
            _current.Unsubscribe();
            _current.Changed -= Redraw;

            // 떠나는 탭의 찾기 조건을 비운다 — 거른 채로 남으면 다음에 돌아왔을 때 "아이템이 사라졌다"가 된다.
            _current.SetFilter(default);
        }

        _current = next;

        if (_current != null)
        {
            _current.Changed += Redraw;
            _current.Subscribe(); // 목록도 여기서 채워진다
        }

        Redraw();
    }

    // 격자를 보이거나 숨긴다 (ShowTab에서 호출).
    //
    // ■ 오브젝트를 끄지 않고 하위 Canvas를 끈다 (2026-10-10 · T-139)
    //   'SetActive'로 끄면 다시 켤 때 프레임 200개의 부품이 전부 OnEnable → 다시 그리기·레이아웃을 탄다.
    //   옛 특성 탭에서 돌아올 때 그것만으로 34ms였다. Canvas만 끄면 그리기만 멈추고 상태가 그대로라 8ms다.
    //   - 클릭·휠은 'GraphicRaycaster'를, 자리는 'LayoutElement.ignoreLayout'을 함께 끈다.
    //   - 켜져 있는 채라 'OnDisable'이 돌지 않는다 — 숨기는 탭에는 공급자가 없어(_current = null) 그릴 것도 끌 것도 없다.
    //     끌기는 'ShowTab'이 이미 끊었다.
    // ※ 꺼진 채 씬에 저장돼도 여기서 켠다 — 탭 줄이 깨우지 않는 화면이다('Inventory 규칙.md'의 "꺼진 채 저장돼도 깨어난다").
    private void SetShown(bool shown)
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        gridCanvas.enabled      = shown;
        gridRaycaster.enabled   = shown;
        gridLayout.ignoreLayout = !shown;
    }

    #endregion

    #region 정렬

    // 지금 탭을 기준대로 줄 세워 달라고 서버에 요청한다 ('InventoryToolPresenter'의 화살표 버튼 · 기준 드롭다운이 호출).
    //
    // 규칙도 결과도 서버가 쥔다 — 응답이 탭 전체의 칸 번호를 싣고 오면 공급자가 다시 채운다.
    // 그래서 정렬한 자리가 **재접속해도 남는다**(T-058 · 예전에는 세션 동안만 기억했다).
    // ※ 빈 칸도 함께 메워진다 — 정리하려고 누르는 버튼이라 앞으로 당겨지는 것이 맞다.
    public void SortCurrent(InventorySortKey key, InventorySortOrder order)
    {
        EnsureInitialized();

        if (_current == null || !TryGetStorageTab(out EStorageTab tab))
        {
            return; // 공급자가 없는 탭 — 그릴 것이 없으니 방향만 바뀐 채 다음 탭에서 반영된다
        }

        if (!CanSendSlotRequest("정렬"))
        {
            return;
        }

        // 지원하지 않는 기준은 등급으로 — 보내면 서버가 'InvalidStorageSortKey'로 거절한다.
        InventorySortKey sortKey = _current.SupportsSortKey(key) ? key : InventorySortKey.Rarity;

        _network.Send(new C_StorageSortRequest
        {
            Container = container,
            Tab       = tab,
            SortKey   = ToServerSortKey(sortKey),
            Order     = order == InventorySortOrder.Ascending ? EStorageSortOrder.Ascending : EStorageSortOrder.Descending
        });

        ClientLogger.Info(ClientLogger.Send, $"{ContainerLabel} 정렬 요청 — {tab} · {sortKey} · {order}");

        s_slotWaitHandle = _wait.Begin(Lang.Format("UI.Inventory.WaitSort", ContainerLabel), onClosed: OnSlotWaitClosed);
    }

    // 이 보관함의 같은 자원 칸을 앞 칸부터 MaxStack까지 합쳐 달라고 서버에 요청한다 ('InventoryToolPresenter'의 [합치기]가 호출 · T-175).
    //
    // [정렬]과 달리 **칸 순서를 흔들지 않는다** — 비게 된 뒤 칸은 빈 칸으로 남는다. 자원 탭만 된다(개체는 칸마다 1개).
    // 응답은 칸 이동과 같은 'S_StorageSlotsResponse'(바뀐 칸만)라 'PlayerDataModel'이 반영하고, 대기는 'OnStorageSlotsResponded'가 닫는다.
    // ※ 합칠 것이 없으면 보내지 않고 토스트로 말한다 — 서버는 빈 목록과 Ok를 돌려주므로, 보내면 눌러도 아무 일이 없어 고장처럼 보인다.
    public void MergeCurrent()
    {
        EnsureInitialized();

        if (_currentTab != InventoryTab.Resource || !CanSendSlotRequest("합치기"))
        {
            return;
        }

        if (!_data.CanMergeItemSlots(container))
        {
            _wait.RaiseToast(Lang.Get("UI.Tool.NothingToMerge"));

            return;
        }

        _network.Send(new C_StorageMergeRequest { Container = container });

        ClientLogger.Info(ClientLogger.Send, $"{ContainerLabel} 합치기 요청");

        s_slotWaitHandle = _wait.Begin(Lang.Format("UI.Inventory.WaitMerge", ContainerLabel), onClosed: OnSlotWaitClosed);
    }

    // 인벤토리의 자원을 창고에 이미 있는 같은 자원 칸으로 채워 달라고 서버에 요청한다 ('WarehousePresenter'의 [창고에 쌓기]가 호출 · T-175).
    //
    // 창고 빈 칸에 새 묶음은 만들지 않는다 — 창고는 플레이어가 고른 것만 두는 곳이다. 창고 칸이 차서 남는 몫은 인벤토리에 그대로 있다.
    // 응답은 끌어 넣기와 같은 'S_WarehouseTransferResponse'(양쪽 바뀐 칸) — 대기를 닫는 것도 같다.
    public void StackIntoWarehouse()
    {
        EnsureInitialized();

        if (_currentTab != InventoryTab.Resource || !CanSendSlotRequest("창고에 쌓기"))
        {
            return;
        }

        if (!_data.CanStackIntoWarehouse())
        {
            _wait.RaiseToast(Lang.Get("UI.Warehouse.NothingToStack"));

            return;
        }

        _network.Send(new C_WarehouseStackRequest());

        ClientLogger.Info(ClientLogger.Send, "창고에 쌓기 요청");

        s_slotWaitHandle = _wait.Begin(Lang.Get("UI.Warehouse.Stack"), onClosed: OnSlotWaitClosed);
    }

    // 지금 탭에 찾기 조건을 건다 ('InventoryToolPresenter'의 검색창 · 드롭다운이 호출).
    //
    // ★ 맨 위로 올린다 — 결과는 앞으로 모이는데, 아래로 내려 둔 채 검색하면 결과가 화면 밖에 있다.
    public void FilterCurrent(InventoryFilter filter)
    {
        EnsureInitialized();

        if (_current == null)
        {
            return;
        }

        _current.SetFilter(filter);
        scrollRect.verticalNormalizedPosition = 1f;
    }

    // 지금 탭에서 이름에 'query'가 든 것을 검색 후보로 모은다 ('InventoryToolPresenter'의 검색창이 호출).
    public void CollectCurrentSuggestions(string query, List<Suggestion> into, int max)
    {
        EnsureInitialized();

        if (_current == null)
        {
            into.Clear();

            return;
        }

        _current.CollectSuggestions(query, into, max);
    }

    // 지금 탭이 이 정렬 기준을 쓸 수 있나 (도구 줄이 기준 목록을 만들 때 호출).
    public bool CurrentSupportsSortKey(InventorySortKey key)
    {
        EnsureInitialized();

        return _current != null && _current.SupportsSortKey(key);
    }

    // 지금 탭이 산업으로 거를 수 있나 (도구 줄이 산업 드롭다운을 보일지 정할 때 호출).
    public bool CurrentSupportsIndustryFilter
    {
        get
        {
            EnsureInitialized();

            return _current != null && _current.SupportsIndustryFilter;
        }
    }

    // 지금 탭의 산업 아닌 분류 ID 목록 · 이름 (도구 줄이 분류 드롭다운 항목을 만들 때 호출).
    public IReadOnlyList<string> CurrentFilterGroups
    {
        get
        {
            EnsureInitialized();

            return _current != null ? _current.FilterGroups : System.Array.Empty<string>();
        }
    }

    public string CurrentGroupLabel(string groupId) => _current != null ? _current.GroupLabel(groupId) : groupId;

    #endregion

    #region 칸 그리기

    // 지금 탭의 목록을 칸에 반영한다 (공급자 Changed 구독 · 탭 전환 · OnEnable).
    //
    // ■ 보이는 프레임만 그린다 (2026-10-09)
    //   200칸을 다 켜고 그리면 인벤토리를 열 때 한 프레임에 칸 부품 ~1000개가 켜지고 TMP ~1300개가 글자를 새로 만들어
    //   200ms 가까이 멈췄다(에디터 프로파일). 화면에 보이는 것은 30~40칸뿐이라 나머지는 꺼 두고,
    //   스크롤로 들어올 때 그린다('OnScrollChanged').
    //   ※ 프레임은 칸 수만큼 그대로 열려 있다 — 칸 번호(서버)·끌어 놓기·놓을 칸 덮개는 프레임 기준이라 바뀌지 않는다.
    //   ※ 칸은 데이터를 들고 있지 않다 — 들어올 때 공급자에서 지금 값을 읽으므로 화면 밖에서 놓친 변경이 없다.
    private void Redraw()
    {
        _shineOrder = 0;

        ApplyCapacity();
        ComputeVisibleRange(out _visibleFirst, out _visibleLast);

        for (int i = 0; i < _openFrames; i++)
        {
            if (i >= _visibleFirst && i <= _visibleLast)
            {
                DrawCell(i);
            }
            else
            {
                HideView(i);
            }
        }

        int count = _current == null ? 0 : _current.Count;

        if (count > _openFrames)
        {
            ClientLogger.Warn(ClientLogger.UI,
                $"칸이 {_openFrames}개인데 표시할 것이 {count}개다 — 뒤쪽이 잘렸다. 서버 칸 수와 'GetStorageCapacity'가 어긋났다.", this);
        }

        // 찾기 결과 0건 — 안내 하나만 켜고 끈다. 프레임은 건드리지 않는다(레이아웃 리빌드 규칙).
        emptyNotice.SetActive(_current != null && _current.IsFiltering && _current.MatchCount == 0);

        Redrawn?.Invoke();
    }

    // 스크롤·창 크기가 바뀌었다 — 새로 보이게 된 칸만 그리고, 벗어난 칸은 끈다 (ScrollRect.onValueChanged 구독).
    //
    // ※ 'ScrollRect'는 위치뿐 아니라 뷰포트·콘텐츠 크기가 바뀌어도 이 이벤트를 낸다 —
    //   처음 켜져 레이아웃이 잡히는 프레임에도 불려 첫 범위가 바로잡힌다.
    private void OnScrollChanged(Vector2 _)
    {
        if (!_isReady || !isActiveAndEnabled)
        {
            return;
        }

        ComputeVisibleRange(out int first, out int last);

        if (first == _visibleFirst && last == _visibleLast)
        {
            return;
        }

        _shineOrder = 0;

        for (int i = Mathf.Min(first, _visibleFirst); i <= Mathf.Max(last, _visibleLast); i++)
        {
            bool wasVisible = i >= _visibleFirst && i <= _visibleLast;
            bool isVisible  = i >= first && i <= last;

            if (isVisible && !wasVisible)
            {
                DrawCell(i);
            }
            else if (!isVisible && wasVisible)
            {
                HideView(i);
            }
        }

        _visibleFirst = first;
        _visibleLast  = last;
    }

    // 뷰포트에 걸치는 프레임 번호의 범위 — 위아래로 한 줄씩 여유를 둔다 (Redraw · OnScrollChanged에서 호출).
    // 하나도 안 걸치면 first > last다.
    //
    // ※ 칸 크기로 줄 번호를 계산하지 않고 프레임 위치를 직접 본다 — 격자가 창 폭에 맞춰 열 수·칸 크기를 바꾸기 때문이다.
    //   프레임은 줄 순서로 놓여 있어 걸치는 번호가 이어진 구간이 된다.
    private void ComputeVisibleRange(out int first, out int last)
    {
        first = int.MaxValue;
        last  = -1;

        if (_openFrames == 0)
        {
            return;
        }

        RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;

        viewport.GetWorldCorners(Corners);

        float bottom = Corners[0].y;
        float top    = Corners[1].y;

        for (int i = 0; i < _openFrames; i++)
        {
            ((RectTransform)_frames[i]).GetWorldCorners(Corners);

            float frameBottom = Corners[0].y;
            float frameTop    = Corners[1].y;
            float margin      = frameTop - frameBottom; // 한 줄 여유 — 스크롤 첫 프레임에 빈 칸이 비치지 않게

            if (frameTop + margin < bottom || frameBottom - margin > top)
            {
                continue;
            }

            first = Mathf.Min(first, i);
            last  = Mathf.Max(last, i);
        }
    }

    // i번째 프레임을 지금 탭의 값으로 그린다. 빈 칸이면 끈다 (Redraw · OnScrollChanged에서 호출).
    private void DrawCell(int i)
    {
        int count = _current == null ? 0 : _current.Count;

        // 빈 칸이면 내용을 비우고 프레임만 남긴다 — 뒤의 것을 당겨 오지 않는다.
        // 장착·배치로 빠진 자리가 그대로 보여야 "어디서 빠졌는지"가 읽힌다('InventorySlotSource' 주석).
        SlotData? cell = i < count ? _current!.Get(i) : null;

        if (cell == null)
        {
            HideView(i);

            return;
        }

        SlotView? view = GetOrCreateView(i);

        if (view == null)
        {
            return;
        }

        SlotData data = cell.Value;

        view.gameObject.SetActive(true);
        view.Bind(data);
        DrawMarks(view, data, i, isGhost: false);

        SyncShine(i, view, data);
    }

    // 칸 위의 표시들(담김 · 배치 · 잠금 · 배지 · 능력치 칸 · ★ …)을 그린다 (DrawCell · ShowGhost에서 호출).
    // ※ 끌리는 그림도 이 함수로 그린다 — 따로 그리면 칸과 다르게 보인다(2026-11-21 사용자 "드래그할 때 다르게 보인다").
    //   끌리는 그림은 흐림·흑백만 뺀다 — 집어 든 칸 자체를 보여 주는 것이라서다.
    private void DrawMarks(SlotView view, in SlotData data, int frameIndex, bool isGhost)
    {
        // 담김 표시의 주인은 카트다 — 탭마다 카트의 다른 목록을 본다.
        view.SetSellMark(IsInCart(data.Key));

        // 지금 인벤토리 밖에 나가 있나 — 캐릭터는 작업슬롯 배치 중, 장비는 장착 중.
        // **딤과 '배' 마크를 짝으로** 켠다: 딤만 두면 왜 어두운지 알 수 없고,
        // 마크만 두면 칸 200개 안에서 작은 배지가 묻힌다.
        //
        // ★ 판정을 격자가 하지 않는다 — 뜻이 탭마다 달라서, 여기서 분기하면
        //   딤·마크 두 군데에 같은 분기가 흩어진다('InventorySlotSource.IsAway').
        bool isAway = _current!.IsAway(data.Key); // 칸이 있으면 공급자가 있다(DrawCell · BeginSlotDrag가 칸이 있을 때만 부른다)

        view.SetAssignMark(isAway);
        view.SetLockMark(_current.IsLocked(data.Key));
        view.SetDimmed(!isGhost && (isAway || frameIndex == _dragFrom)); // 끌려 나간 칸은 놓을 때까지 흐리게 둔다('BeginSlotDrag')

        // 찾기 조건에 안 맞으면 흑백 — 빼지 않고 뒤로 모인 칸이다('InventorySlotSource' 주석).
        // 큐브 창이 열려 있으면 띄운 장비 말고는 같은 흑백으로 물린다 — 찾기 제외와 같은 표시를 쓴다.
        bool outOfEnchant = _currentTab == InventoryTab.Equipment && equipEnchant.IsOpen && equipEnchant.EquipId != data.Key;

        view.SetFilteredOut(!isGhost && (outOfEnchant || _current.IsFilteredOut(data.Key)));

        // 팰월드식(2026-11-14 사용자) — 칸은 그림 + 숫자 하나. 적성 5칸 스트립은 끄고 **가장 높은 적성 하나**만 보조 문구에 적는다.
        // 다섯 산업 전부 · 기본 속도는 칸 툴팁이 말한다('CharacterSlotSource.BuildTooltip').
        view.SetAptitudes(null);

        // 가장 높은 적성은 알약(산업 그림 + 숫자)으로 — 오른쪽 아래(시안 2 · 2026-11-15).
        int best = IsCharacterTab ? BestAptitudeIndex(ReadAptitudes(data.Key)) : -1;

        view.SetBestAptitude(best < 0 ? null : StripIndustries[best], best < 0 ? (byte)0 : _aptitudes[best]);

        // 레벨 배지 · 경험치 게이지도 캐릭터 탭에서만이다. 다른 탭은 같은 배지 자리에 공급자의 표시를 싣는다(장비: 상급 큐브 결과 고르기 전 '선택').
        // 배지가 없는 칸은 같은 자리에 분류 이름('채굴' · '유물' …)을 적는다 — 종류가 많아 그림만으로 못 가른다(2026-11-18 사용자)
        string? badge = IsCharacterTab ? ReadLevelLabel(data.Key) : _current.GetBadge(data.Key);

        view.SetLevelBadge(badge ?? _current.GetCategoryLabel(data.Key));
        view.SetAttention(_current.NeedsAttention(data.Key));
        view.SetExpGauge(IsCharacterTab ? _data.GetExpProgress(data.Key) : null);

        // 능력치 칸 — 장비 탭만 값을 준다. 다른 탭은 null이라 칸이 줄을 끈다(T-095).
        view.SetStatSockets(_current.GetStatSockets(data.Key));

        // 장착 네모 — 팰월드식으로 칸에서 뺐다(2026-11-14). 낀 장비는 툴팁의 장비 줄이 말하고, 일하는 중인지는 '배' 표시가 말한다.
        view.SetEquipPips(null);

        // 응축 ★ · 응축 창의 표시 — 캐릭터 탭에서만이다(T-130). 창이 닫혀 있으면 'GetMark'가 None이다.
        view.SetStars(IsCharacterTab ? _data.GetCharacterStar(data.Key) : null);
        view.SetCondenseMark(IsCharacterTab ? characterCondense.GetMark(data.Key) : SlotCondenseMark.None);
    }

    // 방금 들어온 개체면 칸을 한 번 반짝이고, 칸이 다른 개체로 다시 묶였으면 이전 반짝임을 끊는다 (DrawCell에서 호출).
    private void SyncShine(int i, SlotView view, in SlotData data)
    {
        SlotGainShine? shine = _shines[i];

        if (_current != null && _current.TakeGain(data.Key))
        {
            if (shine == null)
            {
                shine      = SlotGainShine.Attach(view.gameObject);
                _shines[i] = shine;
            }

            float delay = Mathf.Min(_shineOrder++, MaxShineStagger) * ShineStagger;

            // 있던 캐릭터가 늘었다 = 레벨이 올랐다('CharacterSlotSource.AmountOf') — 금색 + 솟는 화살표 (T-052)
            if (_current.TakeRise(data.Key) && IsCharacterTab)
            {
                shine.PlayLevelUp(data.Key, delay);
            }
            else
            {
                shine.Play(data.Key, data.Rarity, delay);
            }

            return;
        }

        if (shine != null && shine.IsPlaying && shine.Key != data.Key)
        {
            shine.Stop();
        }
    }

    // 이 캐릭터의 적성 5종을 스트립 순서대로 담아 돌려준다 (Redraw에서 호출).
    //
    // 값의 주인은 서버다 — 'CharacterTable'을 직접 읽지 않는다('PlayerDataModel.GetAptitude' 주석).
    // ※ 돌려주는 배열은 재사용되는 하나다. 칸이 받아 그리는 즉시 쓰임이 끝나므로 들고 있어도 된다 —
    //   나중에 보관해 두는 쪽이 생기면 그때는 복사해야 한다.
    // 가장 높은 적성의 칸 번호(스트립 순서). 같으면 앞(표시 순서) 산업. 전부 0이면 -1 (DrawCell에서 호출).
    private static int BestAptitudeIndex(byte[] aptitudes)
    {
        int best = -1;

        for (int i = 0; i < aptitudes.Length; i++)
        {
            if (aptitudes[i] > 0 && (best < 0 || aptitudes[i] > aptitudes[best]))
            {
                best = i;
            }
        }

        return best;
    }

    private byte[] ReadAptitudes(long characterId)
    {
        for (int i = 0; i < _aptitudes.Length; i++)
        {
            _aptitudes[i] = _data.GetAptitude(characterId, StripIndustries[i]);
        }

        return _aptitudes;
    }

    // 이 캐릭터의 레벨 배지 문구 — 'LV.19', 만렙이면 'LV.MAX' (Redraw에서 호출).
    //
    // ※ 'LV.' 접두를 뗄 수 없다 — 초상화 형태가 제각각이라 숫자만 두면 '2'가 무엇인지 드러나지 않는다.
    //   글자가 줄던 문제는 이름 줄에서 배지로 떼어 내 풀었다(한때 'LV.19 폭스파스크'로 이름 줄에 붙였다).
    // ※ 문구 규칙은 칸 툴팁과 함께 쓴다('CharacterSlotSource.GetLevelLabel').
    private string ReadLevelLabel(long characterId)
        => CharacterSlotSource.GetLevelLabel(_data.GetCharacterLevel(characterId));

    // i번째 프레임의 칸을 얻는다. 아직 없으면 그 프레임 안에 만든다 (Redraw에서 호출).
    private SlotView? GetOrCreateView(int index)
    {
        SlotView? view = _views[index];

        if (view != null)
        {
            return view;
        }

        view = Instantiate(slotPrefab, _frames[index]);
        SnapToFrame(view.transform as RectTransform);
        view.SetNameVisible(false); // 팰월드식 — 이름은 툴팁 제목

        // 칸은 파괴하지 않고 풀로 되돌리므로 만들 때 한 번만 구독한다 — 다시 걸면 중복으로 쌓인다.
        view.RightClicked += OnSlotRightClicked;
        view.LeftClicked  += OnSlotLeftClicked;

        AttachTooltip(view, index);

        // 끌어 옮기기 — 툴팁처럼 여기서 붙인다(가챠 결과 칸은 끌리면 안 된다 · 'InventorySlotDrag' 주석).
        view.gameObject.AddComponent<InventorySlotDrag>().Bind(this, index);

        _views[index] = view;

        return view;
    }

    // 칸에 툴팁을 단다 — 올리면 칸에 다 못 담은 정보가 옆에 뜬다 (GetOrCreateView에서 호출, T-050).
    //
    // ■ 프리팹이 아니라 여기서 붙인다
    //   가챠 결과 팝업이 같은 칸 프리팹을 쓰는데, 그쪽은 결과를 보여 주는 자리라 툴팁 대상이 아니다.
    //   인벤토리 칸을 만드는 곳이 여기 하나뿐이라 붙이는 곳도 하나다.
    // ■ 칸을 기억하지 않고 **띄우는 순간 'view.Key'를 읽는다**
    //   칸은 풀로 돌며 다른 개체로 다시 묶인다. 만들 때의 Key를 잡아 두면 정렬 한 번에 엉뚱한 것을 보인다.
    // ※ 내용은 지금 탭의 공급자가 만든다('InventorySlotSource.BuildTooltip') — 탭이 바뀌면 저절로 따라간다.
    // ※ 칸 번호도 띄우는 순간 읽는다('SlotNumberAt') — 같은 자원이 여러 칸이라(T-160) 어느 묶음인지는 Key로 모른다.
    // ※ 입력을 가로채지 않는다 — 툴팁은 레이캐스트 결과를 읽기만 하므로 우클릭 담기·좌클릭 개봉이 그대로 돈다.
    private void AttachTooltip(SlotView view, int index)
    {
        var trigger = view.gameObject.AddComponent<TooltipTrigger>();

        trigger.SetProvider(() => view.IsEmpty || _current == null ? null : _current.BuildTooltip(view.Key, _current.SlotNumberAt(index)));
    }

    // i번째 칸을 비우고 꺼 둔다 — 파괴하지 않고 풀로 되돌린다 (Redraw에서 호출).
    private void HideView(int index)
    {
        SlotView? view = _views[index];

        // 이미 꺼진 칸은 끌 때 비웠다 — 화면 밖 칸 160여 개를 'Redraw'마다 다시 비우지 않는다.
        if (view == null || !view.gameObject.activeSelf)
        {
            return;
        }

        SlotGainShine? shine = _shines[index];

        if (shine != null)
        {
            shine.Stop();
        }

        view.Clear();
        view.gameObject.SetActive(false);
    }

    #endregion

    #region 판매 담기

    // 이 칸이 판매 목록에 담겨 있나 — 지금 탭에 맞는 카트 목록을 본다 (Redraw에서 호출).
    private bool IsInCart(long key) => _currentTab switch
    {
        InventoryTab.Resource  => _cart.Contains((int)key),
        InventoryTab.Character => _cart.ContainsCharacter(key),
        InventoryTab.Equipment => EquipSlotSource.IsArtifactKey(key) ? _cart.ContainsArtifact(EquipSlotSource.ArtifactTidOf(key)) : _cart.ContainsEquip(key),
        _                      => false,
    };

    // 칸을 우클릭했다 — 판매 목록에 담거나 뺀다. Ctrl을 누르고 있으면 경매 등록으로 간다 (SlotView.RightClicked 구독)
    //
    // 이미 담긴 칸을 다시 누르면 뺀다(토글). 수량을 고치려면 뺐다가 다시 담는다 —
    // 한 조작에 '담기'와 '수량 바꾸기'를 겹쳐 두면 눌러 보기 전에는 무엇이 일어날지 알 수 없다.
    private void OnSlotRightClicked(SlotView view)
    {
        if (view.IsEmpty)
        {
            return;
        }

        if (_keys.IsQuickAuctionHeld)
        {
            OpenAuctionRegister(view.Key, view.transform);

            return;
        }

        // 판매 목록 자리를 큐브 창·응축 창이 쓰고 있으면 돌려준다 — 담은 것이 보여야 한다.
        // ※ 큐브 창이 상급 큐브 결과를 고르기 전이면 닫히지 않는다 — 담지도 않는다(창이 이유를 알린다).
        if (!equipEnchant.TryClose())
        {
            return;
        }

        characterCondense.Close();
        artifactWindow.Close();
        RevealInventoryColumn();

        SellToggled?.Invoke(this); // 판매 창이 이 격자의 칸을 늘어놓는다 — 창고 격자에서 담았으면 창고 칸
        ToggleSell(view.Key, view.transform);
    }

    // 그 칸을 판매 목록에 담거나 뺀다 — 격자 우클릭 · 판매 창의 칸 클릭이 같이 쓴다.
    public void ToggleSell(long key, Transform slot)
    {
        switch (_currentTab)
        {
            case InventoryTab.Resource:  ToggleItem((int)key, slot); break;
            case InventoryTab.Character: ToggleCharacter(key, slot); break;
            case InventoryTab.Equipment when EquipSlotSource.IsArtifactKey(key):
                ToggleArtifact(EquipSlotSource.ArtifactTidOf(key), slot);
                break;
            case InventoryTab.Equipment: ToggleEquip(key, slot);     break;
        }
    }

    // 판매 창 — 지금 탭의 칸을 빈 칸 · 같은 것(여러 칸에 나뉜 자원) 겹침 없이 칸 순서대로 모은다.
    // 'slotNumbers'는 툴팁이 어느 묶음인지 읽는 서버 칸 번호다('BuildSellTooltip').
    public void CollectSellSlots(List<SlotData> into, List<int> slotNumbers)
    {
        into.Clear();
        slotNumbers.Clear();
        _sellSeen.Clear();

        if (_current == null)
        {
            return;
        }

        for (int i = 0; i < _current.Count; i++)
        {
            SlotData? cell = _current.Get(i);

            if (cell == null || !_sellSeen.Add(cell.Value.Key))
            {
                continue;
            }

            into.Add(cell.Value);
            slotNumbers.Add(_current.SlotNumberAt(i));
        }
    }

    // 판매 창의 칸 표시 — 격자 칸과 같게 그리고(배지 · 잠금 · 담김), 팔 수 없는 칸만 흐리게 한다.
    // ※ 찾기 흑백은 끈다 — 판매 창은 찾기와 상관없이 전부 늘어놓는다.
    public void DrawSellSlot(SlotView view, in SlotData data)
    {
        DrawMarks(view, data, -2, isGhost: false);
        view.SetFilteredOut(false);
        view.SetDimmed(!IsInCart(data.Key) && SellBlockReason(data.Key) != null);
    }

    // 판매 창 칸의 툴팁 — 격자 칸과 같다.
    public TooltipContent? BuildSellTooltip(long key, int slotNumber) => _current?.BuildTooltip(key, slotNumber);

    // 팔 수 없는 이유 — 팔 수 있으면 null (DrawSellSlot에서 호출). 담을 때 알리는 사유와 같다.
    private string? SellBlockReason(long key) => _currentTab switch
    {
        InventoryTab.Resource  => EntityBlockText.ForItem(_data, (int)key),
        InventoryTab.Character => EntityBlockText.ForCharacter(_data, key, _data.Characters.Count - _cart.CharacterIds.Count - 1),
        InventoryTab.Equipment => EquipSlotSource.IsArtifactKey(key) ? EntityBlockText.ForArtifact(_data, EquipSlotSource.ArtifactTidOf(key)) : EntityBlockText.ForEquip(_data, key),
        _                      => null,
    };

    // 창고 격자에서 판매 담기·큐브·응축을 했으면 인벤토리 열을 연다 (OnSlotRightClicked · OnSlotLeftClicked에서 호출).
    //
    // 판매 목록 · 큐브 창 · 응축 창은 인벤토리 열에 있다 — 창고 격자도 같은 창을 쓴다(T-163). 열이 닫혀 있으면
    // 담기거나 창이 열려도 보이지 않아 클릭이 먹히지 않은 것처럼 보인다(2026-10-16 사용자 지적).
    // ※ 인벤토리 격자에서는 이미 열이 보이므로 아무것도 하지 않는다. 경매 등록은 경매장이 스스로 열린다.
    private void RevealInventoryColumn()
    {
        if (!IsInventory)
        {
            _ui.ShowInventory(true);
        }
    }

    // 그 물건을 경매 등록 화면에 골라 둔다 — 경매장을 연다 (OnSlotRightClicked에서 호출).
    // ※ 올릴 수 없는 개체(잠금·착용·배치·마지막 캐릭터)면 열지 않고 사유만 알린다 — 경매장을 띄운 위에 알림까지 겹치면 두 번 막힌 것처럼 보인다.
    private bool OpenAuctionRegister(long key, Transform slot)
    {
        // 계정 레벨이 모자라 경매장이 잠겨 있다 — 하단 메뉴 [경매장]과 같은 안내 (#175)
        if (!Services.Get<AuctionModel>().IsUnlocked)
        {
            _wait.RaiseRefusal(AuctionModel.LockedMessage, slot);

            return false;
        }

        // 아티팩트 — 잠금과 거래 불가만 막는다(착용이 없다 · T-188 · #189). 등록 창이 번호로 고른다.
        if (_currentTab == InventoryTab.Equipment && EquipSlotSource.IsArtifactKey(key))
        {
            int     artifactTid = EquipSlotSource.ArtifactTidOf(key);
            string? blocked     = EntityBlockText.ForArtifactAuction(_data, artifactTid);

            if (blocked != null)
            {
                _wait.RaiseRefusal(Lang.Format("UI.Inventory.CantList", blocked), slot);

                return false;
            }

            _ui.Auction.OpenRegister(EAuctionKind.Artifact, artifactTid);

            return true;
        }

        string? reason = _currentTab switch
        {
            InventoryTab.Character => EntityBlockText.ForCharacter(_data, key, _data.Characters.Count - 1),
            InventoryTab.Equipment => EntityBlockText.ForEquip(_data, key),
            InventoryTab.Resource  => EntityBlockText.ForItem(_data, (int)key),
            _                      => null,
        };

        if (reason != null)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Inventory.CantList", reason), slot);

            return false;
        }

        EAuctionKind kind = _currentTab switch
        {
            InventoryTab.Character => EAuctionKind.Character,
            InventoryTab.Equipment => EAuctionKind.Equip,
            InventoryTab.Resource  => EAuctionKind.Item,
            _                      => EAuctionKind.None,
        };

        if (kind == EAuctionKind.None)
        {
            return false;
        }

        _ui.Auction.OpenRegister(kind, key);

        return true;
    }

    // 판매 창의 칸을 Ctrl+우클릭했다 — 격자 칸과 같게 경매 등록으로 간다 (SellCartPresenter에서 호출).
    // Ctrl을 누르지 않았으면 false — 부른 쪽이 평소대로 담는다.
    //   opened : 등록 창이 열렸나. 막혔으면(경매장 잠금 · 올릴 수 없는 칸) 사유만 뜨고 false다 — 담지도 닫지도 않는다
    public bool TryQuickAuction(long key, Transform slot, out bool opened)
    {
        opened = false;

        if (!_keys.IsQuickAuctionHeld)
        {
            return false;
        }

        opened = OpenAuctionRegister(key, slot);

        return true;
    }

    // 캐릭터를 담거나 뺀다 — 팔 수 없으면 사유를 알린다 (OnSlotRightClicked에서 호출).
    // ※ 마지막 캐릭터 판정은 이미 담은 캐릭터를 빼고 센다 — 서버가 "판 뒤 0명"을 거절한다(SellLastCharacter).
    private void ToggleCharacter(long characterId, Transform slot)
    {
        if (_cart.ContainsCharacter(characterId))
        {
            _cart.RemoveCharacter(characterId);

            return;
        }

        int     remainingAfter = _data.Characters.Count - _cart.CharacterIds.Count - 1;
        string? blocked        = EntityBlockText.ForCharacter(_data, characterId, remainingAfter);

        if (blocked != null)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Inventory.CantSell", blocked), slot);

            return;
        }

        _cart.AddCharacter(characterId);
    }

    // 장비를 담거나 뺀다 — 끼고 있으면 사유를 알린다 (OnSlotRightClicked에서 호출).
    private void ToggleEquip(long equipId, Transform slot)
    {
        if (_cart.ContainsEquip(equipId))
        {
            _cart.RemoveEquip(equipId);

            return;
        }

        string? blocked = EntityBlockText.ForEquip(_data, equipId);

        if (blocked != null)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Inventory.CantSell", blocked), slot);

            return;
        }

        _cart.AddEquip(equipId);
    }

    // 아티팩트를 담거나 뺀다 — 잠긴 번호면 사유를 알리고, 2개 이상이면 몇 개 팔지 묻는다 (OnSlotRightClicked에서 호출).
    // ※ NEW(도감에 없는 번호)도 담는다 — 판매 목록이 경고한다(목업 · 막으면 "왜 안 담기지"가 된다).
    private void ToggleArtifact(int artifactTid, Transform slot)
    {
        if (_cart.ContainsArtifact(artifactTid))
        {
            _cart.RemoveArtifact(artifactTid);

            return;
        }

        string? blocked = EntityBlockText.ForArtifact(_data, artifactTid);

        if (blocked != null)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Inventory.CantSell", blocked), slot);

            return;
        }

        int owned = _data.GetArtifactCount(artifactTid);

        if (owned <= 0)
        {
            return; // 화면이 아직 낡았다 — 뒤이어 올 ArtifactsChanged가 이 칸을 지운다
        }

        if (owned == 1)
        {
            _cart.AddArtifact(artifactTid, 1);

            return;
        }

        int artifactBase = GameDataLoader.TryGetArtifact(artifactTid, out var artifactRow) ? artifactRow.BasePrice : 0;

        _ui.AskAmount(GameDataLoader.GetArtifactName(artifactTid), owned, Lang.Get("UI.Inventory.AskSell"), amount => _cart.AddArtifact(artifactTid, amount),
                      amount => SellPreview(artifactBase, amount));
    }

    // 자원을 담거나 뺀다 — 2개 이상이면 몇 개 팔지 묻는다 (OnSlotRightClicked에서 호출).
    private void ToggleItem(int itemId, Transform slot)
    {

        if (_cart.Contains(itemId))
        {
            _cart.Remove(itemId);

            return;
        }

        int owned = _data.GetItemCount(itemId);

        if (owned <= 0)
        {
            return; // 화면이 아직 낡았다 — 뒤이어 올 InventoryChanged가 이 칸을 지운다
        }

        string? blocked = EntityBlockText.ForItem(_data, itemId);

        if (blocked != null)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Inventory.CantSell", blocked), slot);

            return;
        }

        // 1개짜리는 물어볼 것이 없다. 팝업을 띄워 봐야 확인을 한 번 더 누르게 할 뿐이다.
        if (owned == 1)
        {
            _cart.Add(itemId, 1);

            return;
        }

        // ※ 팝업을 직접 들지 않고 'UIManager'를 거친다 — 팝업이 '!Overlay Canvas'에 살아서다.
        //   화면 전체를 막아야 하는데 열 캔버스는 Sorting Order가 전부 0인 형제라
        //   인벤토리 안에 두면 다른 열이 그대로 눌린다('Overlay 규칙.md').
        int itemBase = GameTable.ItemTable.TryGet(itemId, out var itemRow) ? itemRow.BasePrice : 0;

        _ui.AskAmount(itemId, owned, Lang.Get("UI.Inventory.AskSell"), amount => _cart.Add(itemId, amount),
                      amount => SellPreview(itemBase, amount));
    }

    // 판매 수량 팝업의 미리보기 — "받을 골드 1,250 G · 개당 50 G" (즉시 판매가 = 기준가 × 판매율 · 'AuctionModel')
    private static string SellPreview(int basePrice, int amount)
    {
        string total = UIRichText.Gold(AuctionModel.InstantSellTotal(basePrice, amount));
        string each  = UIRichText.Small(UIRichText.Label(Lang.Format("UI.Sell.PreviewEach", $"{AuctionModel.InstantSellPrice(basePrice):N0}")));

        return $"{UIRichText.Label(Lang.Get("UI.Sell.GoldToGet"))} {total}  {each}";
    }

    #endregion

    #region 칸 이동 (끌어 놓기)

    // 끌기를 시작해도 되나 — 되면 끌리는 칸 그림을 띄운다 ('InventorySlotDrag.OnBeginDrag'가 호출).
    //
    // 왼쪽 버튼만 받는다. 우클릭은 판매 담기라 끌기와 섞이면 안 된다.
    internal bool BeginSlotDrag(int frameIndex, PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || _current == null)
        {
            return false;
        }

        SlotData? cell = frameIndex < _current.Count ? _current.Get(frameIndex) : null;

        if (cell == null)
        {
            return false;
        }

        // 거르는 동안 보이는 순서는 칸 번호가 아니다(맞는 것 → 흑백 순으로 모은 배치) — 같은 격자 안 자리 바꾸기는 막는다.
        // 다른 보관함(창고 ↔ 인벤토리)으로 넣는 것은 된다 — 받는 쪽 칸만 겨누고, 보내는 칸은 'SlotNumberAt'으로 서버 칸 번호를 찾는다(2026-11-15 사용자).
        if (_current.IsFiltering && !HasOtherDropGrid())
        {
            _wait.RaiseRefusal(Lang.Get("UI.Inventory.NoMoveWhileFiltering"), _views[frameIndex]?.transform);

            return false;
        }

        if (!CanSendSlotRequest("칸 이동"))
        {
            return false;
        }

        _dragFrom = frameIndex;

        ShowGhost(cell.Value, frameIndex);
        MoveSlotDrag(eventData);

        // 끌려 나간 칸은 흐리게 — 응답이 오기 전까지 원래 자리에 그대로 있다는 것을 보인다.
        SlotView? dragged = _views[frameIndex];

        if (dragged != null)
        {
            dragged.SetDimmed(true);
        }

        return true;
    }

    // 끌리는 칸 그림을 포인터로 옮기고, 포인터 아래 칸을 어둡게 덮는다 ('InventorySlotDrag.OnDrag'가 호출).
    internal void MoveSlotDrag(PointerEventData eventData)
    {
        if (_ghost == null || _ghostRoot == null)
        {
            return;
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_ghostRoot, eventData.position, GhostCamera(), out Vector2 local))
        {
            _ghost.transform.localPosition = local;
        }

        FindDropTarget(eventData.position, eventData.pressEventCamera, out InventoryGridPresenter? grid, out int target);

        // 제자리는 덮지 않는다 — 놓아도 아무 일이 없는 칸이다.
        if (grid == this && target == _dragFrom)
        {
            grid = null;
        }

        // 덮개는 격자마다 하나다 — 다른 격자로 넘어가면 앞 격자의 덮개를 걷는다.
        if (_highlightGrid != null && _highlightGrid != grid)
        {
            _highlightGrid.HighlightFrame(-1);
        }

        _highlightGrid = grid;

        if (grid != null)
        {
            grid.HighlightFrame(target);
        }
    }

    // 포인터 아래의 놓을 곳 — 자기 격자의 칸이 먼저, 아니면 **같은 탭인 다른 보관함 격자** (MoveSlotDrag · EndSlotDrag에서 호출).
    //   다른 격자의 칸 사이·빈 곳이면 그 격자의 첫 빈 칸이다(보관함 사이 이동은 "넣는다"가 본뜻이라 칸을 겨누지 않아도 된다).
    //   놓을 곳이 없으면 grid = null.
    //   ※ 이 격자가 찾기 중이면 자기 칸은 겨누지 않는다 — 보이는 순서가 칸 번호가 아니다('BeginSlotDrag').
    private void FindDropTarget(Vector2 screenPoint, Camera? eventCamera, out InventoryGridPresenter? grid, out int frame)
    {
        frame = _current != null && _current.IsFiltering ? -1 : FindFrameAt(screenPoint, eventCamera);
        grid  = frame >= 0 ? this : null;

        if (grid != null)
        {
            return;
        }

        foreach (InventoryGridPresenter other in Grids)
        {
            if (other == this || other.container == container || other._currentTab != _currentTab || !other.IsDropReady)
            {
                continue;
            }

            if (!other.ContainsInViewport(screenPoint, eventCamera))
            {
                continue;
            }

            frame = other.FindFrameAt(screenPoint, eventCamera);

            if (frame < 0)
            {
                frame = other.FirstEmptyFrame();
            }

            grid = frame >= 0 ? other : null;

            return;
        }
    }

    // 같은 탭으로 넣어 줄 다른 보관함 격자가 열려 있나 (BeginSlotDrag에서 호출 — 찾기 중 끌기를 허락할지)
    private bool HasOtherDropGrid()
    {
        foreach (InventoryGridPresenter other in Grids)
        {
            if (other != this && other.container != container && other._currentTab == _currentTab && other.IsDropReady)
            {
                return true;
            }
        }

        return false;
    }

    // 이 격자의 보이는 영역(뷰포트) 안인가 (FindDropTarget · FindFrameAt에서 호출).
    // 뷰포트를 따로 지정하지 않은 스크롤은 자기 자신이 뷰포트다(ScrollRect 기본 동작).
    private bool ContainsInViewport(Vector2 screenPoint, Camera? eventCamera)
    {
        RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;

        return RectTransformUtility.RectangleContainsScreenPoint(viewport, screenPoint, eventCamera);
    }

    // 앞에서부터 첫 빈 칸의 프레임 번호. 다 찼으면 -1 (FindDropTarget에서 호출 — 다른 격자의 빈 곳에 놓았을 때).
    // ※ 거르는 중이면 보이는 순서가 칸 번호가 아니라 -1이다 — 놓는 쪽('EndSlotDrag')이 이유를 알린다.
    private int FirstEmptyFrame()
    {
        if (_current == null || _current.IsFiltering)
        {
            return -1;
        }

        for (int i = 0; i < _openFrames; i++)
        {
            if (i >= _current.Count || _current.Get(i) == null)
            {
                return i;
            }
        }

        return -1;
    }

    // i번째 프레임을 어두운 덮개로 덮는다. -1이면 걷는다 (MoveSlotDrag · CancelSlotDrag에서 호출).
    //
    // ■ 덮개 하나를 프레임 위로 옮겨 다닌다 — 칸 200개에 하나씩 두지 않는다
    //   'Content'의 자식으로 두되 'LayoutElement.ignoreLayout'으로 격자 배치에서 뺀다 — 안 빼면 칸 하나로 끼어 들어 격자가 한 칸 밀린다.
    //   맨 뒤 형제라 칸 내용 위에 그려지고, 같은 스크롤·마스크를 타서 뷰포트 밖으로 삐져나가지 않는다.
    // ※ 빈 칸도 똑같이 덮는다 — 칸(SlotView)의 딤을 쓰면 빈 프레임에는 켤 것이 없다.
    private void HighlightFrame(int frameIndex)
    {
        if (frameIndex == _highlightedFrame)
        {
            return;
        }

        _highlightedFrame = frameIndex;

        if (frameIndex < 0)
        {
            if (_dropHighlight != null)
            {
                _dropHighlight.gameObject.SetActive(false);
            }

            return;
        }

        RectTransform highlight = EnsureDropHighlight();
        var           frame     = (RectTransform)_frames[frameIndex];

        highlight.position  = frame.TransformPoint(frame.rect.center);
        highlight.sizeDelta = frame.rect.size;
        highlight.SetAsLastSibling();
        highlight.gameObject.SetActive(true);
    }

    // 놓을 칸 덮개를 처음 한 번 만든다 (HighlightFrame에서 호출).
    //
    // ⚠️ 'CacheFrames'보다 뒤에 만들어진다 — 'Content' 자식이지만 프레임 목록에는 들어가지 않는다.
    private RectTransform EnsureDropHighlight()
    {
        if (_dropHighlight != null)
        {
            return _dropHighlight;
        }

        var go    = new GameObject("Drop Highlight (코드 생성)", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var image = go.GetComponent<Image>();

        image.color         = DropHighlightColor;
        image.raycastTarget = false; // 놓기 판정·휠 스크롤을 가리지 않는다

        go.GetComponent<LayoutElement>().ignoreLayout = true;

        _dropHighlight = (RectTransform)go.transform;
        _dropHighlight.SetParent(slotParent, false);
        _dropHighlight.anchorMin = _dropHighlight.anchorMax = _dropHighlight.pivot = new Vector2(0.5f, 0.5f);

        return _dropHighlight;
    }

    // 놓았다 — 놓은 칸을 찾아 이동을 요청한다 ('InventorySlotDrag.OnEndDrag'가 호출).
    //
    // 칸 밖·같은 칸이면 아무것도 보내지 않는다. 다른 보관함 격자에 놓았으면 보관함 사이 이동이다('TransferTo').
    // 칸은 응답이 와야 바뀐다 — 여기서는 원래 모습으로 되돌릴 뿐이다.
    internal void EndSlotDrag(int frameIndex, PointerEventData eventData)
    {
        if (_dragFrom != frameIndex)
        {
            return; // 끄는 사이 탭이 바뀌었다 — 'CancelSlotDrag'가 이미 정리했다
        }

        CancelSlotDrag(keepGhost: true);

        Camera? eventCamera = eventData.pressEventCamera;

        FindDropTarget(eventData.position, eventCamera, out InventoryGridPresenter? grid, out int target);

        if (grid == null || !TryGetStorageTab(out EStorageTab tab))
        {
            // 찾기 중에 자기 격자 안에 놓았다 — 자리 바꾸기는 막혀 있다('FindDropTarget')
            if (_current != null && _current.IsFiltering && ContainsInViewport(eventData.position, eventCamera))
            {
                _wait.RaiseRefusal(Lang.Get("UI.Inventory.NoMoveWhileFiltering"), _views[frameIndex]?.transform);
            }

            // 다른 격자 위인데 놓을 칸이 없었다 — 다 찼거나 찾기 중이다. 말없이 버리면 고장처럼 보인다.
            NoticeIfOtherGridRefused(eventData.position, eventCamera);
            FlyGhost(this, frameIndex, landing: false);

            return;
        }

        if (grid != this)
        {
            // 아티팩트는 창고에 못 간다(서버) — 아티팩트 칸을 창고로 끌었거나, 창고 장비를 아티팩트 칸 위에 놓았다(맞바꿀 수 없다 · T-188).
            if (IsArtifactAt(this, frameIndex) || IsArtifactAt(grid, target))
            {
                _wait.RaiseRefusal(Lang.Get(IsArtifactAt(this, frameIndex) ? "UI.Artifact.NoWarehouse" : "UI.Result.StorageSlotArtifact"));
                FlyGhost(this, frameIndex, landing: false);

                return;
            }

            // 찾기 중인 격자는 받지 않는다('TransferTo'가 이유를 알린다) — 그림은 제자리로
            bool accepted = grid._current == null || !grid._current.IsFiltering;

            FlyGhost(accepted ? grid : this, accepted ? target : frameIndex, landing: accepted);
            TransferTo(grid, tab, frameIndex, _current!.SlotNumberAt(frameIndex), target);

            return;
        }

        if (target == frameIndex)
        {
            FlyGhost(this, frameIndex, landing: false);

            return;
        }

        FlyGhost(this, target, landing: true);

        _network.Send(new C_StorageMoveSlotRequest
        {
            Container = container,
            Tab       = tab,
            FromSlot  = frameIndex,
            ToSlot    = target
        });

        ClientLogger.Info(ClientLogger.Send, $"{ContainerLabel} 칸 이동 요청 — {tab} {frameIndex} → {target}");

        s_slotWaitHandle = _wait.Begin(Lang.Format("UI.Inventory.WaitMove", ContainerLabel), onClosed: OnSlotWaitClosed);
        s_landing        = (this, target);
    }

    // 그 격자의 그 칸이 장비 탭의 아티팩트 칸인가 (EndSlotDrag에서 호출 — 창고와 오가는 끌기를 막는다).
    private static bool IsArtifactAt(InventoryGridPresenter grid, int slot)
        => grid._currentTab == InventoryTab.Equipment
           && grid._current != null && slot >= 0 && slot < grid._current.Count
           && grid._current.Get(slot) is SlotData cell && EquipSlotSource.IsArtifactKey(cell.Key);

    // 다른 보관함 격자 위에 놓았는데 받을 칸이 없었으면 이유를 알린다 (EndSlotDrag에서 호출).
    private void NoticeIfOtherGridRefused(Vector2 screenPoint, Camera? eventCamera)
    {
        foreach (InventoryGridPresenter other in Grids)
        {
            if (other == this || other.container == container || !other.IsDropReady || !other.ContainsInViewport(screenPoint, eventCamera))
            {
                continue;
            }

            if (other._currentTab != _currentTab)
            {
                return; // 탭이 다른 격자 — 늘 같이 바뀌므로 정상 동선에서는 나오지 않는다
            }

            _wait.RaiseRefusal(other._current!.IsFiltering
                ? Lang.Get("UI.Inventory.NoDropWhileFiltering")
                : Lang.Format("UI.Inventory.NoEmptySlot", other.ContainerLabel));

            return;
        }
    }

    // 이 격자의 칸을 다른 보관함 격자의 칸으로 옮겨 달라고 서버에 요청한다 (EndSlotDrag에서 호출 · T-126).
    //
    // 자원은 2개 이상이면 몇 개 옮길지 묻는다 — 판매 담기와 같은 수량 팝업이다(1개면 묻지 않는다).
    // ※ 수량은 끈 칸 하나의 묶음이다 — 같은 자원이 여러 칸에 있어도 한 칸씩 옮긴다(T-160).
    // ※ 빈 칸에 놓으면 그 칸에 새 묶음이 된다. 같은 자원 칸이면 'MaxStack'까지 합치고 남는 것은 원래 칸에 둔다(가득 찬 칸이면 'StorageOverMaxStack').
    //   다른 자원 칸이면 스왑하되, 일부만 놓으면 'WarehousePartialSwap'으로 거절한다.
    //   fromFrame : 끈 칸의 보이는 자리 — 찾기 중이면 서버 칸 번호('fromSlot')와 다르다
    private void TransferTo(InventoryGridPresenter target, EStorageTab tab, int fromFrame, int fromSlot, int toSlot)
    {
        if (target._current != null && target._current.IsFiltering)
        {
            _wait.RaiseRefusal(Lang.Get("UI.Inventory.NoDropWhileFiltering"));

            return;
        }

        SlotData? cell = _current != null && fromFrame < _current.Count ? _current.Get(fromFrame) : null;

        if (cell == null || fromSlot < 0)
        {
            return; // 끄는 사이 칸이 비었다 — 뒤이어 온 변경이 이미 다시 그렸다
        }

        if (tab != EStorageTab.Resource)
        {
            SendTransfer(target, tab, fromSlot, toSlot, 1);

            return;
        }

        int itemId = (int)cell.Value.Key;
        int owned  = _data.FindItemAt(container, fromSlot)?.Count ?? 0;

        if (owned <= 0)
        {
            return; // 화면이 아직 낡았다 — 뒤이어 올 InventoryChanged가 이 칸을 지운다
        }

        if (owned == 1)
        {
            SendTransfer(target, tab, fromSlot, toSlot, 1);

            return;
        }

        string question = Lang.Get(IsInventory ? "UI.Inventory.AskStore" : "UI.Inventory.AskTakeOut");

        // ※ 팝업이 떠 있는 사이 칸이 바뀌어도 그대로 보낸다 — 어긋났으면 서버가 거절한다(클라가 다시 재지 않는다).
        _ui.AskAmount(itemId, owned, question, amount => SendTransfer(target, tab, fromSlot, toSlot, amount),
                      amount => UIRichText.Label(Lang.Format("UI.Inventory.PreviewSlotLeft", $"{owned - amount:N0}")));
    }

    // 보관함 사이 이동 요청을 보낸다 (TransferTo · 수량 팝업 확인에서 호출).
    //   target : 받는 격자 — 성공하면 그 칸이 튄다('s_landing')
    private void SendTransfer(InventoryGridPresenter target, EStorageTab tab, int fromSlot, int toSlot, int count)
    {
        if (!CanSendSlotRequest("창고 이동"))
        {
            return;
        }

        _network.Send(new C_WarehouseTransferRequest
        {
            From     = container,
            Tab      = tab,
            FromSlot = fromSlot,
            ToSlot   = toSlot,
            Count    = count
        });

        string label = Lang.Get(IsInventory ? "UI.Inventory.WaitStore" : "UI.Inventory.WaitTakeOut");

        ClientLogger.Info(ClientLogger.Send, $"{label} 요청 — {tab} {fromSlot} → {toSlot} · {count}개");

        s_slotWaitHandle = _wait.Begin(label, onClosed: OnSlotWaitClosed);
        s_landing        = (target, toSlot);
    }

    // 끌기를 접는다 — 그림을 거두고 흐린 칸을 되돌린다 (놓기 · 탭 전환 · 비활성화에서 호출).
    //   keepGhost : 그림을 남긴다 — 놓기는 그림을 칸으로 날려 보낸 뒤 거둔다('FlyGhost')
    private void CancelSlotDrag(bool keepGhost = false)
    {
        if (_dragFrom < 0)
        {
            return;
        }

        _dragFrom = -1;

        if (_highlightGrid != null)
        {
            _highlightGrid.HighlightFrame(-1);
            _highlightGrid = null;
        }

        if (!keepGhost)
        {
            StopGhost();
        }

        Redraw(); // 흐리게 했던 칸을 원래 표시로 — 딤은 '나가 있음'과 같은 스위치라 통째로 다시 그린다
    }

    // 포인터 아래의 프레임 번호. 스크롤 영역 밖이거나 칸 사이면 -1 (EndSlotDrag에서 호출).
    //
    // ※ 프레임을 레이캐스트로 찾지 않는다 — 빈 프레임은 칸(SlotView)이 꺼져 있어 맞을 것이 없다.
    // ★ 보이는 영역부터 본다 — 스크롤에 가려진 프레임도 좌표는 살아 있어, 영역 밖(도구 줄 등)에 놓아도 걸린다.
    private int FindFrameAt(Vector2 screenPoint, Camera? eventCamera)
    {
        if (!ContainsInViewport(screenPoint, eventCamera))
        {
            return -1;
        }

        for (int i = 0; i < _openFrames; i++)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_frames[i], screenPoint, eventCamera))
            {
                return i;
            }
        }

        return -1;
    }

    // 끌리는 칸 그림을 그 칸 모양으로 띄운다 (BeginSlotDrag에서 호출).
    //
    // ※ 같은 칸 프리팹을 하나 더 찍어 쓴다 — 칸 자체를 끌어 올리면 레이아웃 그룹에서 빠져 프레임이 흔들린다.
    // ※ 크기는 프레임을 따른다 — 프레임은 창 폭에 맞춰 늘어나므로('SnapToFrame' 주석) 프리팹 크기를 쓰면 어긋난다.
    // ★ 그림에 **자기 캔버스**를 단다 — 루트 캔버스에 붙이기만 하면 'overrideSorting'인 열 캔버스들 뒤에 깔린다.
    private void ShowGhost(in SlotData data, int frameIndex)
    {
        if (_ghost == null || _ghostRoot == null)
        {
            _ghostCanvas = slotParent.GetComponentInParent<Canvas>().rootCanvas;
            _ghostRoot   = (RectTransform)_ghostCanvas.transform;
            _ghost       = Instantiate(slotPrefab, _ghostRoot);
            _ghost.name  = "Drag Ghost (코드 생성)";

            _ghost.gameObject.AddComponent<Canvas>();

            _ghostGroup                = _ghost.gameObject.AddComponent<CanvasGroup>();
            _ghostGroup.blocksRaycasts = false; // 놓을 칸을 가리지 않는다
        }

        StopGhost(); // 앞 끌기의 그림이 아직 날아가는 중이다

        _ghostGroup!.alpha          = GhostAlpha;
        _ghost.transform.localScale = Vector3.one;

        var   frame = (RectTransform)_frames[frameIndex];
        var   rect  = (RectTransform)_ghost.transform;
        float scale = frame.lossyScale.x / _ghostRoot.lossyScale.x;

        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = frame.rect.size * scale;

        _ghost.Clear();
        _ghost.SetNameVisible(false); // 격자 칸과 같게 — 'GetOrCreateView'
        _ghost.Bind(data);
        _ghost.gameObject.SetActive(true);
        DrawMarks(_ghost, data, frameIndex, isGhost: true);

        // ※ 켠 뒤에 건다 — 꺼진 채로 넣은 'overrideSorting'은 켤 때 풀리는 경우가 있다.
        var canvas = _ghost.GetComponent<Canvas>();

        canvas.overrideSorting = true;
        canvas.sortingOrder    = GhostSortingOrder;
    }

    // 끌리는 그림을 띄운 캔버스의 카메라 — 오버레이 캔버스면 null이다 (MoveSlotDrag에서 호출).
    private Camera? GhostCamera()
        => _ghostCanvas == null || _ghostCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _ghostCanvas.worldCamera;

    // 놓은 뒤 그림을 칸으로 날려 보내고 거둔다 (EndSlotDrag에서 호출 · T-177).
    //   grid · frame : 날아갈 칸 — 놓은 칸, 또는 놓을 곳이 없었으면 원래 칸
    //   landing      : 놓은 칸으로 빨려 드는가(짧고 살짝 작아진다). 아니면 원래 칸으로 미끄러져 돌아간다
    // ※ 칸은 서버 응답이 와야 바뀐다 — 그림은 "어디로 갔는지"만 보여 주고 사라진다. 바뀐 칸은 응답 뒤에 튄다('PlayLanding').
    private void FlyGhost(InventoryGridPresenter grid, int frame, bool landing)
    {
        if (_ghost == null || _ghostRoot == null || _ghostGroup == null || frame < 0 || frame >= grid._frames.Count)
        {
            StopGhost();

            return;
        }

        var       to       = (RectTransform)grid._frames[frame];
        Vector3   local    = _ghostRoot.InverseTransformPoint(to.TransformPoint(to.rect.center));
        float     duration = landing ? GhostLandTime : GhostReturnTime;
        Transform ghost    = _ghost.transform;

        StopGhost(hide: false);

        _ghostSeq = DOTween.Sequence()
                           .SetLink(_ghost.gameObject, LinkBehaviour.KillOnDisable)
                           .SetUpdate(true);

        _ghostSeq.Insert(0f, ghost.DOLocalMove(local, duration).SetEase(landing ? Ease.OutQuad : Ease.OutCubic));
        _ghostSeq.Insert(duration * 0.5f, _ghostGroup.DOFade(0f, duration * 0.5f));

        if (landing)
        {
            _ghostSeq.Insert(0f, ghost.DOScale(0.9f, duration));
        }

        _ghostSeq.OnKill(HideGhost);
    }

    // 날아가던 그림을 끊는다 (ShowGhost · CancelSlotDrag · FlyGhost에서 호출).
    //   hide : 그림도 거둔다. false면 다음 연출이 지금 자리에서 이어 간다
    private void StopGhost(bool hide = true)
    {
        Sequence? seq = _ghostSeq;

        _ghostSeq = null;

        if (seq != null && seq.IsActive())
        {
            seq.OnKill(null);
            seq.Kill();
        }

        if (hide)
        {
            HideGhost();
        }
    }

    // 그림을 거둔다 — 다 날아갔을 때도, 도중에 끊겼을 때도 (OnKill)
    private void HideGhost()
    {
        _ghostSeq = null;

        if (_ghost != null)
        {
            _ghost.gameObject.SetActive(false);
        }
    }

    // 이동이 성공했다 — 놓은 칸을 한 번 튀게 한다 (OnStorageSlotsResponded에서 호출 · T-177).
    // ※ 칸(SlotView)이 아니라 프레임을 튀운다 — 칸은 다시 그릴 때 바뀌어도 프레임은 그 자리에 있다.
    private static void PlayLanding()
    {
        if (s_landing == null)
        {
            return;
        }

        (InventoryGridPresenter grid, int frame) = s_landing.Value;

        s_landing = null;

        if (grid == null || frame < 0 || frame >= grid._frames.Count)
        {
            return; // 그 사이 격자가 파괴됐거나 칸 수가 줄었다
        }

        Transform target = grid._frames[frame];

        target.DOKill(complete: true);
        target.DOPunchScale(Vector3.one * 0.12f, 0.25f, 6, 0.5f)
              .SetUpdate(true)
              .SetLink(target.gameObject, LinkBehaviour.KillOnDisable)
              .OnKill(() =>
              {
                  if (target != null)
                  {
                      target.localScale = Vector3.one;
                  }
              });
    }

    // [정렬]·칸 이동 요청을 지금 보내도 되나 (SortCurrent · BeginSlotDrag에서 호출).
    //
    // 로그인 전에 보내면 서버가 조용히 버려 응답이 안 온다 — 로딩만 남는다.
    private bool CanSendSlotRequest(string label)
    {
        if (s_slotWaitHandle != null)
        {
            return false; // 앞 요청의 응답을 기다리는 중 — 연타 방지 (다른 격자의 요청도 함께 막는다)
        }

        if (!_data.IsLoggedIn)
        {
            ClientLogger.Warn(ClientLogger.Send, $"{ContainerLabel} {label} 요청을 보내지 않았다 — 로그인이 먼저다(서버가 응답 없이 버린다)");

            return false;
        }

        return true;
    }

    // 정렬·칸 이동·보관함 사이 이동 결과 도착 — 칸은 'PlayerDataModel'이 이미 반영했다. 대기만 닫는다
    // (PlayerDataModel.StorageSlotsResponded · WarehouseTransferResponded 구독)
    // ※ 격자마다 구독하지만 대기는 하나다 — 먼저 받은 격자가 닫으면 'OnSlotWaitClosed'가 비워 두 번째는 할 일이 없다.
    private void OnStorageSlotsResponded(EResultCode code)
    {
        if (code == EResultCode.Ok)
        {
            PlayLanding(); // 대기를 닫기 전에 — 닫히면 'OnSlotWaitClosed'가 튈 칸을 잊는다
            s_slotWaitHandle?.Succeed();

            return;
        }

        s_slotWaitHandle?.Fail(ResultMessages.ToText(code));
    }

    // 대기가 끝났다(성공·실패·타임아웃 공통) — 다음 요청을 받는다 (ServerWaitManager.Begin의 onClosed)
    private static void OnSlotWaitClosed()
    {
        s_slotWaitHandle = null;
        s_landing        = null;
    }

    // 지금 탭을 서버의 탭 값으로 옮긴다. 격자 탭이 아니면 false (SortCurrent · EndSlotDrag에서 호출).
    private bool TryGetStorageTab(out EStorageTab tab)
    {
        switch (_currentTab)
        {
            case InventoryTab.Resource:  tab = EStorageTab.Resource;  return true;
            case InventoryTab.Character: tab = EStorageTab.Character; return true;
            case InventoryTab.Equipment: tab = EStorageTab.Equip;     return true;
        }

        tab = default;

        return false;
    }

    // 클라 정렬 기준 → 서버 정렬 기준 (SortCurrent에서 호출).
    private static EStorageSortKey ToServerSortKey(InventorySortKey key) => key switch
    {
        InventorySortKey.Name  => EStorageSortKey.Name,
        InventorySortKey.Count => EStorageSortKey.Count,
        _                      => EStorageSortKey.Rarity,
    };

    #endregion

    #region 상자 개봉

    // 칸을 좌클릭했다 — 장비면 큐브 창, 캐릭터면 응축 창, 상자면 몇 개 열지 묻고 개봉을 요청한다 (SlotView.LeftClicked 구독)
    //
    // 상자가 아닌 자원 칸은 아무 일도 하지 않는다. 좌클릭에 다른 뜻이 붙기 전까지는 그게 맞는 반응이다.
    // 수량을 묻는 동선은 판매 담기와 **똑같이** 간다 — 1개면 묻지 않고, 2개 이상이면 팝업을 띄운다.
    private void OnSlotLeftClicked(SlotView view)
    {
        if (view.IsEmpty)
        {
            return;
        }

        bool isArtifact = _currentTab == InventoryTab.Equipment && EquipSlotSource.IsArtifactKey(view.Key);

        // Ctrl+좌클릭 — 잠금(캐릭터·장비 T-137 · 자원 T-159 · 아티팩트 T-188). 상자 칸이어도 열지 않고 잠금만 뒤집는다.
        if (_keys.IsLockToggleHeld)
        {
            ToggleLock(view.Key);

            return;
        }

        // 아티팩트 칸 — 아티팩트 창을 그 번호로 연다(T-151). 큐브 창은 상급 큐브 결과를 고르기 전이면 닫히지 않는다 — 열지 않는다.
        if (isArtifact)
        {
            if (!equipEnchant.TryClose())
            {
                return;
            }

            RevealInventoryColumn();
            artifactWindow.Open(EquipSlotSource.ArtifactTidOf(view.Key));

            return;
        }

        // 장비 칸 — 큐브 창을 그 장비로 연다(T-095). 착용 중이어도 연다 — 창이 [해제하고 사용]으로 말한다.
        if (_currentTab == InventoryTab.Equipment)
        {
            RevealInventoryColumn();
            artifactWindow.Close();
            equipEnchant.Open(view.Key);

            return;
        }

        // 캐릭터 칸 — 닫혀 있으면 응축 창을 열고, 열려 있으면 재료를 고른다(T-130). 배치·착용 중이어도 대상으로는 연다.
        if (_currentTab == InventoryTab.Character)
        {
            RevealInventoryColumn();
            characterCondense.OnCharacterClicked(view.Key);

            return;
        }

        if (!IsItemKeyTab)
        {
            return;
        }

        int itemId = (int)view.Key;

        // 자동 사용 소모품(영약 · 나침반) — 직접 쓰지 않고 작업슬롯 설정에서 켜게 안내한다(T-212 · #153)
        if (ItemUseLabel.TryGet(itemId, out var autoUse) && ItemUseLabel.IsAutoUsable(autoUse.UseEffect))
        {
            _wait.RaiseToast(Lang.Get("UI.ItemUse.TurnOnInSlot"));

            return;
        }

        // 레이드 물약 — 여기서 쓰지 않는다. 레이드 화면의 물약 칸에서 가져갈 수를 고르게 안내한다(#189 — 서버도 'RaidOnlyItem'으로 거절한다)
        if (ItemUseLabel.TryGet(itemId, out var raidOnly) && ItemUseLabel.IsRaidOnly(raidOnly.UseEffect))
        {
            _wait.RaiseToast(Lang.Get("UI.ItemUse.BringToRaid"));

            return;
        }

        // 소모품 — 사용 창에서 대상·개수를 고른다(T-194). 서버도 소모품을 상자보다 먼저 본다('TryUseConsumable')
        if (ItemUseLabel.IsUsable(itemId))
        {
            AskItemUse(itemId);

            return;
        }

        if (!GameDataLoader.IsBox(itemId))
        {
            return;
        }

        if (_isOpeningBox)
        {
            return; // 앞 요청의 응답을 기다리는 중 — 연타 방지
        }

        int owned = _data.GetItemCount(itemId);

        if (owned <= 0)
        {
            return; // 화면이 아직 낡았다 — 뒤이어 올 InventoryChanged가 이 칸을 지운다
        }

        // 유물 감정은 골드가 든다(T-150 · T-151) — 1개도 못 내면 보내지 않고 칸을 흔든다. 골드 든 상자는 살 수 있는 만큼만 고르게 한다.
        // ※ 비용은 미리 보기다 — 사이에 골드가 줄면 서버가 'NotEnoughCurrency'로 거절한다.
        long unitCost   = _data.GetAppraiseCost(itemId);
        int  affordable = unitCost > 0L ? (int)System.Math.Min(_data.Gold / unitCost, int.MaxValue) : int.MaxValue;

        if (affordable <= 0)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Inventory.AppraiseNoGold", $"{unitCost:N0}"), view.transform);

            return;
        }

        // 유물은 1개씩 감정한다(#88 · T-186) — 수량 없이 확인만 묻는다. 서버가 2개 이상을 'InvalidUseCount'로 거절한다.
        //   상자는 50개씩 까는 자원 보너스, 유물은 1개씩 까는 도감 채우기다 — 결과 창도 연출에 나온 1개만 보여 준다.
        //   묻는 이유 — 유물은 드물고 감정에 골드가 든다. 바로 열면 잘못 누른 한 번이 되돌릴 수 없다(2026-10-29 사용자 결정).
        if (GameDataLoader.GetItemType(itemId) == ItemType.Relic)
        {
            _ui.AskConfirm(Lang.Format("UI.Inventory.AskAppraiseOne", GameDataLoader.GetItemName(itemId), $"{unitCost:N0}"),
                           () => OpenBox(itemId, 1));

            return;
        }

        // ※ 한 번에 여는 수는 'Constants.BoxOpenMax'까지다 — 넘기면 서버가 'InvalidUseCount'로 거절한다.
        //   지금은 상자 최대 수량(50)과 같아 걸리지 않지만, 두 값은 엑셀에서 따로 바뀐다.
        int maxOpen = Mathf.Min(owned, (int)Constants.BoxOpenMax, affordable);

        // 1개짜리는 물어볼 것이 없다. 팝업을 띄워 봐야 확인을 한 번 더 누르게 할 뿐이다.
        if (maxOpen == 1)
        {
            OpenBox(itemId, 1);

            return;
        }

        string question = unitCost > 0L
            ? Lang.Format("UI.Inventory.AskAppraise", $"{unitCost:N0}")
            : Lang.Get("UI.Inventory.AskOpen");

        // ※ 팝업을 직접 들지 않고 'UIManager'를 거치는 이유는 판매 담기와 같다('!Overlay Canvas').
        _ui.AskAmount(itemId, maxOpen, question, amount => OpenBox(itemId, amount),
                      amount => OpenPreview(owned, unitCost, amount));
    }

    // 상자 개봉 수량 팝업의 미리보기 — "비용 1,500 G · 열고 나면 3개 남습니다" (비용은 감정 골드가 드는 상자만)
    private static string OpenPreview(int owned, long unitCost, int amount)
    {
        string left = UIRichText.Label(Lang.Format("UI.Inventory.PreviewOpenLeft", $"{owned - amount:N0}"));

        return unitCost > 0L
            ? $"{UIRichText.Label(Lang.Get("UI.Inventory.PreviewCost"))} {UIRichText.Gold(unitCost * amount)}{UIRichText.Dot}{left}"
            : left;
    }

    // 상자를 'count'개 연다 (OnSlotLeftClicked · 수량 팝업 확인에서 호출).
    //
    // 로그인 전에 보내면 서버가 User를 못 찾아 조용히 버린다 — 클라 입장에선 응답도 오류도
    // 없어서 "눌렀는데 아무 일도 안 일어난다"로만 보인다. 보내기 전에 여기서 끊고 이유를 남긴다.
    //
    // ⚠️ 수량 팝업이 뜬 사이 채취·판매로 보유량이 바뀔 수 있다 — 그 사이 모자라졌으면
    //   서버가 'NotEnoughItem'으로 거절한다. **클라가 다시 재지 않는다**(거절은 서버가 한다).
    private void OpenBox(int itemId, int count)
    {
        if (_isOpeningBox)
        {
            return;
        }

        if (!_data.IsLoggedIn)
        {
            ClientLogger.Warn(ClientLogger.Send, "상자 개봉 요청을 보내지 않았다 — 로그인이 먼저다(서버가 응답 없이 버린다)");

            return;
        }

        _network.Send(new C_ItemUseRequest
        {
            ItemTID = itemId,
            Count   = count
        });

        ClientLogger.Info(ClientLogger.Send, $"상자 개봉 요청 — TID={itemId}, {count}개");

        s_lastOpener = this;

        // 대기 시작 — 로딩 표시·무응답 감시·알림은 ServerWaitManager가 공통으로 처리한다.
        _isOpeningBox = true;
        _waitHandle   = _wait.Begin(Lang.Format(GameDataLoader.GetOpenCostGold(itemId) > 0L ? "UI.Inventory.WaitAppraise" : "UI.Inventory.WaitOpenBox", count),
                                    onClosed: OnWaitClosed);
    }

    // 소모품 칸 좌클릭 — 사용 창을 띄운다 (OnSlotLeftClicked에서 호출 · T-194).
    // 묘약(특성 초기화)은 되돌릴 수 없어 [사용] 뒤에 한 번 더 묻는다(2026-11-14 사용자 결정 — 유물 감정 확인과 같은 방식).
    private void AskItemUse(int itemId)
    {
        if (_isOpeningBox)
        {
            return; // 앞 요청의 응답을 기다리는 중 — 연타 방지
        }

        int owned = _data.GetItemCount(itemId);

        if (owned <= 0)
        {
            return; // 화면이 아직 낡았다 — 뒤이어 올 InventoryChanged가 이 칸을 지운다
        }

        _ui.AskItemUse(itemId, owned, choice =>
        {
            bool isReset = ItemUseLabel.TryGet(itemId, out var use) && use.UseEffect == GameData.ItemUseEffect.TraitReset;

            if (isReset)
            {
                _ui.AskConfirm(Lang.Get("UI.ItemUse.AskReset"), () => SendItemUse(choice));

                return;
            }

            SendItemUse(choice);
        });
    }

    // 소모품을 쓴다 — 상자 개봉과 같은 'C_ItemUseRequest'다 (AskItemUse의 사용 창 · 확인 팝업에서 호출).
    // 대기 손잡이도 개봉과 한 벌이다 — 실패는 'OnItemUseFailed'가 그대로 받는다.
    private void SendItemUse(ItemUsePresenter.Choice choice)
    {
        if (_isOpeningBox)
        {
            return;
        }

        if (!_data.IsLoggedIn)
        {
            ClientLogger.Warn(ClientLogger.Send, "소모품 사용 요청을 보내지 않았다 — 로그인이 먼저다(서버가 응답 없이 버린다)");

            return;
        }

        _network.Send(new C_ItemUseRequest
        {
            ItemTID           = choice.ItemTid,
            Count             = choice.Count,
            TargetCharacterId = choice.TargetCharacterId,
            TargetSlotIndexes = choice.TargetSlots,
        });

        ClientLogger.Info(ClientLogger.Send, $"소모품 사용 요청 — TID={choice.ItemTid}, {choice.Count}개, 캐릭터={choice.TargetCharacterId}, 슬롯={(choice.TargetSlots != null ? string.Join(",", choice.TargetSlots) : "-")}");

        _isOpeningBox         = true;
        _useTargetCharacterId = choice.TargetCharacterId;
        _waitHandle           = _wait.Begin(Lang.Format("UI.ItemUse.Wait", GameDataLoader.GetItemName(choice.ItemTid)), onClosed: OnWaitClosed);
    }

    // 소모품 사용 성공 도착 — 대기를 닫고 몇 개를 썼는지 한 줄 알린다 (PlayerDataModel.ConsumableUsed 구독 · T-194).
    // 효과는 화면에 조용히 드러난다(슬롯 칩 · 캐릭터 레벨) — 알림이 없으면 눌렀는지 모른다.
    // ※ 비약은 만렙에 필요한 만큼만 빠진다 — 그래서 요청 개수가 아니라 'usedCount'를 적는다.
    // ※ 대기 손잡이가 없으면 이 격자가 보낸 것이 아니다(인벤토리·창고 격자가 함께 받는다).
    private void OnConsumableUsed(int itemId, int usedCount)
    {
        Services.Get<SoundManager>().PlaySfx(Sounds.ItemUse); // 대기 여부와 상관없이 — 내가 쓴 것만 이 응답이 온다
        if (_waitHandle == null)
        {
            return;
        }

        _waitHandle.Succeed();

        // 비약 — '죽음의 사신에게 성장의 비약 (소) 10개를 사용해 Lv36 (45%)가 되었습니다'.
        // ※ 캐릭터 갱신은 이 응답보다 먼저 온다(서버가 경험치를 주며 알린 뒤 응답한다) — 지금 값이 곧 결과다.
        if (_useTargetCharacterId != 0 && _data.FindCharacter(_useTargetCharacterId) is { } character)
        {
            _wait.RaiseToast(Lang.Format("UI.ItemUse.UsedExp",
                                         _data.GetCharacterName(character.CharacterId),
                                         GameDataLoader.GetItemName(itemId),
                                         usedCount,
                                         ItemUseLabel.LevelWithPercent(character.Level, character.Exp)));

            return;
        }

        // 레이드권 — 효과가 다른 화면(레이드)에 쌓여 여기서는 안 보인다. 쓴 개수 대신 얻은 도전권을 말한다(#136)
        if (ItemUseLabel.TryGet(itemId, out ItemUseTableRow use) && use.UseEffect == ItemUseEffect.RaidTicket)
        {
            _wait.RaiseToast(ItemUseLabel.RaidTicketGain(use, usedCount));

            return;
        }

        _wait.RaiseToast(Lang.Format("UI.ItemUse.Used", GameDataLoader.GetItemName(itemId), usedCount));
    }

    // 개봉 성공 도착 — 대기를 조용히 닫는다. 보상 표시는 'GachaResultPresenter'가 맡는다
    // (PlayerDataModel.ItemUseCompleted 구독)
    // ※ 인벤토리가 차서 보상이 우편으로 갔으면 한 줄 알린다 — 결과창만 보면 인벤토리에 들어온 줄 안다.
    //   알림은 '!Overlay Canvas'에서 결과창보다 뒤 형제라 그 위에 뜬다.
    // ※ 대기 손잡이가 없으면 이 격자가 연 것이 아니다(인벤토리·창고 격자가 함께 받는다) — 알림은 연 쪽이 한다.
    private void OnItemUseCompleted(int itemId, List<GachaRewardInfo> rewards, bool storedInMail)
    {
        if (_waitHandle == null)
        {
            return;
        }

        _waitHandle.Succeed();

        if (storedInMail)
        {
            _wait.RaiseNotice(Lang.Get("UI.Inventory.RewardToMail"));
        }
    }

    // 개봉 실패 도착 — 사유를 사람이 읽을 문구로 옮겨 알림에 띄운다 (PlayerDataModel.ItemUseFailed 구독)
    private void OnItemUseFailed(EResultCode code)
    {
        _waitHandle?.Fail(ResultMessages.ToText(code));
    }

    // 대기가 끝났다(성공·실패·타임아웃 공통) — 다시 열 수 있게 푼다 (ServerWaitManager.Begin의 onClosed)
    private void OnWaitClosed()
    {
        _isOpeningBox = false;
        _waitHandle   = null;
    }

    #endregion

    #region 잠금

    // 그 개체(자원은 종류)의 잠금을 뒤집어 서버에 보낸다 (OnSlotLeftClicked — Ctrl+좌클릭).
    // ※ 칸은 응답이 온 뒤에 바뀐다(낙관적 갱신 없음) — 자물쇠가 서버와 어긋나면 "잠긴 줄 알았는데 팔렸다"가 된다.
    // ※ 자원은 'Id'가 아이템 TID다(T-159) — 보유 0개여도 잠글 수 있지만 칸이 있어야 누를 수 있다. 아티팩트는 번호다(T-188).
    private void ToggleLock(long key)
    {
        bool isArtifact = _currentTab == InventoryTab.Equipment && EquipSlotSource.IsArtifactKey(key);

        if (isArtifact)
        {
            key = EquipSlotSource.ArtifactTidOf(key); // 칸 Key(음수) → 서버가 받는 번호
        }

        (ELockTarget target, bool? locked) = _currentTab switch
        {
            InventoryTab.Character                => (ELockTarget.Character, _data.FindCharacter(key)?.IsLocked),
            InventoryTab.Equipment when isArtifact => (ELockTarget.Artifact,  _data.IsArtifactLocked((int)key)),
            InventoryTab.Equipment                => (ELockTarget.Equip,     _data.FindEquip(key)?.IsLocked),
            InventoryTab.Resource                 => (ELockTarget.Resource,  _data.IsItemLocked((int)key)),
            _                                     => (ELockTarget.None,      (bool?)null),
        };

        if (target == ELockTarget.None || locked == null || !_data.IsLoggedIn || !_lockPending.Add((target, key)))
        {
            return; // 잠금이 없는 탭 · 낡은 칸 · 같은 개체의 응답을 기다리는 중
        }

        _network.Send(new C_EntityLockRequest { Target = target, Id = key, Locked = !locked.Value });
    }

    // 잠금 결과 — 칸은 캐시 갱신('CharactersChanged'·'EquipsChanged'·'InventoryChanged')으로 다시 그려진다. 여기서는 거절만 알린다 (PlayerDataModel.EntityLockCompleted 구독)
    private void OnEntityLockCompleted(S_EntityLockResponse res)
    {
        _lockPending.Remove((res.Target, res.Id));

        if (res.Result != EResultCode.Ok)
        {
            _wait.RaiseNotice(ResultMessages.ToText(res.Result));
        }
    }

    #endregion

    #region 보조

    // 씬에 깔린 프레임을 모으고, 더 만들 때 본뜰 원본을 떠 둔다 (EnsureInitialized에서 호출).
    //
    // ※ 앞서 예외로 초기화가 끊겼으면 다시 불릴 수 있다 — 비우고 시작해야 중복으로 쌓이지 않는다.
    // ※ 원본은 칸이 들어가기 전에 뜬다 — 나중에 뜨면 첫 프레임 안의 칸(SlotView)까지 복제된다.
    private void CacheFrames()
    {
        _frames.Clear();
        _views.Clear();
        _shines.Clear();
        _openFrames = 0;

        foreach (Transform frame in slotParent)
        {
            _frames.Add(frame);
            _views.Add(null);
            _shines.Add(null);
        }

        if (_frames.Count == 0)
        {
            ClientLogger.Error(ClientLogger.UI,
                "칸 프레임이 하나도 없다 — Slot Parent가 Content를 가리키는지 확인할 것.", this);

            return;
        }

        if (_frameTemplate == null)
        {
            // 격자 자신 아래에 꺼 둔다 — Content 밖이라 레이아웃·칸 번호에 끼지 않는다.
            _frameTemplate      = Instantiate(_frames[0], transform, false);
            _frameTemplate.name = "Slot Template";
            _frameTemplate.gameObject.SetActive(false);
        }

        // 깔린 프레임은 우선 모두 연 것으로 친다 — 첫 'ApplyCapacity'가 칸 수에 맞춰 넘는 것을 끈다.
        _openFrames = _frames.Count;
    }

    // 연 프레임 수를 지금 탭의 칸 수에 맞춘다 (Redraw 첫머리에서 호출).
    //   모자라면 원본으로 프레임을 더 만들고, 넘는 프레임은 칸을 비우고 끈다. 칸 수가 그대로면 아무것도 하지 않는다.
    //
    // ※ 칸 수가 바뀔 때만 프레임을 켜고 끈다 — 'Redraw'마다 'SetActive'를 부르면 레이아웃 리빌드가 매번 돈다.
    // ※ 공급자가 없는 탭(특성)은 격자가 숨어 있어 칸 수를 묻지 않는다 — 지금 열린 수 그대로 둔다.
    private void ApplyCapacity()
    {
        if (!TryGetStorageTab(out EStorageTab tab))
        {
            return;
        }

        // 칸 노드가 내려가 칸 수보다 많이 들고 있으면(서버는 넘친 칸을 제자리에 둔다) 넘친 칸까지 연다 — 가진 것이 숨지 않게
        int capacity = Mathf.Max(0, _data.GetStorageCapacity(container, tab), _current?.Count ?? 0);

        if (capacity == _openFrames)
        {
            return;
        }

        while (_frames.Count < capacity && _frameTemplate != null)
        {
            Transform frame = Instantiate(_frameTemplate, slotParent, false);

            frame.name = $"Slot ({_frames.Count + 1})";
            frame.gameObject.SetActive(true);

            _frames.Add(frame);
            _views.Add(null);
            _shines.Add(null);
        }

        for (int i = 0; i < _frames.Count; i++)
        {
            bool open = i < capacity;

            if (!open)
            {
                HideView(i);
            }

            if (_frames[i].gameObject.activeSelf != open)
            {
                _frames[i].gameObject.SetActive(open);
            }
        }

        _openFrames = Mathf.Min(capacity, _frames.Count);
    }

    // 프리팹을 프레임 안에 안착시킨다 — 프레임을 **꽉 채운다**.
    // Instantiate 직후의 RectTransform은 프리팹에 저장된 좌표를 그대로 들고 오므로,
    // 이걸 하지 않으면 프레임 밖으로 삐져나간다.
    //
    // ★ 크기도 프레임을 따른다 — 프레임은 'FlexibleGridLayoutGroup'이 창 폭에 맞춰 늘리는데(예: 115px)
    //   프리팹은 100×100 고정이라, 위치만 맞추면 사방에 빈 테두리가 생겼다(2026-09-16).
    //   프리팹 루트를 스트레치로 바꾸지 않는 이유 — 가챠 결과 팝업이 같은 프리팹을 레이아웃에 넣어 쓴다.
    private static void SnapToFrame(RectTransform? rect)
    {
        if (rect == null)
        {
            return;
        }

        rect.anchorMin          = Vector2.zero;
        rect.anchorMax          = Vector2.one;
        rect.pivot              = new Vector2(0.5f, 0.5f);
        rect.sizeDelta          = Vector2.zero;
        rect.anchoredPosition3D = Vector3.zero;
        rect.localScale         = Vector3.one;
        rect.localRotation      = Quaternion.identity;
    }

    #endregion
}
