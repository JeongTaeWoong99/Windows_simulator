using UnityEngine;

// 연출이 쓰는 이펙트 그림의 이름표 — 어떤 연출이 어떤 그림 파일을 쓰는지 한 곳에 모은다.
// 그림은 그림 저장소 'Assets/Art/fx/<연출 키>/<이름>.png'에 있고 목록('VisualCatalog.FxOf')으로 찾는다.
// 도트 그림이다 — 흰색·회색 명암 + 투명도만 담고, 색은 'Image.color'로 곱한다(등급색 등). 등급마다 그림을 따로 두지 않는다.
// ※ 예외 — 색이 그림에 들어 있는 둘: 'SpecialRainbow' · 'CoinBody'.
//
// ■ 그림을 바꾸려면
//   같은 파일 이름으로 덮는다 — 코드는 고치지 않는다. 새 부위를 더하면 여기에 이름을 하나 늘린다.
//   연출 이펙트는 'Art/_source/fx/claude-fx/make_fx.py'가 굽는다(모양을 다듬으려면 그 스크립트를 고쳐 다시 굽는다).
//
// ■ 그림이 없으면 그 효과만 빠진다
//   코드가 키로 고르는 그림은 목록으로 찾는다(UI 틀처럼 씬에 구운 것은 예외 — 'Art 규칙.md').
//   목록이 없거나(그림 저장소 없음) 그 그림이 빠졌으면 null — 쓰는 쪽은 그 Image를 켜지 않는다(빈 Image는 흰 네모로 그려진다).
//   ※ 찾을 때마다 목록을 본다(캐시하지 않는다) — 목록의 사전 조회라 가볍고, 플레이 중 그림을 바꿔도 다음 연출부터 따라온다.
public static class FxSprites
{
    // ── reveal — 가챠·상자·우편 결과 하나씩 공개 ('RewardRevealFx' · 'RewardBurstFx') ──

    // 가운데가 밝고 가장자리로 사라지는 둥근 번짐 — 칸 뒤 빛 · 폭발 번짐
    public static Sprite? RevealGlow    => VisualCatalog.FxOf("reveal_glow");
    // 가운데에서 뻗는 광선 12줄 — 폭발할 때 돌면서 퍼진다
    public static Sprite? RevealRays    => VisualCatalog.FxOf("reveal_rays");
    // 네 갈래 별 조각 — 폭발 때 흩어지는 '파티클' 한 알
    public static Sprite? RevealSparkle => VisualCatalog.FxOf("reveal_sparkle");
    // 가운데가 밝은 세로 띠 — 칸 안을 사선으로 훑는 빛 줄
    public static Sprite? RevealShine   => VisualCatalog.FxOf("reveal_shine");
    // 각도에 따라 밝기가 도는 원뿔 — 테두리 띠 마스크 안에서 돌려 테두리를 따라 빛이 흐르게 한다
    public static Sprite? RevealConic   => VisualCatalog.FxOf("reveal_conic");
    // 네모 테두리 띠 — 'Mask' 모양으로만 쓴다. ⚠️ 9-slice 경계(Border)를 띠 바로 안쪽으로 둬야 띠가 늘어나지 않는다
    public static Sprite? RevealFrame   => VisualCatalog.FxOf("reveal_frame");

    // ── gain — 아이템 획득 아이콘 뒤 등급 빛 ('ItemGainFx') ──

    // 번짐 — 공개 연출 것보다 속이 진하다(작은 칸에서도 보이게). 섬광도 이것을 흰색으로 쓴다
    public static Sprite? GainGlow    => VisualCatalog.FxOf("gain_glow");
    // 광선 — 희귀↑
    public static Sprite? GainRays    => VisualCatalog.FxOf("gain_rays");
    // 별 조각 · 반짝이 — 전설·신화
    public static Sprite? GainSparkle => VisualCatalog.FxOf("gain_sparkle");
    // 세로 빛 기둥 (1:2 그림) — 전설·신화 'Pillar'
    public static Sprite? GainPillar  => VisualCatalog.FxOf("gain_pillar");
    // 얇은 고리 — 전설·신화 'DoubleRays'
    public static Sprite? GainRing    => VisualCatalog.FxOf("gain_ring");

    // ── bagfull — 가방이 가득 차 받지 못했다 ('ItemGainFx' 가방 가득 모양) ──

    // 자루 — 오른쪽 아래가 X 자리만큼 비어 있다(겹쳐도 X가 읽히게)
    public static Sprite? BagFullBag   => VisualCatalog.FxOf("bagfull_bag");
    // X — 자루 오른쪽 아래에 빨강으로 겹친다
    public static Sprite? BagFullCross => VisualCatalog.FxOf("bagfull_cross");

    // ── levelup — 캐릭터 레벨업 ('LevelUpFx' · 'SlotGainShine' 레벨업 모양) ──

    // 위로 솟는 겹화살표 — 위 꺾쇠가 진하고 아래가 옅다
    public static Sprite? LevelUpArrow => VisualCatalog.FxOf("levelup_arrow");

    // ── unlock — 작업슬롯 해금 ('SlotUnlockFx') ──

    // 자물쇠 몸통 — 열쇠 구멍이 뚫려 있다
    public static Sprite? UnlockBody    => VisualCatalog.FxOf("unlock_body");
    // 자물쇠 고리 — 몸통과 같은 캔버스·같은 자리. 왼쪽 다리 밑동을 축으로 들린다('SlotUnlockFx.ShacklePivot')
    public static Sprite? UnlockShackle => VisualCatalog.FxOf("unlock_shackle");

    // ── rarity — 칸 등급 바탕 ('RaritySkin' — 칸 · 아이콘 · 작업슬롯 · 위젯 · 배치 줄) ──

    // 밝은 테두리 + 어두운 속(가운데만 은은히) — 등급색을 곱하면 등급색 테두리 · 어두운 등급색 속.
    // ⚠️ 9-slice 경계(Border 8)는 임포트가 넣는다('ArtImportPostprocessor.UiBorders') — 'Image.Type.Sliced'로 늘린다
    public static Sprite? RarityBackground => VisualCatalog.FxOf("rarity_bg");

    // ── special — Special 칸 ('SpecialSlotFx') · 테두리 띠는 'RevealFrame' · 빛줄기는 'RevealShine' · 반짝임은 'RevealSparkle'을 빌린다 ──

    // 무지개 원뿔 — ⚠️ 흰색 규칙의 예외. Special 한 등급만 쓰는 고정색이라 색이 그림에 들어 있다(흰색을 곱한다)
    public static Sprite? SpecialRainbow => VisualCatalog.FxOf("special_rainbow");
    // 가로 무지개 띠 — 툴팁의 Special 등급 줄 바탕('TooltipRowView.BindSprite'). ⚠️ 흰색 규칙의 예외 — 색이 그림에 들어 있다
    public static Sprite? SpecialStrip   => VisualCatalog.FxOf("special_strip");

    // ── coin — 골드 그림 하나 ('CoinFlyPresenter' · 'StatePresenter' · 'ItemIconContent.ForGold' · 'GachaResultPresenter') ──

    // 동전 — ⚠️ 흰색 규칙의 예외. 금색이 그림에 들어 있다(색을 입히지 않는다). 골드를 그리는 곳은 전부 이 그림이다
    public static Sprite? CoinBody  => VisualCatalog.FxOf("coin_body");
    // 네 갈래 반짝 — 동전이 골드 아이콘에 닿을 때
    public static Sprite? CoinSpark => VisualCatalog.FxOf("coin_spark");

    // ── ui — UI 틀 9-slice ('UiSkin') · 코드로 그린다('Art/_source/ui/claude-ui/make_ui.py') ──
    //   바탕 = 흰 판(깎은 모서리) — Image 색이 그대로 입혀진다 · 장식(_trim) = 색이 든 덧그림(외곽선·무늬 띠·구리 테) — 색을 곱하지 않는다

    // 영역 상자(창·구획) — 기본 'Background' 자리 중 바탕 역할(PanelBg·PanelSub). 장식은 무늬 띠라 Tiled로 깐다
    public static Sprite? UiPanel      => VisualCatalog.FxOf("ui_panel");
    public static Sprite? UiPanelTrim  => VisualCatalog.FxOf("ui_panel_trim");
    // 누르는 것(버튼·토글·드롭다운) — 기본 'UISprite' 자리
    public static Sprite? UiButton     => VisualCatalog.FxOf("ui_button");
    public static Sprite? UiButtonTrim => VisualCatalog.FxOf("ui_button_trim");
    // 입력칸 — 기본 'InputFieldBackground' 자리
    public static Sprite? UiInput      => VisualCatalog.FxOf("ui_input");
    public static Sprite? UiInputTrim  => VisualCatalog.FxOf("ui_input_trim");
    // 창 제목 띠(진홍 + 구리 테) — 'Background' 자리 중 Header 역할
    public static Sprite? UiHeader     => VisualCatalog.FxOf("ui_header");
    public static Sprite? UiHeaderTrim => VisualCatalog.FxOf("ui_header_trim");
    // 종이 결(옅은 점박이 · 투명 바탕) — 창 바탕 위에 Tiled로 깐다 (양피지 · 2026-11-14). 없으면 깔지 않는다
    public static Sprite? UiPaper      => VisualCatalog.FxOf("ui_paper");

    // 작업슬롯 칸 — 빈 칸(파인 돌 + 구리 꺾쇠) · 잠긴 칸(쇠판 빗금, Tiled) · 가운데 표시 아이콘 ('WorkSlotFrameView')
    public static Sprite? UiSlotEmpty  => VisualCatalog.FxOf("ui_slot_empty");
    public static Sprite? UiSlotLocked => VisualCatalog.FxOf("ui_slot_locked");
    public static Sprite? UiIconPlus   => VisualCatalog.FxOf("ui_icon_plus");
    public static Sprite? UiIconLock   => VisualCatalog.FxOf("ui_icon_lock");

    // ── appraise — 유물 감정 무대 ('RelicAppraiseFx') ──

    // 금 세 갈래 — 같은 캔버스 · 유물 칸 위에 겹친다. 'fillAmount'로 자란다(1 위→아래 · 2 오른쪽→왼쪽 · 3 왼쪽→오른쪽)
    public static Sprite? AppraiseCrack1 => VisualCatalog.FxOf("appraise_crack_1");
    public static Sprite? AppraiseCrack2 => VisualCatalog.FxOf("appraise_crack_2");
    public static Sprite? AppraiseCrack3 => VisualCatalog.FxOf("appraise_crack_3");
    // 유물 파편 — 흙빛을 입혀 돌리며 흩뿌린다
    public static Sprite? AppraiseShard  => VisualCatalog.FxOf("appraise_shard");
    // 번쩍 · 보상 뒤 후광 — 무대 크기에 맞춘 160px 번짐(공개용 'reveal_glow' 48px는 크게 늘리면 계단이 진다)
    public static Sprite? AppraiseBurst  => VisualCatalog.FxOf("appraise_burst");
    // 보상 뒤에서 도는 광선 16줄(긴 줄 · 짧은 줄 번갈아)
    public static Sprite? AppraiseRays   => VisualCatalog.FxOf("appraise_rays");
    // 번쩍과 함께 퍼지는 충격파 고리
    public static Sprite? AppraiseRing   => VisualCatalog.FxOf("appraise_ring");

    // ── raid — 레이드 전투 ('RaidBattleStage') · 'Art/_source/fx/pixelfx~'의 'slot/raid-heal' ──

    // 물약 회복 18장 — ⚠️ 흰색 규칙의 예외. 초록이 그림에 들어 있다. 캔버스 가운데가 몸 가운데다.
    // 부를 때마다 목록에서 모아 배열을 만든다 — 쓰는 쪽이 한 번 받아 들고 있는다
    public static Sprite[] RaidHealFrames => VisualCatalog.FxFramesOf("raid_heal_");
}
