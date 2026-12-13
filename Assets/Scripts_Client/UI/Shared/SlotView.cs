using System;
using System.Collections.Generic;
using DG.Tweening;
using GameData;
using MikaProtocol;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 인벤토리 칸 하나의 표시. 프리팹에 붙는다.
// 비어 있는 칸은 파괴하지 않고 'Clear'로 비워 두었다가 재사용한다
// — 채취가 도는 동안, 탭을 오가는 동안 생성·파괴가 반복되면 GC 부담이 쌓인다.
//
// ■ 아이템 전용이 아니다
// 인벤토리 격자('InventoryGridPresenter')가 자원·캐릭터를 같은 칸으로 그리고,
// 가챠 결과 팝업('GachaResultPresenter')도 같은 프리팹을 쓴다 — 칸의 생김새가 같아야 하고,
// 같아야 할 것을 여러 벌로 두면 한쪽만 고쳐지기 때문이다.
// 그래서 이 뷰는 '어느 화면에 있는지'도 '무엇을 그리는지'도 모른다. 값은 부르는 쪽이 완성해서 넘긴다.
//
// ■ 클릭도 마찬가지다 — 여기서는 '무슨 뜻인지' 모른다
// 좌·우클릭을 이벤트로 위에 던지기만 하고, 그것이 판매 담기인지 상자 개봉인지는 격자가 정한다.
// 가챠 결과 팝업은 이 이벤트들을 구독하지 않아 아무 일도 일어나지 않는다.
public class SlotView : MonoBehaviour, IPointerClickHandler
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("등급 배경. 칸 전체를 덮는다 — 색만 등급에 따라 바뀐다")]
    private Image rarityImage = null!;

    [SerializeField, Tooltip("아이콘 — 자원·장비 아이콘 · 캐릭터 상반신. 그림이 없으면 자리 표시 네모(프리팹 색)")]
    private Image itemImage = null!;

    [SerializeField, Tooltip("칸 이름 — 아이템 이름 · 캐릭터 이름")]
    private TMP_Text nameText = null!;

    // ※ 'Count Text'(countText)에서 이름이 바뀐 자리다. 자원은 수량이 들어오고 캐릭터는 이 자리를 쓰지 않아
    //   더 이상 '수량 칸'이 아니다 — 무엇이 오든 "이름 아래 한 줄"이라는 자리로 부른다.
    //   (캐릭터는 배치 상태 → 적성 요약 문구 → 스트립으로 두 번 바뀌어 결국 이 자리를 떠났다.)
    //   프리팹은 새 이름으로 이미 저장했으므로 [FormerlySerializedAs]는 걷어냈다.
    [SerializeField, Tooltip("이름 아래 보조 문구 — 자원은 수량. 캐릭터 탭에서는 적성 스트립이 이 자리를 쓴다")]
    private TMP_Text subText = null!;

    // ※ 2026-11-21 — 수량도 LV·적성과 같은 어두운 배지 상자에 담는다. 예전 TMP '<mark>' 알약은 높이·어둡기가 배지와 달라
    //   "오른쪽 아래만 바탕 밝기가 다르다"는 지적을 받았다. 보조 문구는 이 상자의 자식이고, 상자 폭은 'FitBottomRow'가 정한다.
    [SerializeField, Tooltip("(선택) 보조 문구를 담는 어두운 배지 상자 — 오른쪽 아래 · LV 배지와 같은 바탕")]
    private GameObject? subBadge;

    // ※ 아이콘이 칸을 거의 채워 아래 글자가 그림 위에 얹힌다 — 밝은 그림(뿔·늑대·알)에서 크림색 글자가 묻혔다(2026-11-19).
    //   글자가 있을 때만 켠다 — 빈 칸·글자 없는 칸에 그늘만 남지 않게.
    [SerializeField, Tooltip("(선택) 아래 글자 띠 — 보조 문구·레벨 배지 밑에 까는 그늘('ui_label_shade'). 둘 중 하나가 켜졌을 때만 켜진다")]
    private GameObject? labelShade;

    // ※ 보조 문구와 **같은 밴드**를 쓴다 — 자원은 수량 한 줄, 캐릭터는 5칸 스트립.
    //   자리가 하나라는 것은 프리팹의 사실이라, 어느 쪽을 켤지는 이 칸이 쥔다('SetAptitudes').
    [CenterHeader("적성 스트립 (캐릭터 탭)")]
    [SerializeField, Tooltip("적성 5칸을 담은 하단 밴드. 자원 탭에서는 꺼진다")]
    private GameObject aptitudeStrip = null!;

    // ⚠️ **칸의 순서가 곧 산업이다** — 농사 · 채굴 · 벌목 · 사냥 · 발굴('IndustryLabel.DisplayOrder' — enum 값 순서가 아니다).
    //   배치 화면의 산업 버튼도 같은 순서로 만들어지므로(WorkStationSelectPresenter.BuildIndustryList)
    //   두 화면이 저절로 맞는다. **인스펙터에서 순서를 섞으면 값이 조용히 다른 산업 칸에 들어간다.**
    [SerializeField, NonReorderable, Tooltip("적성 값 칸 5개. 순서 = 농사·채굴·벌목·사냥·발굴")]
    private TMP_Text[] aptitudeValueTexts = new TMP_Text[0];

    // ※ 숫자 뒤에 옅게 깐다 — 값이 먼저 읽히고 어느 산업 칸인지는 그림이 거든다.
    // ⚠️ **칸의 순서가 곧 산업이다** — 값 칸과 같은 순서('IndustryLabel.DisplayOrder').
    [SerializeField, NonReorderable, Tooltip("(선택) 적성 칸의 산업 그림 5개. 순서 = 농사·채굴·벌목·사냥·발굴")]
    private Image[] aptitudeIconImages = new Image[0];

    // ※ 아이콘 왼쪽 여백(20px)에 세로로 선다 — 아이콘과 높이를 같게 두고, 아래에서 위로 찬다.
    //   높이는 고정값이 아니라 위아래 20px 안쪽 스트레치다 — 인벤토리 격자가 칸을 프레임 크기로 늘려도 아이콘과 함께 늘어난다.
    //   조작하는 슬라이더가 아니라 표시 전용이다(interactable 꺼짐 · 핸들 없음 · raycast 끔 — 우클릭을 가로채지 않는다).
    [CenterHeader("레벨 · 경험치 (캐릭터 탭)")]
    [SerializeField, Tooltip("현재 레벨의 경험치 진행. 왼쪽 벽 세로 막대 · 아래→위. 자원 탭·가챠 결과에서는 꺼진다")]
    private Slider expGauge = null!;

    // ※ 경험치 게이지의 **오른쪽 아래에 붙는다** — 게이지 바닥과 높이를 맞춘다.
    //   아이콘 모서리에 두면 초상화 형태(얼굴·전신…)에 따라 배지만 붕 뜬다. 게이지에 붙이면 둘이 한 덩어리로 읽힌다.
    [SerializeField, Tooltip("레벨 배지(바탕 포함). 게이지 오른쪽 아래 · 자원 탭·가챠 결과에서는 꺼진다")]
    private GameObject levelBadge = null!;

    [SerializeField, Tooltip("레벨 배지 안의 문구 — 'LV.19' · 만렙 'LV.MAX'")]
    private TMP_Text levelText = null!;

    [SerializeField, Tooltip("(선택) 레벨 배지 안의 그림 — 분류가 산업일 때, 글자가 칸에 안 들어가면 글자 대신 산업 그림을 보인다")]
    private Image? levelIcon;

    // ※ 오른쪽 아래 — 산업 그림 + 숫자 알약 하나(시안 2 · 2026-11-15 사용자). 다섯 산업 전부는 칸 툴팁이 말한다.
    //   글자('사냥 7')로 두던 보조 문구 자리를 그림으로 바꿨다 — 그림 위 맨 글자는 초상화 색에 묻혔다.
    [CenterHeader("최고 적성 알약 (캐릭터 탭)")]
    [SerializeField, Tooltip("가장 높은 적성 알약 — 어두운 바탕 + 산업 그림 + 숫자. 캐릭터 탭에서만 켜진다")]
    private GameObject bestAptitudeChip = null!;

    [SerializeField, Tooltip("알약 안의 산업 그림")]
    private Image bestAptitudeIcon = null!;

    [SerializeField, Tooltip("알약 안의 적성 숫자")]
    private TMP_Text bestAptitudeText = null!;

    // ※ 레벨 배지 바로 위 — 소형은 대상과 비슷하거나 작고, 대형은 큰 대상과 비슷하다는 것을 칸에서 바로 읽게(2026-10-18).
    [SerializeField, Tooltip("(선택) 크기 등급 배지 — '소' · '중' · '대'. 캐릭터 칸에서만 켜진다")]
    private GameObject? sizeBadge;

    [SerializeField, Tooltip("(선택) 크기 등급 배지 안의 문구")]
    private TMP_Text? sizeText;

    // ※ 크기 배지 바로 위 — 왼쪽 아래 배지 묶음(레벨 · 크기 · 종족)으로 한 덩어리로 읽는다.
    [SerializeField, Tooltip("(선택) 종족 배지 — '인' · '마' · '언' · '골'. 캐릭터 칸에서만 켜진다")]
    private GameObject? raceBadge;

    [SerializeField, Tooltip("(선택) 종족 배지 안의 문구")]
    private TMP_Text? raceText;

    // ※ 장비 탭에서는 보조 문구(효과)를 끈다 — 기본 능력치 문구는 툴팁으로 갔다(T-095).
    // ※ 칸 수만큼 네모를 그리던 것을 보석 하나로 바꿨다(2026-10-10 — 'EnchantGemView' 주석).
    [CenterHeader("인챈트 보석 (장비 탭)")]
    [SerializeField, Tooltip("오른쪽 아래 인챈트 보석 — 색 = 인챈트 등급, 인챈트 전이면 빈 보석. 장비 탭에서만 켜진다")]
    private EnchantGemView enchantGem = null!;

    // ※ LV 배지와 **같은 줄**, 오른쪽 끝은 **적성 스트립의 오른쪽 끝**과 맞춘다 — 왼쪽의 경험치 게이지가
    //   스트립 왼쪽 끝과 맞는 것과 짝이다(2026-10-07). 네모 하나가 낀 장비 하나의 등급이다(장비 탭의 인챈트 보석과는 다른 정보).
    [CenterHeader("장착 네모 (캐릭터 탭)")]
    [SerializeField, Tooltip("캐릭터가 낀 장비 4칸 — 무기·장신구1·장신구2·보석. 캐릭터 탭에서만 켜진다")]
    private EquipPipsView equipPips = null!;

    // ※ 글자가 아니라 그림이다 — 옛 폰트에 '★' 글리프가 없어 그림으로 정했다('Inventory 규칙.md').
    // ※ 오른쪽 세로 줄 — 왼쪽 경험치 게이지와 짝이다. 검은 바탕(Overlay 0.6) 위에 최고 ★ 수만큼 그리고, 얻은 ★만 금색 · 나머지는 빈 ★(회색).
    //   위 가운데 가로 줄로 두던 것을 옮겼다 — 초상화 머리 위에 묻혀 보이지 않았다(2026-11-21 사용자).
    //   자리는 최고 적성 알약(위 끝 27) 위 ~ '배'·'판' 표시(아래 끝 71) 아래를 꽉 채운다 — 12×42 · ★ 10×10 4개(2026-11-22 사용자 "크게"). 왼쪽 경험치 게이지가 LV 배지·자물쇠 사이를 채우는 것과 짝.
    // ※ 캐릭터 칸이면 ★0이어도 빈 ★ 4개를 그린다 — 응축으로 채울 자리가 보이게(2026-11-22 사용자). 캐릭터가 아닌 칸만 줄째 끈다.
    [CenterHeader("응축 ★ (캐릭터 탭)")]
    [SerializeField, Tooltip("★ 줄 — 오른쪽 세로 · 검은 바탕. 캐릭터 칸에서만 켜진다")]
    private GameObject starRow = null!;

    [SerializeField, NonReorderable, Tooltip("★ 그림 — 최고 ★(4) 이상. 아래부터 ★ 수만큼 금색, 나머지는 빈 ★")]
    private Image[] starImages = new Image[0];

    // 빈 ★ 색 — 검은 바탕 위에서 "자리는 있는데 아직 못 얻음"으로 읽히는 어두운 회색.
    private static readonly Color StarEmptyColor = new Color(0.36f, 0.36f, 0.36f, 1f);

    // ※ 응축 창이 열린 동안만 켜진다 — 대상은 파랑 테두리, 고른 재료는 노랑 테두리 + 체크.
    //   못 넣는 칸(다른 캐릭터 · 배치·착용 중)은 표시를 따로 두지 않고 흑백으로 그린다('SlotCondenseMark.Excluded').
    [SerializeField, Tooltip("응축 대상 표시 — 파랑 테두리. 평소에는 꺼져 있다")]
    private GameObject condenseTargetMark = null!;

    [SerializeField, Tooltip("응축 재료로 고름 표시 — 노랑 테두리 + 체크. 평소에는 꺼져 있다")]
    private GameObject condensePickMark = null!;

    // ※ "할 일이 남은 칸" 표시 — 지금은 상급 큐브 결과를 고르기 전인 장비뿐이다.
    //   빨간 테두리가 깜빡이고, 칸 아래쪽에 빨간 띠 '선택 대기'가 칸 폭만큼 깔린다(2026-10-11).
    //   ※ 처음엔 레벨 배지 자리(26×14)에 '선택'을 썼는데 글자가 작아 칸 수십 개 사이에서 보이지 않았다 — 띠로 바꿨다.
    //   색은 빨강(Negative) — 탭의 레드닷과 같은 "알림·경고" 색이다. 색은 프리팹의 UIThemeColor가 쥔다.
    //   둘 다 선택 참조다 — 가챠 결과처럼 이 표시가 필요 없는 곳에서는 비워 둔다.
    // ※ 테두리가 막대 넷이라(응축 표시와 같은 구조) 투명도는 루트의 'CanvasGroup'으로 한 번에 깜빡인다. 띠는 깜빡이지 않는다(글자가 읽혀야 한다).
    [SerializeField, Tooltip("(선택) 주의 표시 — 빨간 테두리 묶음의 CanvasGroup. 켜지면 투명도가 천천히 깜빡인다. 평소에는 꺼져 있다")]
    private CanvasGroup? attentionFrame;

    [SerializeField, Tooltip("(선택) 주의 띠 — 칸 아래쪽 빨간 띠 '선택 대기'. 주의 테두리와 함께 켜진다")]
    private GameObject? attentionBadge;

    // 주의 테두리 깜빡임 — 켤 때 만들고 끌 때 죽인다. 칸이 꺼지면 멈췄다가 다시 켜지면 이어진다(SetLink).
    private Tween? _attentionLoop;

    [SerializeField, Tooltip("판매 목록에 담겼음을 알리는 표시. 평소에는 꺼져 있다")]
    private GameObject sellMark = null!;

    // ※ 판매 표시와 자리가 같아도 겹치지 않는다 — 담기는 자원 탭에서만, 이 표시는 캐릭터·장비 탭에서만 켜진다.
    // ※ 뜻이 탭마다 다르다 — 캐릭터는 '작업슬롯에서 일하는 중', 장비는 '캐릭터가 끼고 있는 중'이다.
    //   칸은 그 판단을 모른다. 무엇을 뜻하든 "지금 다른 데 나가 있다"라서 같은 표시를 쓴다.
    [SerializeField, Tooltip("지금 쓰이고 있음을 알리는 표시 — 캐릭터는 작업 중, 장비는 장착 중. 평소에는 꺼져 있다")]
    private GameObject assignMark = null!;

    // ※ 왼쪽 위 모서리 — 오른쪽 위는 '판'·'배' 표시가 쓴다(시안 2 · 2026-11-15 · ★ 줄은 2026-11-21 오른쪽 세로로 옮겼다). 잠금은 셋과 함께 켜질 수 있다(잠긴 채 장착 중).
    [SerializeField, Tooltip("잠금 표시 — 왼쪽 위 자물쇠(T-137). 평소에는 꺼져 있다")]
    private GameObject lockMark = null!;

    // 적성 칸 수 = 1차 산업 5종. 표기 규칙("0은 X")과 함께 'AptitudeLabel'이 쥔다 —
    // 작업슬롯 선택 화면의 캐릭터 줄도 같은 5칸을 그린다.
    public static readonly int AptitudeCount = AptitudeLabel.Count;

    // 칸이 그릴 수 있어야 하는 ★ 수 — 'CharacterStarTable' 행 수(4)와 맞춘다. 프리팹의 ★ 그림 수 확인에만 쓴다.
    private const int MaxStarImages = 4;

    // 이 칸이 그리고 있는 대상. 자원은 ItemId, 캐릭터는 개체 번호. 비어 있으면 0.
    public long Key { get; private set; }

    // 아무것도 그리고 있지 않은 빈 칸인가.
    public bool IsEmpty => Key == 0;

    // 이 칸을 우클릭했다 — 무슨 뜻인지는 이 칸을 만든 화면이 정한다.
    public event Action<SlotView>? RightClicked;

    // 이 칸을 좌클릭했다 — 위와 같다. 인벤토리 격자가 '상자 개봉'으로 읽는다.
    public event Action<SlotView>? LeftClicked;

    // 나가 있는 칸을 얼마나 어둡게 할지 (RGB 배수). 알파는 건드리지 않는다 —
    // 반투명으로 만들면 뒤의 프레임이 비쳐 "빈 칸"과 헷갈린다.
    private const float AwayTint = 0.55f;

    // 찾기 조건에 안 맞는 칸의 흑백 밝기 배수와 글씨 투명도.
    // ※ 흑백으로 가르는 이유 — 딤(나가 있음)은 색조를 남기고 어둡게만 해서, 둘이 겹쳐도 구분된다.
    //   반투명은 쓰지 않는다(위 'AwayTint'와 같은 이유 — 빈 칸과 헷갈린다). 글씨만 옅게 한다.
    private const float FilteredOutTint      = 0.75f;
    private const float FilteredOutTextAlpha = 0.45f;

    // 화면이 보조 문구를 쓰겠다고 했나('SetSubVisible'). 적성 스트립과 자리가 같아
    // 문구를 되돌릴 때 이 값이 필요하다 — 스트립을 끈다고 팝업에서 꺼 둔 문구가 살아나선 안 된다.
    private bool _isSubAllowed = true;

    // 지금 딤 처리 중인가('SetDimmed'). 'Bind'가 등급색을 새로 칠하므로 여기서 다시 곱해 줘야 한다 —
    // 안 그러면 배치 중인 칸이 다음 갱신 때 밝아진다.
    private bool _isDimmed;

    // 지금 흑백 처리 중인가('SetFilteredOut'). 딤과 같은 이유로 'Bind' 뒤에 다시 반영한다.
    private bool _isFilteredOut;

    // 응축 창이 이 칸을 재료로 못 쓴다고 했나('SetCondenseMark'). 찾기 제외와 같은 흑백으로 그린다.
    // ※ 찾기와 플래그를 나눈 이유 — 응축 창을 닫으면 이것만 걷혀야 한다. 찾기 조건은 그대로 남는다.
    private bool _isCondenseExcluded;

    // 아이콘의 원래 색. 딤을 되돌릴 기준값이라 프리팹 값을 한 번만 읽어 둔다.
    private Color _itemBaseColor = Color.white;
    private Color _itemPlaceholderColor; // 그림이 없을 때의 네모 색 — 'PlaceholderColor'

    // 그림이 없는 칸(본 적 없는 아티팩트 등)의 자리 네모 — 등급 바탕 위에 파인 어두운 홈으로 보이게.
    // 밝은 단색이면 양피지 결에서 회색 판처럼 떠 보였다(2026-11-14).
    private static readonly Color PlaceholderColor = new Color(0f, 0f, 0f, 0.3f);

    // 이름·보조 문구의 원래 투명도. 흑백을 걷을 때 돌아갈 값이다 — 1로 되돌리면 테마가 준 투명도를 덮는다.
    private float _nameBaseAlpha = 1f;
    private float _subBaseAlpha  = 1f;

    // 딤을 걷었을 때 돌아갈 등급색. 'rarityImage.color'를 그대로 읽으면 이미 어두워진 값이라
    // 껐다 켤 때마다 점점 검어진다.
    private Color _rarityColor = RarityPalette.Unknown;

    // Special 등급을 그리고 있나 — 무지개 테두리('SpecialSlotFx')를 켠다(T-151). 연출은 처음 켤 때 코드로 붙인다
    private bool            _isSpecial;
    private SpecialSlotFx?  _specialFx;

    private bool _isInitialized;

    // 칸을 처음 상태로 맞춘다 (Unity 메시지). 첫 'Bind'가 먼저 왔으면 이미 끝났다
    private void Awake() => Initialize();

    // 필수 참조 검증 · 표시를 모두 끈 처음 상태 — 한 번만 돈다 (Awake · SetSubVisible · Bind · Clear에서 호출).
    //
    // ⚠️ 'Awake'에만 두면 안 된다 — **꺼진 부모 아래에서 만든 칸은 'Awake'가 켜질 때까지 미뤄진다.**
    //   그 사이 'Bind' · 'SetLevelBadge'로 채운 배지를 늦게 온 'Awake'가 도로 꺼서, 상자 결과에서 새로 만든 칸만
    //   레벨 · 수량 글자가 비었다(2026-12-13 — 둘째 개봉이 첫 개봉보다 칸이 많을 때만 났다).
    private void Initialize()
    {
        if (_isInitialized)
        {
            return;
        }

        _isInitialized = true;

        this.RequireRef(rarityImage,    nameof(rarityImage));
        this.RequireRef(itemImage,      nameof(itemImage));
        this.RequireRef(nameText,       nameof(nameText));
        this.RequireRef(subText,        nameof(subText));
        this.RequireRef(aptitudeStrip,  nameof(aptitudeStrip));
        this.RequireRef(expGauge,       nameof(expGauge));
        this.RequireRef(levelBadge,     nameof(levelBadge));
        this.RequireRef(levelText,      nameof(levelText));
        this.RequireRef(sellMark,       nameof(sellMark));
        this.RequireRef(assignMark,     nameof(assignMark));
        this.RequireRef(lockMark,       nameof(lockMark));
        this.RequireRef(enchantGem,      nameof(enchantGem));
        this.RequireRef(equipPips,       nameof(equipPips));
        this.RequireRef(starRow,            nameof(starRow));
        this.RequireRef(condenseTargetMark, nameof(condenseTargetMark));
        this.RequireRef(condensePickMark,   nameof(condensePickMark));
        this.RequireRef(bestAptitudeChip,   nameof(bestAptitudeChip));
        this.RequireRef(bestAptitudeIcon,   nameof(bestAptitudeIcon));
        this.RequireRef(bestAptitudeText,   nameof(bestAptitudeText));

        // ★ 그림이 최고 ★보다 적으면 높은 ★이 덜 그려진다 — 조용히 틀리므로 경고한다.
        if (starImages.Length < MaxStarImages)
        {
            ClientLogger.Warn(ClientLogger.UI, $"★ 그림이 {starImages.Length}개다 — 최고 ★ {MaxStarImages}보다 적다.", this);
        }

        // 칸이 5개가 아니면 값이 다른 산업 자리에 들어간다 — 위치가 곧 산업이라 조용히 틀린다.
        if (aptitudeValueTexts.Length != AptitudeCount)
        {
            ClientLogger.Warn(ClientLogger.UI,
                $"적성 칸이 {aptitudeValueTexts.Length}개다 — 1차 산업은 {AptitudeCount}종이라 자리가 어긋난다.", this);
        }

        _itemPlaceholderColor = PlaceholderColor;
        _itemBaseColor        = _itemPlaceholderColor;
        _nameBaseAlpha = nameText.alpha;
        _subBaseAlpha  = subText.alpha;

        // 아래 글자들을 픽셀 경계에 — 소수 좌표면 갈무리 1px 획이 회색으로 번진다(이슈 #132 · 'UIPixelSnap').
        // 배지는 글자가 아니라 배지 상자를 맞춘다 — 글자는 상자 안 정수 여백에 붙어 있어 함께 맞는다('FitBottomRow').
        AddPixelSnap(subBadge != null ? subBadge : subText.gameObject);
        AddPixelSnap(levelBadge);
        AddPixelSnap(bestAptitudeChip);

        ApplyRarityBackground();

        aptitudeStrip.SetActive(false);
        enchantGem.gameObject.SetActive(false);
        equipPips.gameObject.SetActive(false);
        expGauge.gameObject.SetActive(false);
        levelBadge.SetActive(false);
        // ※ 선택 참조는 '?.'로 거르지 않는다 — 비운 직렬화 필드는 C# null이 아니라 Unity 가짜 null이라 '?.'를 지나쳐 UnassignedReferenceException이 난다
        if (sizeBadge != null) sizeBadge.SetActive(false);
        if (raceBadge != null) raceBadge.SetActive(false);
        sellMark.SetActive(false);
        assignMark.SetActive(false);
        lockMark.SetActive(false);
        starRow.SetActive(false);
        bestAptitudeChip.SetActive(false);
        condenseTargetMark.SetActive(false);
        condensePickMark.SetActive(false);
    }

    // 칸을 클릭했다 — 좌·우를 갈라 위로 던진다 (EventSystem 클릭 콜백).
    //
    // 가운데 버튼은 버린다. 갈라 두지 않으면 판매 담기가 아무 버튼에나 걸린다.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            RightClicked?.Invoke(this);

            return;
        }

        if (eventData.button == PointerEventData.InputButton.Left)
        {
            LeftClicked?.Invoke(this);
        }
    }

    // 완성된 표시값을 그린다 ('InventoryGridPresenter'·'GachaResultPresenter'가 호출).
    //
    // 이름도 등급도 여기서 조회하지 않는다 — 출처가 탭마다 다르기 때문이다.
    // 자원은 'ItemTable', 캐릭터는 'CharacterTable', 가챠 보상은 패킷이 등급을 실어 온다.
    // 칸이 한쪽을 골라 버리면 다른 쪽이 조용히 무시된다.
    //
    public void Bind(in SlotData data)
    {
        Initialize();

        Key           = data.Key;
        _rarityColor  = RarityPalette.Get(data.Rarity);
        _isSpecial    = data.Rarity == GlobalRarity.Special;
        nameText.text = data.Name;
        subText.text  = data.Sub;

        SetIcon(data.Icon);
        SetSizeBadge(data.SizeBadge);
        SetRaceBadge(data.RaceBadge);
        ApplyTint();
        RefreshLabelShade();
    }

    // 등급 바탕 그림을 깐다 (Awake에서 한 번) — 어두운 판 + 등급색 테두리('RaritySkin').
    // 색은 여전히 'ApplyTint'가 등급색으로 입힌다(딤·흑백을 섞어야 해서). 그림이 없으면 프리팹 그대로 단색이다.
    private void ApplyRarityBackground() => RaritySkin.Dress(rarityImage);

    // 아이콘 칸 — 그림이 있으면 제 색(흰색 곱)으로, 없으면 어두운 자리 표시 네모로 (Bind · Clear에서 호출)
    private void SetIcon(Sprite? icon)
    {
        itemImage.sprite         = icon!;
        itemImage.preserveAspect = icon != null;
        _itemBaseColor           = icon != null ? Color.white : _itemPlaceholderColor;
    }

    // 보조 문구를 켜고 끈다 (칸을 만든 화면이 한 번만 부른다).
    //
    // 인벤토리는 "몇 개 갖고 있나"가 칸의 핵심이라 켜 두고, 가챠 결과는 뽑힌 것을
    // 그대로 늘어놓는 자리라 끈다 — 거기서는 개수가 칸이 아니라 목록의 길이로 드러난다.
    // ※ Clear는 이 상태를 되돌리지 않는다 — 풀에서 재사용돼도 화면의 결정이 유지돼야 한다.
    public void SetSubVisible(bool on)
    {
        Initialize(); // 'Bind'보다 먼저 불린다 — 적성 스트립이 프리팹 상태(켜짐)면 자리를 뺏긴 것으로 보고 수량을 끈 채 남는다

        _isSubAllowed = on;

        RefreshSubText();
    }

    // 이름 줄을 켜고 끈다 (칸을 만든 화면이 한 번 부른다 — 'SetSubVisible'과 같은 스위치).
    //   인벤토리 격자는 끈다 — 팰월드식: 칸은 그림 + 숫자 하나, 이름은 툴팁 제목이 말한다(2026-11-14 사용자).
    //   가챠 결과 · 아티팩트 도감은 켜 둔다 — 처음 보는 것을 늘어놓는 자리라 이름이 곧 내용이다.
    // ※ 끄면 아이콘이 칸을 꽉 채운다 — 등급 테두리 안쪽(FullBleedInset)까지(시안 2 · 2026-11-15). 표시들은 그림 위에 얹힌다.
    public void SetNameVisible(bool on)
    {
        nameText.gameObject.SetActive(on);

        var icon = itemImage.rectTransform;

        if (_iconOffsetBase == null)
        {
            _iconOffsetBase = (icon.offsetMin, icon.offsetMax);
        }

        if (on)
        {
            (icon.offsetMin, icon.offsetMax) = _iconOffsetBase.Value;

            return;
        }

        icon.offsetMin = new Vector2(FullBleedInset, FullBleedInset);
        icon.offsetMax = new Vector2(-FullBleedInset, -FullBleedInset);
    }

    // 이름을 끈 칸의 그림 여백 — 등급 바탕 테두리(그림 4칸 × 0.5배 = 화면 8)의 안쪽 홈까지만 비운다
    private const float FullBleedInset = 6f;

    private (Vector2 Min, Vector2 Max)? _iconOffsetBase; // 아이콘의 원래 여백 — 이름을 다시 켤 때 돌아갈 값

    // 보조 문구를 바꾼다 — 'Bind'가 준 문구 대신 화면이 지은 한 줄(캐릭터 칸의 가장 높은 적성 '채굴 9').
    public void SetSubText(string text)
    {
        subText.text = text;

        RefreshLabelShade();
    }

    // 가장 높은 적성 알약을 그린다 — 산업 그림 + 숫자. 'null'이면 끈다 (인벤토리 격자가 매번 그릴 때 호출 — 캐릭터 탭에서만 값이 온다).
    // 어느 산업이 가장 높은지는 격자가 고른다 — 이 칸은 캐릭터를 모른다('SetAptitudes'와 같은 이유).
    public void SetBestAptitude(EIndustryType? industry, byte value)
    {
        bool on = industry.HasValue;

        bestAptitudeChip.SetActive(on);

        if (!on)
        {
            return;
        }

        // 글자로 — '농사 5'(2026-11-20 사용자). 16px 산업 그림 + 숫자는 초상화 위에서 너무 작아 읽히지 않았다.
        // → 2026-11-21 산업 그림 + 숫자로 바꿨다가, 같은 날 다시 글자로(사용자 — 칸 아래 줄이 그림·글자로 섞여 통일성이 없다).
        //   산업 이름은 짧은 칸 표기('UI.SlotTag.*' — 농사 · Farm)를 쓴다. 왼쪽 분류 배지와 같은 표기다.
        _aptitudeLabel   = $"{Lang.Get("UI.SlotTag." + industry!.Value)} {AptitudeLabel.GetText(value)}";
        _aptitudeCompact = $"{Lang.Get("UI.SlotTag." + industry!.Value)}{AptitudeLabel.GetText(value)}";
        _aptitudeNumber = AptitudeLabel.GetText(value);
        _aptitudeIcon   = null;

        FitBottomRow();
    }

    private static void AddPixelSnap(GameObject target)
    {
        if (!target.TryGetComponent(out UIPixelSnap _))
        {
            target.AddComponent<UIPixelSnap>();
        }
    }

    // ── 아래 줄 글자(왼쪽 레벨·분류 배지 / 오른쪽 최고 적성·수량) ─────────────────────────────
    // 셋은 한 줄에 나란히 읽히므로 **글꼴·크기·그림자가 같아야 한다**(2026-11-21 사용자 — "한글 굵기도 숫자도 다르다").
    // 예전에는 14(적성) · 12(수량) · 자동 11.2(레벨)로 제각각이었다 — 갈무리는 12의 배수에서만 획이 1px로 또렷해서 크기가 다르면 굵기까지 달라 보인다.
    // 영어처럼 이름이 길면 둘이 겹쳤다("LVHunting 3") → 칸을 넓히지 않고 **두 글자를 같은 크기로 함께 줄인다**(UI 글자 넘침 규칙).
    private const float LabelFontSize = 12f; // 갈무리 1점 = 1px
    private const float LabelFontMin  = 8f;  // 이보다 작으면 읽히지 않는다
    private const int   BadgePadX     = 3;   // 배지 좌우 여백 — 정수라야 글자가 픽셀 경계에 남는다
    private const int   CornerInset   = 9;   // 칸 모서리에서 배지까지 — 등급 테두리(8)보다 1px 안(2026-11-21 사용자 "테두리와 겹친다") · 프리팹 배지 자리와 같다
    private const int   BadgeGap      = 2;   // 왼쪽 배지와 오른쪽 글자 사이

    private void OnRectTransformDimensionsChange()
    {
        // 격자가 칸 크기를 정하기 전(0)에 그린 줄을 크기가 정해진 뒤 다시 맞춘다
        if (levelBadge != null)
        {
            FitBottomRow();
        }
    }

    // 아래 줄 두 글자의 크기와 배지 폭을 정한다 (RefreshLabelShade · SetBestAptitude · 칸 크기가 바뀔 때).
    private void FitBottomRow()
    {
        float width = ((RectTransform)transform).rect.width;
        float scale = LabelScale(); // 오버레이 캔버스면 캔버스 배율 — 창 크기에 따라 1이 아니다(ScaleWithScreenSize)

        if (width <= 0f || scale <= 0f)
        {
            return;
        }

        _fitScale = scale;

        bool hasLeft  = levelBadge.activeSelf;
        bool hasApt   = bestAptitudeChip.activeSelf;
        bool hasSub   = !hasApt && subText.gameObject.activeSelf && subText.text.Length > 0;
        bool hasGem   = enchantGem.gameObject.activeSelf; // 장비 칸 — 오른쪽 아래를 인챈트 보석이 쓴다(분류 이름이 보석을 덮었다 · 2026-11-21)
        bool hasRight = hasApt || hasSub || hasGem;

        // ■ 화면 픽셀로 잰다 — 캔버스 배율이 0.9면 글꼴 12가 10.8px로 그려져 획이 1px·2px로 섞인다(2026-11-21 사용자 "굵기가 다르다").
        //   그래서 글꼴·여백·배지 크기를 '화면 px ÷ 배율'로 넣어, 어느 창 크기에서도 화면에는 12px · 여백 3px · 높이 18px로 그려지게 한다.
        // ■ 산업은 **언어와 상관없이 늘 그림**으로 — 적성: 그림 + 숫자 · 분류: 그림만(2026-11-21 사용자 "한글·영어를 다르게 보이면 안 된다").
        //   예전에는 영어만 안 들어갈 때 그림으로 바꿔 한글 '사냥 5' · 영어 '🏹5'로 갈렸다. 산업이 아닌 분류(유물·소모품 …)와 LV는 글자다.
        //   그래도 안 들어가면 둘을 함께 줄인다.
        //   배지 폭은 글자 폭 + 좌우 3px에 딱 맞춘다 — 남는 폭이 한쪽에 몰려 '글자 옆 빈칸'으로 보였다(2026-11-21 사용자).
        float room = (width - CornerInset * 2 - (hasLeft && hasRight ? BadgeGap : 0)) * scale; // 화면 px

        bool  leftIcon = _levelIcon != null && levelIcon != null;
        bool  aptIcon  = _aptitudeIcon != null;
        float sizePx   = LabelFontSize;
        float leftPx, rightPx;

        // ■ 줄이기 전에 적성 글자의 띄어쓰기부터 뺀다('농사 1' → '농사1') — 캐릭터 칸은 'LV.MAX'와 나란히 12px에 안 들어가
        //   둘 다 10~11px로 줄었다(2026-11-25). 띄어쓰기 한 칸이면 12px에 들어간다.
        _aptitudeUseCompact = false;

        while (true)
        {
            leftPx  = hasLeft ? MeasureLeft(sizePx, scale, leftIcon) : 0f;
            rightPx = hasApt  ? MeasureAptitude(sizePx, scale, aptIcon)
                    : hasSub  ? MeasureText(subText, subText.text, sizePx, scale, BadgePadX)
                    : hasGem  ? GemPx * scale : 0f;

            if (leftPx + rightPx <= room || sizePx <= LabelFontMin)
            {
                break;
            }

            if (hasApt && !aptIcon && !_aptitudeUseCompact)
            {
                _aptitudeUseCompact = true;

                continue;
            }

            sizePx -= 1f;
        }

        if (hasLeft)
        {
            SetBadgeSize(levelBadge, leftPx, scale);
        }

        if (hasApt)
        {
            SetBadgeSize(bestAptitudeChip, rightPx, scale);
        }

        if (subBadge != null)
        {
            subBadge.SetActive(hasSub);

            if (hasSub)
            {
                SetBadgeSize(subBadge, rightPx, scale);
            }
        }
    }

    private float _fitScale; // 마지막으로 맞춘 캔버스 배율 — 창 크기가 바뀌면 다시 맞춘다

    // 아래 줄 글자를 칸과 함께 키우나 — 끄면(기본) 칸을 키워도 글자는 화면 12px 그대로다.
    // 켜면 캔버스 배율만 보고 칸 자신의 확대(localScale)는 무시한다 — 감정 무대처럼 칸을 2배로 키운 자리에서
    // 글자도 2배(24px · 12의 배수라 획이 또렷하다)로 그려진다(2026-11-23 사용자 "오른쪽 아래 글자가 너무 작다").
    // ※ 커지는 트윈 중에도 글자 크기를 다시 재지 않는다 — 칸과 같이 자란다.
    public bool ScaleLabelsWithSlot { get; set; }

    private float LabelScale()
    {
        if (ScaleLabelsWithSlot)
        {
            Canvas? canvas = GetComponentInParent<Canvas>();

            if (canvas != null)
            {
                return canvas.rootCanvas.scaleFactor;
            }
        }

        return transform.lossyScale.x;
    }

    private string  _levelLabel     = string.Empty;
    private Sprite? _levelIcon;                     // 분류가 산업일 때의 산업 그림 — 글자가 안 들어갈 때 쓴다
    private string  _aptitudeLabel  = string.Empty; // '농사 5'
    private string  _aptitudeCompact = string.Empty; // '농사5' — 12px에 안 들어갈 때 먼저 쓰는 띄어쓰기 없는 꼴(FitBottomRow)
    private bool    _aptitudeUseCompact;
    private string  _aptitudeNumber = string.Empty; // '5' — 그림과 함께 쓸 때
    private Sprite? _aptitudeIcon;

    private const float IconPx = 16f; // 배지 안 산업 그림(화면 px) — 위아래 1px 여백(배지 18)
    private const float GemPx  = 20f; // 인챈트 보석이 차지하는 폭(칸 좌표) — 14px 네모를 45° 돌린 마름모

    private void LateUpdate()
    {
        if (!Mathf.Approximately(LabelScale(), _fitScale) && levelBadge != null)
        {
            FitBottomRow();
        }
    }

    // 왼쪽 배지 — 글자, 또는 산업 그림만
    private float MeasureLeft(float sizePx, float scale, bool icon)
    {
        ShowIcon(levelIcon, icon ? _levelIcon : null, scale);

        if (icon)
        {
            levelText.text = string.Empty;

            return 1f + IconPx + 1f;
        }

        return MeasureText(levelText, _levelLabel, sizePx, scale, BadgePadX);
    }

    // 오른쪽 적성 배지 — '농사 5', 또는 산업 그림 + '5'
    private float MeasureAptitude(float sizePx, float scale, bool icon)
    {
        ShowIcon(bestAptitudeIcon, icon ? _aptitudeIcon : null, scale);

        return icon
            ? MeasureText(bestAptitudeText, _aptitudeNumber, sizePx, scale, 1f + IconPx + 1f)
            : MeasureText(bestAptitudeText, _aptitudeUseCompact ? _aptitudeCompact : _aptitudeLabel, sizePx, scale, BadgePadX);
    }

    // 글자를 화면 sizePx 크기로 놓고 배지 폭을 화면 px로 돌려준다.
    // ※ TMP의 선호 폭에는 margin이 이미 들어 있다 — 여기에 여백을 또 더하면 배지가 한쪽으로 3px씩 남는다(2026-11-21).
    private static float MeasureText(TMP_Text text, string value, float sizePx, float scale, float leftPadPx)
    {
        text.text             = value;
        text.enableAutoSizing = false;
        text.fontSize         = sizePx / scale;
        text.margin           = new Vector4(leftPadPx / scale, 0f, BadgePadX / scale, 0f);

        return Mathf.Ceil(text.GetPreferredValues(value).x * scale - 0.01f);
    }

    // 배지 안 산업 그림 — 왼쪽 1px · 세로 가운데 · 16px. sprite가 null이면 끈다
    private static void ShowIcon(Image? image, Sprite? sprite, float scale)
    {
        if (image == null)
        {
            return;
        }

        bool on = sprite != null;

        image.gameObject.SetActive(on);
        image.enabled = on;

        if (!on)
        {
            return;
        }

        image.sprite = sprite!;

        var rect = image.rectTransform;

        rect.anchorMin        = new Vector2(0f, 0.5f);
        rect.anchorMax        = new Vector2(0f, 0.5f);
        rect.pivot            = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(1f / scale, 0f);
        rect.sizeDelta        = new Vector2(IconPx / scale, IconPx / scale);
    }

    private static void SetBadgeSize(GameObject badge, float widthPx, float scale)
    {
        var rect = (RectTransform)badge.transform;

        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, widthPx / scale);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,   BadgeHeightPx / scale);
    }

    private const float BadgeHeightPx = 18f; // 화면 px

    // 하단 밴드의 주인을 정한다 — 적성 스트립이 켜져 있거나 장비 칸(보석)이면 문구는 비킨다
    // (SetSubVisible · SetAptitudes · SetStatSockets에서 호출).
    // ※ 셋이 같은 자리라 판정을 한 곳에 둔다 — 셋에 흩어 두면 하나를 더할 때 한 곳이 빠진다.
    private void RefreshSubText()
    {
        subText.gameObject.SetActive(_isSubAllowed && !aptitudeStrip.activeSelf && !enchantGem.gameObject.activeSelf);

        RefreshLabelShade();
    }

    // 아래 글자 띠 — 보조 문구나 레벨 배지가 켜졌을 때만 (RefreshSubText · SetLevelBadge에서 호출)
    private void RefreshLabelShade()
    {
        FitBottomRow();

        if (labelShade == null)
        {
            return;
        }

        bool hasLabel = (subText.gameObject.activeSelf && subText.text.Length > 0) || levelBadge.activeSelf;

        labelShade.SetActive(hasLabel);
    }

    // 적성 5종을 스트립에 그린다. 'null'이면 스트립을 끄고 보조 문구 자리를 돌려준다
    // (인벤토리 격자가 매번 그릴 때 호출 — 캐릭터 탭에서만 값이 온다).
    //
    // ■ 왜 값을 받아 오는가
    // 이 칸은 캐릭터를 모른다 — '배' 마크가 그렇듯 판단과 조회는 격자가 하고 칸은 그리기만 한다.
    // 적성의 주인은 서버이고('PlayerDataModel.GetAptitude'), 칸이 테이블을 직접 읽으면
    // 장비가 적성에 얹히는 날 개체마다 값이 갈라진다.
    //
    // ⚠️ **values의 순서가 곧 산업이다** (농사·채굴·벌목·사냥·발굴). 값 0도 칸을 지우지 않고
    //   'X'로 채운다 — 칸을 없애면 위치가 밀려 남은 값이 다른 산업으로 읽힌다.
    public void SetAptitudes(byte[]? values)
    {
        bool on = values != null;

        aptitudeStrip.SetActive(on);

        // 같은 밴드를 나눠 쓴다 — 스트립이 켜지면 문구는 비켜야 한다.
        RefreshSubText();

        if (!on)
        {
            return;
        }

        for (int i = 0; i < aptitudeValueTexts.Length; i++)
        {
            TMP_Text? text = aptitudeValueTexts[i];

            if (text == null)
            {
                continue; // 배선 누락은 Awake가 이미 경고했다. 여기서 매번 다시 떠들지 않는다
            }

            byte value = i < values!.Length ? values[i] : (byte)0;

            text.text  = AptitudeLabel.GetText(value);
            text.color = AptitudeLabel.GetColor(value);
        }

        ApplyAptitudeIcons();
    }

    // 적성 칸에 산업 그림을 넣는다 (SetAptitudes에서 호출). 그림 저장소가 없으면 칸을 끄고 숫자만 남긴다.
    private void ApplyAptitudeIcons()
    {
        for (int i = 0; i < aptitudeIconImages.Length && i < IndustryLabel.DisplayOrder.Length; i++)
        {
            Image? image = aptitudeIconImages[i];

            if (image == null)
            {
                continue;
            }

            Sprite? icon = VisualCatalog.IndustryIconOf(IndustryLabel.DisplayOrder[i]);

            image.sprite  = icon!;
            image.enabled = icon != null;
        }
    }

    // 장비의 인챈트 보석을 그린다. 'null'이면 보석을 끄고 보조 문구 자리를 돌려준다
    // (인벤토리 격자가 매번 그릴 때 호출 — 장비 탭에서만 값이 온다 · T-095).
    //
    // grades는 칸마다의 등급이다 — 칸 수·등급의 판단은 공급자가 한다('EquipSlotSource'). 보석은 그중 인챈트 등급 하나만 그린다.
    public void SetStatSockets(IReadOnlyList<GlobalRarity>? grades)
    {
        enchantGem.Bind(grades);
        RefreshSubText();
        ApplyTint();
    }

    // 장착 네모를 그린다. 'null'이면 줄을 끈다 (인벤토리 격자가 매번 그릴 때 호출 — 캐릭터 탭에서만 값이 온다, T-104).
    //
    // grades는 'EquipLabel.WornSlots' 순서의 등급이고 'None'은 빈 칸이다. 읽는 것은 공급자다('CharacterSlotSource')
    // — 이 칸은 캐릭터를 모른다('SetAptitudes'와 같은 이유).
    public void SetEquipPips(IReadOnlyList<GlobalRarity>? grades)
    {
        equipPips.Bind(grades);

        ApplyTint();
    }

    // 레벨 배지를 그린다. 'null'이면 배지를 끈다 (인벤토리 격자가 매번 그릴 때 호출 — 캐릭터 탭에서만 값이 온다).
    // 문구('LV.19' · 'LV.MAX')는 격자가 짓는다 — 이 칸은 만렙이 몇인지 모른다.
    public void SetLevelBadge(string? label, Sprite? icon = null)
    {
        bool on = label != null;

        levelBadge.SetActive(on);
        RefreshLabelShade();

        if (!on)
        {
            return;
        }

        _levelLabel = label!;
        _levelIcon  = icon;

        FitBottomRow();
    }

    // 크기 등급 배지를 그린다('소' · '중' · '대'). 'null'이면 끈다 (Bind에서 호출 — 캐릭터 칸만 'SlotData.SizeBadge'가 있다).
    private void SetSizeBadge(string? label)
    {
        if (sizeBadge == null)
        {
            return;
        }

        sizeBadge.SetActive(label != null);

        if (label != null && sizeText != null)
        {
            sizeText.text = label;
        }
    }

    // 종족 배지를 그린다('인' · '마' · '언' · '골'). 'null'이면 끈다 (Bind에서 호출 — 캐릭터 칸만 'SlotData.RaceBadge'가 있다).
    private void SetRaceBadge(string? label)
    {
        if (raceBadge == null)
        {
            return;
        }

        raceBadge.SetActive(label != null);

        if (label != null && raceText != null)
        {
            raceText.text = label;
        }
    }

    // 경험치 진행(0~1)을 세로 게이지에 그린다. 'null'이면 게이지를 끈다
    // (인벤토리 격자가 매번 그릴 때 호출 — 캐릭터 탭에서만 값이 온다).
    //
    // 적성 스트립과 같은 이유로 값을 받아 온다 — 이 칸은 캐릭터를 모르고,
    // 진행률 계산(레벨 곡선 조회)은 'PlayerDataModel.GetExpProgress'가 한다.
    public void SetExpGauge(float? progress)
    {
        bool on = progress.HasValue;

        expGauge.gameObject.SetActive(on);

        if (!on)
        {
            return;
        }

        expGauge.SetValueWithoutNotify(progress!.Value);
    }

    // 응축 ★을 그린다 — 최고 ★ 수만큼 자리를 두고 아래부터 ★ 수만큼 금색, 나머지는 빈 ★. null이면 줄을 끈다
    // (인벤토리 격자가 매번 그릴 때 호출 — 캐릭터 탭에서만 값이 있다. ★0이면 빈 ★만).
    // ※ 색은 여기서 칠한다 — 'UIThemeColor'는 실행 중에 칠하지 않는다(상태색은 그리는 쪽이 칠한다).
    public void SetStars(int? star)
    {
        starRow.SetActive(star != null);

        if (star == null)
        {
            return;
        }

        var filled = UIThemePalette.Of(UIThemeRole.Highlight);

        for (int i = 0; i < starImages.Length; i++)
        {
            starImages[i].gameObject.SetActive(i < MaxStarImages);
            starImages[i].color = i < star ? filled : StarEmptyColor;
        }
    }

    // 주의 테두리를 켜고 끈다 (인벤토리 격자가 매번 그릴 때 호출 — 공급자의 'NeedsAttention').
    // 이미 같은 상태면 아무것도 하지 않는다 — 다시 그릴 때마다 깜빡임이 처음부터 시작되면 튀어 보인다.
    public void SetAttention(bool on)
    {
        if (attentionFrame == null)
        {
            return;
        }

        if (on == (_attentionLoop != null))
        {
            return;
        }

        _attentionLoop?.Kill();
        _attentionLoop = null;

        attentionFrame.gameObject.SetActive(on);

        if (attentionBadge != null)
        {
            attentionBadge.SetActive(on);
        }

        if (!on)
        {
            return;
        }

        attentionFrame.alpha = 1f;
        _attentionLoop = attentionFrame.DOFade(0.25f, 0.7f)
                                       .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo)
                                       .SetLink(gameObject, LinkBehaviour.PauseOnDisablePlayOnEnable);
    }

    // 응축 창에서 이 칸이 무엇인가를 그린다 (인벤토리 격자가 매번 그릴 때 호출 — 응축 창이 닫혀 있으면 늘 'None').
    public void SetCondenseMark(SlotCondenseMark mark)
    {
        condenseTargetMark.SetActive(mark == SlotCondenseMark.Target);
        condensePickMark.SetActive(mark == SlotCondenseMark.Material);

        bool excluded = mark == SlotCondenseMark.Excluded;

        if (_isCondenseExcluded == excluded)
        {
            return;
        }

        _isCondenseExcluded = excluded;

        ApplyTint();
    }

    // 판매 목록에 담겼음을 표시한다 (인벤토리 격자가 매번 그릴 때 호출).
    //
    // 'SetSubVisible'과 달리 한 번 정하고 끝나는 스위치가 아니다 — 담기·빼기로 계속 바뀐다.
    // 가챠 결과 팝업은 이걸 부르지 않으므로 거기서는 늘 꺼져 있다.
    public void SetSellMark(bool on)
    {
        sellMark.SetActive(on);
    }

    // 이 칸이 지금 쓰이고 있음을 표시한다 (인벤토리 격자가 매번 그릴 때 호출).
    // 캐릭터는 작업슬롯에서 일하는 중, 장비는 캐릭터가 끼고 있는 중이다 — 무엇인지는 격자가 정한다.
    //
    // 'SetSellMark'와 같은 성격이다 — 배치·해제, 장착·해제로 계속 바뀐다.
    // 가챠 결과 팝업은 이걸 부르지 않으므로 거기서는 늘 꺼져 있다.
    public void SetAssignMark(bool on)
    {
        assignMark.SetActive(on);
    }

    // 잠긴 개체임을 표시한다 (인벤토리 격자가 매번 그릴 때 호출 — 공급자의 'IsLocked'). 가챠 결과 팝업은 부르지 않는다.
    public void SetLockMark(bool on)
    {
        lockMark.SetActive(on);
    }

    // 이 칸을 어둡게 한다 — 지금 인벤토리 밖에 나가 있다는 뜻 (인벤토리 격자가 매번 그릴 때 호출).
    //
    // '배' 마크와 **짝으로만 쓴다.** 딤만 두면 "왜 어두운가"를 알 수 없고,
    // 마크만 두면 칸이 200개일 때 작은 배지가 눈에 안 띈다.
    // ※ 끄고 켜기만 하면 되므로 마크와 합치지 않았다 — 가챠 결과 팝업은 둘 다 부르지 않는다.
    public void SetDimmed(bool on)
    {
        if (_isDimmed == on)
        {
            return;
        }

        _isDimmed = on;

        ApplyTint();
    }

    // 이 칸을 흑백으로 그린다 — 인벤토리 찾기 조건에 안 맞는다는 뜻 (인벤토리 격자가 매번 그릴 때 호출, T-069).
    //
    // 칸은 그대로 두고 색만 뺀다 — 빼 버리면 인벤토리가 비어 보인다('InventorySlotSource' 주석).
    // ⚠️ 색 곱셈이라 **등급 바탕·단색 아이콘까지만** 흑백이 된다. 아이콘 스프라이트가 들어오면
    //    그 색은 곱셈으로 빠지지 않는다 — 그때는 흑백 머티리얼로 바꾼다(🎨).
    public void SetFilteredOut(bool on)
    {
        if (_isFilteredOut == on)
        {
            return;
        }

        _isFilteredOut = on;

        ApplyTint();
    }

    // 흑백으로 그리나 — 찾기 제외 또는 응축 재료로 못 씀. 둘은 같은 모양이다.
    private bool IsGray => _isFilteredOut || _isCondenseExcluded;

    // 보관해 둔 등급색·아이콘 색에 딤·흑백을 반영한다 (Bind · SetDimmed · SetFilteredOut · SetCondenseMark · Clear에서 호출).
    private void ApplyTint()
    {
        rarityImage.color = Tint(_rarityColor);
        itemImage.color   = Tint(_itemBaseColor);

        enchantGem.SetTint(_isDimmed, IsGray);

        equipPips.SetTint(_isDimmed, IsGray);

        float textAlpha = IsGray ? FilteredOutTextAlpha : 1f;

        nameText.alpha = _nameBaseAlpha * textAlpha;
        subText.alpha  = _subBaseAlpha  * textAlpha;

        ApplySpecialFx();
    }

    // Special 무지개 — 흐리게 그리는 칸(딤 · 흑백)에서는 끈다. 도감의 꺼진·미장착 칸이 무지개로 돌면 켜진 칸과 구분되지 않는다
    // ※ 처음 켜야 할 때만 붙인다 — 칸 대부분은 Special이 아니다
    private void ApplySpecialFx()
    {
        bool on = _isSpecial && !_isDimmed && !IsGray;

        if (_specialFx == null)
        {
            if (!on)
            {
                return;
            }

            _specialFx = gameObject.AddComponent<SpecialSlotFx>();
        }

        _specialFx.SetOn(on, rarityImage.transform, itemImage.transform);
    }

    // 원래 색에 이 칸의 흑백·딤을 입힌다 (ApplyTint에서 호출).
    private Color Tint(Color source) => TintColor(source, _isDimmed, IsGray);

    // 원래 색에 흑백(찾기 제외) → 딤(나가 있음)을 차례로 입힌다. 알파는 건드리지 않는다.
    // ※ 칸 안에 끼운 다른 View('EquipPipsView')도 이 규칙 하나로 어두워진다 — 따로 두면 네모만 떠 보인다.
    public static Color TintColor(Color source, bool dimmed, bool filteredOut)
    {
        Color color = source;

        if (filteredOut)
        {
            float gray = (color.r * 0.299f + color.g * 0.587f + color.b * 0.114f) * FilteredOutTint;

            // 순회색 대신 바랜 갈색(세피아)으로 — 양피지 화면에서 회색 칸만 떠 보이지 않게
            color = new Color(gray, gray * 0.9f, gray * 0.74f, color.a);
        }

        float dim = dimmed ? AwayTint : 1f;

        return new Color(color.r * dim, color.g * dim, color.b * dim, color.a);
    }

    // 칸을 비운다. 오브젝트는 살려 두고 재사용 풀로 되돌린다.
    // ※ 등급색과 마크도 되돌린다 — 안 그러면 다음에 이 칸을 쓸 때 이전 칸의 흔적이 남는다.
    public void Clear()
    {
        Initialize();

        Key            = 0;
        _rarityColor   = RarityPalette.Unknown;
        _isSpecial     = false;
        _isDimmed      = false;
        _isFilteredOut = false;
        _isCondenseExcluded = false;
        nameText.text  = "";
        subText.text   = "";

        SetIcon(null);
        ApplyTint();

        SetAptitudes(null); // 스트립을 끄고 보조 문구 자리를 원래대로 돌려준다
        SetStatSockets(null);
        SetEquipPips(null);
        SetExpGauge(null);
        SetLevelBadge(null);
        sellMark.SetActive(false);
        assignMark.SetActive(false);
        lockMark.SetActive(false);
        SetStars(null);
        SetBestAptitude(null, 0);
        condenseTargetMark.SetActive(false);
        condensePickMark.SetActive(false);
        SetAttention(false);
    }
}

// 응축 창이 열린 동안 칸 하나가 무엇인가 ('SlotView.SetCondenseMark'). 뜻은 인벤토리 격자가 정한다.
public enum SlotCondenseMark
{
    // 응축 창이 닫혀 있다 — 아무것도 그리지 않는다
    None,

    // ★을 올릴 대상 — 파랑 테두리
    Target,

    // 재료로 고른 칸 — 노랑 테두리 + 체크
    Material,

    // 고를 수 있지만 아직 안 고른 칸 — 평소 모습 그대로
    Candidate,

    // 재료로 못 쓴다(다른 캐릭터 · 배치·착용 중) — 흑백
    Excluded,
}
