# UI 배치 현황

> 최종 업데이트: 2026-12-13 (상자 개봉 결과만 8열) · 2026-12-13 (`#Raid Canvas` · 루트 `Raid (MODEL)` 추가 — T-218) · 2026-11-21 (**판매 목록 → 오버레이 판매 창** `Sell Cart Presenter` — 칸 목록 · 일괄 담기 줄 · [닫기] · 도구 줄은 [일괄 판매] 하나) · 2026-11-21 (인벤토리 도구 줄 — 찾기 줄이 위 · 정렬·판매 줄이 아래 · 아티팩트 상세에 [도감에 장착]) · 2026-11-16 (자동 사용 칸 — 이름 뒤 ×보유 · 오른쪽 ON/OFF 알약 · 클릭 켜고 끄기 — 이슈 #123) · 2026-11-14 (작업슬롯 칸 무대 왼쪽 위 `Buff Chips` · 오버레이 `Item Use Presenter` — T-194) · 2026-11-03 (작업슬롯 줄 종족 표시 · 칸 종족 배지 · T-054) · 2026-11-01 (#Outpost Canvas · 인벤토리 특성 탭 제거 · T-182) · 2026-10-27 (탭 순서 상점 · 뽑기 · 창고 — `GuildTab` 값도 이 순서 · T-182) · 2026-10-27 (거점 열 → 길드 열 · `Hub` → `Guild` 개명 — 거점은 지도 화면 이름으로 간다 · T-182) · 2026-10-26 (거점 열 상점 탭 `Shop Presenter` · 뽑기 화면 캐릭터 카드 삭제 — T-184) · 2026-10-25 (`#Artifact Canvas` — 경매장 다음 형제 · 메인 메뉴 [아티팩트] 버튼 — T-151) · 2026-10-18 (우편 줄 버튼 폭 고정 · 경매 정렬 드롭다운 목록 줄 높이 가변) · 2026-10-16 (창고 상자 표시 `Warehouse Mark` — `ItemIconView`·`CharacterStateRowView` 프리팹 · 응축 창 상반신 왼쪽 아래 · T-163) · 2026-10-15 (인벤토리 도구 줄 — 상자·큐브 제외 토글 → `[제외 ▾]` 드롭다운) · 2026-10-15 (`SlotView` 프리팹 `Lock Mark` — 오른쪽 위 자물쇠 16px · T-137) · 2026-10-15 (경매장 Esc 닫기 삭제) · 2026-10-15 (인벤토리 찾기 칸 `Suggest View` · 시세 그래프 막대 14개 + `Avg Line` 맨 위 · 점 삭제) · 2026-10-14 (경매장 표 쪽 넘김 `Pager View` · 검색 후보 `Suggest View` · 줄 높이 62 · 차단막 검정 0.75 / 로그인 1) · 2026-10-14 (경매장 목업대로 재배치 — 공용 검색창 · 검색·시세·판매·완료 탭 · 판매 등록 모달 — T-147 2단계) · 2026-10-14 (거래 열 → 거점 열 `@Hub Column` · 경매장을 `!Overlay Canvas` 첫째 자식 `#Auction Canvas`로 · 하단 메뉴 [거점]·[경매장] — T-147) · 2026-10-13 (낚시 → 발굴 — T-148) · 2026-10-11 (작업슬롯 칸 A안 — 머리 줄 칩 · 무대 위 이름·초록 진행 막대 · 아래 줄 남은 시간 + 장비 · 번호 #1부터 · 위젯 막대는 칸 바닥·좌우에 붙인다) · 2026-10-10 (장비 칸 능력치 칸 네모 → `Enchant Gem` 하나) · 2026-10-10 (뽑기 화면 풀마다 카드 — T-143) · 2026-10-10 (`!Overlay Canvas` 개명 · 오버레이 순서 — T-141) · 2026-10-10 (루트 두 축 `!Horizontal Columns` · `!Overlay Canvas` · 로그인을 오버레이 Presenter로 — T-140 · 가운데 캔버스 `Body Panel`·도구 줄 `Tool Panel` — T-139) · 2026-10-09 (판매 목록은 담긴 것이 있을 때만 · 합계 줄 `Clear Button`) · 2026-10-09 (응축 창 — 판매 목록 자리 · 캐릭터 칸 `Star Row`·응축 표시 둘 — T-130) · 2026-10-08 (위젯 `Character Image`에 `WidgetHeadMotion` · 획득 연출이 땅과 함께 흐른다) · 2026-10-08 (아이템 획득 연출 — 작업슬롯 칸·위젯 칸 루트의 `ItemGainEffectView`) · 2026-10-08 (툴팁 — 작업슬롯 칸 장비 줄 · 슬롯 설정 장비 칸 · T-103) · 2026-10-07 (장착 네모 — 캐릭터 칸 LV 배지 줄 · 게이지·적성 띠·네모 벽에서 4px · 작업슬롯 칸 장비 아이콘 4칸 · 슬롯 설정 장비 칸 아이콘 · T-104) · 2026-10-03 (큐브 창 — 판매 목록 자리를 빌려 쓴다 · T-095) · 2026-10-03 (장비·캐릭터 검색 줄 2단 · 등록 안내문 60·힌트 66 · 옛 캐릭터 준비 중 자리 삭제 — T-096) · 2026-10-03 (특성 화면 — 산업 이름 열 · 머리 줄 · 눈금 · 비교 상자 · 조건 줄 · [레벨 올리기] — T-116) · 2026-10-01 (우편함 탭 줄 · 목록 줄 4종 아이콘 칸 · 정렬 버튼 130 · 드롭다운 라벨 화살표 여백 — T-096 · T-103) · 2026-09-30 (경매장 탭 구매·등록·내 매물 3개 · 구매 안 축 줄 · 정렬 버튼 · 판매자 줄 — T-096) · 2026-09-30 (경매장 탭 화면 4개 — T-096) · 2026-09-30 (창고/Storage → 인벤토리/Inventory 개명 · 거래 열 탭 3개 — T-101) · 2026-09-29 (장비 칸 능력치 칸 줄 — T-095) · 2026-09-29 (인벤토리 도구 줄 두 줄 · 찾기 — T-073 · T-069) · 2026-09-29 (특성 정보 영역 · 노드 선택 테두리 — T-079) · 2026-09-26 (우편함 화면 · 상태바 우편 버튼 — T-083) · 2026-09-26 (인벤토리 칸 툴팁 — T-050) · 2026-09-25 (툴팁 — 산업 레벨 정보를 펼침 패널에서 툴팁으로 · T-088) · 2026-09-24 (장비 장착 UI — T-074 · Body Scroll Panel로 스크롤 통합 — T-078) · 대상: `Assets/Scenes/Original/`

**지금 씬에 무엇이 어떻게 놓여 있는가**의 스냅샷이다.
규칙이 아니라 **현황**이라, 씬을 고치면 여기도 함께 갱신한다.

> ⚠️ **씬을 고치면 이 문서를 갱신한다.** 안 하면 다음 사람이 없는 오브젝트를 찾는다.

**규칙(이름·배치·폴더·함정)은 [`UI 규칙.md`](<UI 규칙.md>)에 있다** — 이 문서에는 두지 않는다.

| 무엇을 알고 싶나 | 절 |
|---|---|
| 씬에 어떤 캔버스·Presenter가 있나 | 1. 오브젝트 트리 |
| 메인 화면 넷이 어떻게 갈리나 | 2. 메인 화면 전환 흐름 |
| 작업슬롯 화면은 어떻게 이어지나 | 3. 작업슬롯 화면 흐름 |
| 아직 안 끝난 것 · 임시로 둔 것 | 4. 알려진 임시 상태 |

---

## 1. 오브젝트 트리 (2026-08-26)
**캔버스 = `(MAIN VIEW)`, 그 자식 = `Xxx Presenter (↓ …)`** 가 예외 없이 지켜진다.
`Panel`이라는 이름은 **Presenter 안쪽에서 서브 뷰를 줄 세우는 상자**에만 남아 있다.

> Root Canvas 바로 아래는 **두 축** — `!Horizontal Columns`(늘 떠 있는 3열) → `!Overlay Canvas`(그 위에 겹쳐 뜨는 것 전부)다(2026-10-10 · T-140).
> 형제 순서가 깔리는 순서와 같다 — 오버레이가 마지막 형제이고 Sorting Order도 100으로 열(0)보다 크다.
> 오버레이 **안쪽**은 형제 순서가 곧 앞뒤다(아래 주석).

```
Root Canvas
├─ !Horizontal Columns                            WidgetPositionLayout ← 항상 켜져 있어야 한다
│  ├─ @Inventory Column                              -(Layout) · 캔버스 · -(Layout) 세 칸
│  │  ├─ -(Layout)                                 위 스페이서            pref 43/87 ← 계산됨
│  │  ├─ #Inventory Canvas (MAIN VIEW)              InventoryCanvasView   pref 950 · flexH 0
│  │  │  └─ Body Panel                     VerticalLayoutGroup(5·5) — 레이아웃 경계 (T-139)
│  │  │     ├─ Title                              (정적 요소 — 표기 없음)
│  │  │     ├─ Tab Presenter (↓ SUB VIEW)         InventoryTabPresenter   자원·캐릭터·장비 순
│  │  │     ├─ Tool Presenter (↓ SUB VIEW)        InventoryToolPresenter  pref 75 — 두 줄 (VerticalLayoutGroup)
│  │  │     │  └─ Tool Panel                  VerticalLayoutGroup — 레이아웃 경계 (T-139)
│  │  │     │     ├─ Find Row                     30 — 이름 검색(flex — 안에 `Suggest View` 꺼짐 · 후보 8줄) · 분류 · 등급 · [초기화]
│  │  │     │     └─ Sort Sell Row                30 — 정렬 화살표 · 정렬 기준 · [합치기] · -(Layout)(flex) · [제외 ▾](`CheckDropdownView` · 목록 `List`에 Canvas) · 일괄 등급 · [판매 등록]
│  │  │     ├─ Grid Presenter (↓ SUB VIEW)        InventoryGridPresenter  자원·캐릭터·장비를 이 격자 하나가 그린다
│  │  │     │  ├─ Empty Notice > Empty Text (TMP)   찾기 결과 0건일 때만 · 격자 가운데 440x70 · Overlay 바탕
│  │  │     │  └─ Content > Slot (1..200)         빈 프레임. 그 안에 런타임 생성:
│  │  │     │     └─ SlotView 프리팹     Sell Mark(자원 탭) · Assign Mark(캐릭터 탭)
│  │  │     │        ├─ Equip Pips                캐릭터 탭 전용 — EquipPipsView 프리팹(53x11, 네모 11px · 14 간격). LV 배지와 같은 줄(y 27) ·
│  │  │     │        │                               오른쪽 끝 x 96(-4) = 적성 띠 오른쪽 끝 (T-104)
│  │  │     │        │                               ⚠️ 벽 여백 4px로 맞춘다 — Exp Gauge x 4 · Aptitude Strip 좌우 3(칸 안쪽 1 → 4~96) · Level Badge x 16 폭 26
│  │  │     │        │                               (배지 폭을 줄여 네모와 1px 띄웠다 — LV.MAX는 글자가 자동으로 줄어든다)
│  │  │     │        ├─ Star Row                  캐릭터 탭 전용 — 응축 ★ 그림 4개(10px · 간격 1 · star.png). 이름 아래 왼쪽 (x 17 = 배지와 같은 x · y -21).
│  │  │     │        │                               얻은 ★만 켠다 · ★0이면 줄째 꺼짐 (T-130)
│  │  │     │        ├─ Aptitude Strip            캐릭터 탭 전용 5칸. 보조 문구와 같은 밴드를 나눠 쓴다
│  │  │     │        ├─ Enchant Gem               장비 탭 전용 — 인챈트 보석 하나(14px · 45° · 레이아웃 무시). 오른쪽 아래 · 색 = 인챈트 등급, 전이면 빈 보석 (A안)
│  │  │     │        ├─ Condense Target Mark      응축 창 대상 — 4변 3px (Accent). 평소 꺼짐 (T-130)
│  │  │     │        ├─ Condense Pick Mark        응축 재료 — Cover(Highlight 18%) · 4변 3px · Check Badge 30(checkmark 20). 평소 꺼짐
│  │  │     │        ├─ Lock Mark                 잠긴 캐릭터·장비 — 오른쪽 위 자물쇠 16px. 평소 꺼짐 (T-137)
│  │  │     │        └─ Sell Mark · Assign Mark   맨 뒤로 옮겼다 — 체크 덮개 위에 '배' 마크가 보이게
│  │  │     │  ※ 판매 목록(Sell Cart Presenter)은 2026-11-21 `!Overlay Canvas`의 가운데 팝업으로 옮겼다 — 아래 오버레이 절
│  │  │     ├─ Equip Enchant Presenter (↓ SUB VIEW)  EquipEnchantPresenter   큐브 창 — 판매 목록과 **같은 자리**(flexH 1). 평소 꺼짐 (T-095)
│  │  │     │                                        장비 칸 좌클릭이 연다 · 열리면 판매 목록이 비워지며 물러난다 · 닫기·탭 전환·우클릭이면 닫힌다
│  │  │     │  ├─ Enchant Info Panel              Overlay 바탕 · 여백 14/14/12/12 · 간격 8 (특성 정보 영역을 복제)
│  │  │     │  │  ├─ Header Row                   48 — Item Icon(ItemIconView 48) · Header Texts(이름 22 등급색 · 정보 14) · Close Button 72 [닫기]
│  │  │     │  │  ├─ Enchant Stats > Compare Row  96 — Before Box ▶ After Box(파랑). 쓰기 전에는 Before(현재)만 · 칸 목록 17 등급색
│  │  │     │  │  ├─ Spacer                       flexH 1
│  │  │     │  │  ├─ Rule Text (TMP)              36 · 14 — 이번에 쓰면 무엇이 되나 한 줄 · TooltipTrigger(규칙·확률 표)
│  │  │     │  │  └─ Cube Row                     56 — Cube View (1)(2) (EnchantCubeView · 특성 칸 프리팹을 풀어 만듦 · 고르면 노랑 테두리 · 툴팁)
│  │  │     │  └─ Confirm Button                  50 — [큐브 사용 (인챈트 큐브 1개)] · 착용 중이면 [해제하고 사용] · 쓴 뒤 [한 번 더]
│  │  │     ├─ Character Condense Presenter (↓ SUB VIEW)  CharacterCondensePresenter  응축 창 — 판매 목록과 **같은 자리**(큐브 창 복제). 평소 꺼짐 (T-130)
│  │  │     │                                        캐릭터 칸 좌클릭이 연다 · 열린 동안 격자 좌클릭 = 재료 고르기 · 닫기·탭 전환·우클릭이면 닫힌다
│  │  │     │  ├─ Condense Info Panel            Overlay 바탕 · 여백 14/14/12/12 · 간격 8
│  │  │     │  │  ├─ Header Row                   48 — Portrait Image 48(왼쪽 아래 `Warehouse Mark` 16 — 창고 캐릭터 · T-163) · Header Texts(이름 등급색 · 'LV.7 · 응축 누적 15 / 76') · Star Row 92(★ 20px ×4) · Close Button 72
│  │  │     │  │  ├─ Condense Stats > Compare Row 62 — Before Box('지금 n성' · 작업속도) ▶ After Box(파랑 · ★이 오를 때만)
│  │  │     │  │  ├─ Stage Bar                    22 — Stage 1..4 (CondenseStageView · Current Fill 파랑 · Preview Fill 노랑 70% · '1성 · 5/8' 12)
│  │  │     │  │  ├─ Caption Row                  20 — Left '누적 15 + 9 = 24' · Right '3성까지 20'
│  │  │     │  │  ├─ Spacer                       flexH 1
│  │  │     │  │  └─ Warn Text (TMP)              24 — 넘침·최고 단계(빨강) · 못 넣는 수·안내(흐림). 색은 코드가 칠한다
│  │  │     │  └─ Action Row                     50 — Fill Button 200 [다음 단계까지 채우기] · Confirm Button flex [응축 (n마리)]
│  │  └─ -(Layout)                                 아래 스페이서          pref 87/43 ← 계산됨
│  ├─ @Main Column                                 세 칸 전부 높이 고정 (43+950+87 = 1080)
│  │  ├─ #State Canvas (MAIN VIEW)                StateCanvasView    pref 43 · flexH 0 ← 계산됨
│  │  │  └─ State Presenter (↓ SUB VIEW)          StatePresenter     가로 한 줄
│  │  │     ├─ Mail Button                        Gold Panel 뒤 · Setting 앞 · flex 1 · TooltipTrigger(문구) — 누르면 우편함 (Setting 과 같은 토글)
│  │  │     │  └─ New Dot                         오른쪽 위 12px 빨간 점. 안 받은 우편이 있을 때만 켜진다 (StatePresenter.mailDot)
│  │  │     ├─ Nick / Gold Panel                     정렬 상자 (아이콘 + 텍스트)  flex 4씩
│  │  │     │  └─ Nick Image                      검은 원반(Knob). 계정 레벨이 여기 겹친다
│  │  │     │     ├─ Exp Ring Fill                Filled · Radial360 — 계정 경험치
│  │  │     │     ├─ Nick Icon (임시)             가운데를 덮어 원반을 고리로 만든다 (T-054 대기)
│  │  │     │     ├─ Percent Text                 ⏸ 꺼 둔 상태 — 배선만 살아 있다
│  │  │     │     └─ Lv Text                      "Lv.n" (가장 위)
│  │  │     └─ Setting Button · xxx Button (1..3 ⏸) · Exit Button      flex 1씩 · 세팅·종료에 TooltipTrigger(문구)
│  │  ├─ #Main Canvas (MAIN VIEW)                 MainCanvasView     pref 950 · flexH 0 ← 사람이 정함
│  │  │  └─ Body Panel                     VerticalLayoutGroup(5·5) — 레이아웃 경계 (T-139)
│  │  │     ├─ Title                              문구만 바뀐다 (SetTitle)      pref  50
│  │  │     ├─ WorkStation List Presenter (↓ SUB VIEW) WorkStationListPresenter   [기본]
│  │  │     │  └─ Content > Work Slot (0..7)      WorkSlotFrame 프리팹 [Button]
│  │  │     │     └─ WorkStationSlotView 프리팹 (배치된 칸에만 런타임 생성)
│  │  │     │        ├─ Head Panel                 HLG · pref 22 — Index Chip(#N) · Industry Chip(산업 Lv) · Spacer(flex 0) · Speed Ribbon(pref 40 · flex 1 — 남는 폭만 받는다) > Speed Text(실효 주기 "4.4초"·"2.4분" · 최대 · 자동 축소 10~17)
│  │  │     │        ├─ Stage Frame                flex 1 — 무대가 칸의 남는 높이를 다 쓴다
│  │  │     │        │  ├─ Visible Panel           SlotStageView (무대)
│  │  │     │        │  └─ Stage Overlay           무대 위에 겹친다 — Character Text(이름 Lv, 왼쪽 아래) · Progress Slider(바닥 6px · 초록 · 칸 폭 끝까지)
│  │  │     │        │                                 · Buff Chips(왼쪽 위 4px · 걸린 소모품마다 아이콘 16 + 남은 판정 횟수 · 검정 0.55 바탕 · T-194 — 머리 줄은 폭이 모자라 무대로)
│  │  │     │        └─ Foot Panel                 왼쪽 Remain Text('3.1초 후 수확') · 오른쪽 Equip Icons
│  │  │     │           └─ Equip Icons             EquipIconsView 프리팹 — 오른쪽 끝 · 등급 바탕 + 장비 아이콘 4칸 + 큐브 보석 ·
│  │  │     │                                       줄 높이만큼 정사각형(SquareLayoutElement) · 간격 3 · ContentSizeFitter로 폭 (T-104) · 올리면 칸별 장비 툴팁(코드가 붙인다)
│  │  │     ├─ WorkStation Select Presenter (↓ SUB VIEW)  WorkStationSelectPresenter (평소 꺼짐)
│  │  │     │  ├─ Header Panel                    (정렬용 — 스크립트 없음)       pref 50   ┐
│  │  │     │  ├─ Industry Panel                  산업 5개                       pref 90   │ 고정
│  │  │     │  │  └─ Farming … Hunting Button     VLG → Icon (임시) 흰 네모 · Text (TMP)    │ (굴러가지
│  │  │     │  ├─ Industry Level Panel            레벨 5개                       pref 32   │  않는다)
│  │  │     │  │  └─ Level 1..5 Button            라벨은 코드가 채운다 ("Lv2 밭"). LE pref W 0 · flexW 1 · TooltipTrigger(레벨 정보) ┘
│  │  │     │  └─ Body Scroll Panel               ★ 이 화면의 **유일한** 스크롤   flexH 1
│  │  │     │     └─ Viewport > Content           VLG + ContentSizeFitter(Preferred) — CSF는 여기만
│  │  │     │        ├─ 1 Character Assign Panel  VLG (평소 꺼짐 — 2단계)
│  │  │     │        │  ├─ Empty Text (TMP)       고를 캐릭터가 없을 때만          pref 28
│  │  │     │        │  └─ CharacterStateRowView 프리팹 (보일 수만큼 런타임 생성)
│  │  │     │        │       Portrait (임시 · 왼쪽 아래 `Warehouse Mark` 14 — 창고 캐릭터 · T-163) · 이름 / 종족 (임시) / 적성 5칸 · [배치]   pref 90
│  │  │     │        └─ 2 Character Setting Panel VLG (3단계)
│  │  │     │           ├─ Character Label        "캐릭터"                         pref 30
│  │  │     │           ├─ Assigned Character Card   CharacterStateRowView 프리팹 · [해제]  pref 90
│  │  │     │           ├─ Equipment Label        "장비"                           pref 30
│  │  │     │           ├─ Equipment Panel        칸 4개가 버튼이다 (T-074) · 올리면 장비 툴팁(코드가 붙인다)        pref 114
│  │  │     │           │  └─ Weapon / Accessory 1 / Accessory 2 / Gem Slot   LE pref W 0 · flexW 1 (1:1:1:1)
│  │  │     │           │       바탕 Image = 등급색 · 고르는 중이면 버튼 색 전이로 어두워진다
│  │  │     │           │       ├─ Part Text (TMP)  "무기"·"장신구1"…           pref 26
│  │  │     │           │       ├─ Icon Row > Icon (임시)  정사각형 빈 네모 (SquareLayoutElement)  pref 34
│  │  │     │           │       ├─ Name Text (TMP)  낀 장비 이름 · 비면 빈 문자열  pref 20
│  │  │     │           │       └─ Effect Text (TMP)   "채굴 +10%" · 비면 빈 문자열   pref 18
│  │  │     │           ├─ Efficiency Label       "효율 계산"                      pref 30   ┐ 장비를
│  │  │     │           ├─ Progress Panel > Progress Slider  목록 칸의 슬라이더를 떼어 왔다 (표시 전용) pref 22 │ 고르는
│  │  │     │           ├─ Efficiency Rows Panel  VLG · EfficiencyRowView 프리팹 4줄 (기본값·가산·현재·주기) │ 동안
│  │  │     │           ├─ Auto Use Panel         SlotAutoUsePresenter · VLG — 장비를 고르는 동안 접힌다 (T-194)
│  │  │     │           │  ├─ Auto Use Label      "자동 사용" · 올리면 동작 안내 툴팁                pref 30
│  │  │     │           │  └─ Cell Row            HLG 균등 · Auto Use Cell(견본 · 꺼짐) — 영약 종류마다 런타임 복제  pref 48
│  │  │     │           │                         칸 = Icon 32 · Name Text "이름 ×보유"(자동 크기) · Toggle Pill 60 > Toggle Text "ON"/"OFF"(초록/회갈) · 클릭 켜고 끄기
│  │  │     │           └─ Equip Picker Panel     VLG (평소 꺼짐 — 열리면 캐릭터 칸까지 접힌다) ┘ 뒤바뀐다
│  │  │     │              ├─ Header Panel        제목 · [해제] · [닫기]           pref 30
│  │  │     │              ├─ Filter Panel        농사·채굴·벌목·사냥·발굴 (균등 5칸)      pref 26
│  │  │     │              ├─ Equip Rows Panel    VLG · EquipPickRowView 프리팹 (보일 수만큼 런타임 생성)
│  │  │     │              └─ Empty Text (TMP)    끼울 장비가 없을 때만            pref 28
│  │  │     ├─ Setting Presenter (↓ SUB VIEW)     SettingPresenter            (평소 꺼짐)
│  │  │     │  ├─ Header Panel                    뒤로가기 (Select 와 같은 규격)  pref 50
│  │  │     │  ├─ Toggle Panel                    토글 4              pref 0 · flexH 1
│  │  │     │  └─ Dropdown Panel                  드롭다운 5 (크기·위치·프레임·FPS 위치 + 미사용 1)          pref 0 · flexH 1
│  │  │     ├─ Mail Presenter (↓ SUB VIEW)        MailPresenter               (평소 꺼짐) VLG pad 5 · 어두운 갈색
│  │  │     │  ├─ Header Panel                    '안 받은 우편 n통' · 닫기 (Setting 과 같은 규격)  pref 50
│  │  │     │  ├─ Tab Panel                       HLG · [안 받은 우편 (n)] · [받은 우편 (n)] (경매장 탭 버튼 복제) pref 40
│  │  │     │  ├─ Body Scroll Panel               ScrollRect(세로) · flexH 1
│  │  │     │  │  ├─ Viewport > Content           VLG + ContentSizeFitter(Preferred)
│  │  │     │  │  │  └─ MailRowView 프리팹 (우편 수만큼 런타임 생성 · 풀)  아이콘(첫 첨부) · 제목 / 발신자·시각 / 첨부 · [받기]|[삭제]  pref 84 · 글 칸 pref 0·flex 1 · 버튼 min=pref 90 (글이 길어도 버튼·아이콘이 안 줄어든다)
│  │  │     │  │  └─ Empty Text (TMP)             목록 위에 겹쳐 둔다 (지금 탭에 우편이 없을 때만)
│  │  │     │  ├─ Guide Text (TMP)                탭마다 보관 규칙 한 줄 (footerNoteText)   pref 28
│  │  │     │  └─ Footer Panel > Claim All Button [모두 받기] pref W 240 · 안 받은 탭에서만  pref 60
│  │  │     └─ Menu Presenter (↓ SUB VIEW)        MenuPresenter    인벤토리 · 길드 · 경매장 · 레이드 등 하단 버튼  pref 100
│  │  └─ #Widget Canvas (MAIN VIEW)               WidgetCanvasView   pref  87 · flexH 0 · 상주
│  │     └─ Widget Presenter (↓ SUB VIEW)         WidgetPresenter    세로 2줄 + 버튼
│  │        ├─ Top Panel                          (정렬용 — 스크립트 없음)       pref  26
│  │        │  └─ Gold · Active Slot · Per Hour · Total  뒤의 둘은 더미 문구(미연결)
│  │        ├─ Strip Panel                        (정렬용) 왼쪽 정렬 · flexH 1
│  │        │  └─ WidgetMiniSlotView 프리팹 (배치된 칸만 런타임 생성)
│  │        └─ Open/Close Button                  ignoreLayout · 우하단 40×40
│  └─ @Guild Column                                  인벤토리 열과 같은 세 칸 구성 (옛 @Market Column → @Hub Column — 2026-10-14 · T-147 · 2026-10-27 · T-182)
│     ├─ -(Layout)                                 위 스페이서            pref 43/87 ← 계산됨
│     ├─ #Guild Canvas (MAIN VIEW)                  GuildCanvasView      pref 950 · flexH 0
│     │  └─ Body Panel                     VerticalLayoutGroup(5·5) — 레이아웃 경계 (T-139)
│     │     ├─ Title                              (정적 요소 — 표기 없음) '길드'
│     │     ├─ Tab Presenter (↓ SUB VIEW)         GuildTabPresenter   pref 50 · 상점 · 뽑기 · 창고 (경매장 탭은 #Auction Canvas로 — T-147)
│     │     ├─ Shop Presenter (↓ SUB VIEW)        ShopPresenter   상점 탭 화면 · 뽑기 화면과 같은 모양 (T-184)
│     │     │  └─ Pool Scroll Panel / Viewport / Content   카드는 Start 가 ShopTable 행마다 GachaPoolCardView 프리팹에서 만든다
│     │     ├─ Gacha Presenter (↓ SUB VIEW)       GachaPresenter   뽑기 탭 화면 · VLG 5/5 · 풀마다 카드 (T-143)
│     │     │  └─ Pool Scroll Panel               ScrollRect · flexH 1 → Viewport(RectMask2D) → Content(VLG 0/5 + CSF)
│     │     │     └─ Weapon · Accessory · Gem Pool Card   GachaPoolCardView 프리팹 · pref 146 (캐릭터는 상점 — T-184)
│     │     │                                        제목 · 도움말 아이콘(확률 툴팁) · 아이콘+종수 · [1회] · [10회]
│     │     │                                        이름·비용·종수·확률은 Start 가 테이블에서 채운다
│     │     │                                        ※ 구슬(아이템) 풀은 2026-09-20 화면에서 뺐다 → 이슈 #30
│     │     └─ Warehouse Presenter (↓ SUB VIEW)   WarehousePresenter   창고 탭 화면 (T-126 — 상세는 'Guild 규칙.md')
│     └─ -(Layout)                                 아래 스페이서          pref 87/43 ← 계산됨
│
└─ !Overlay Canvas                                 (스크립트 없음)    Sorting 100 · 상주 — 여닫지 않는다 · 아래로 갈수록 앞에 그린다
   ├─ #Auction Canvas (MAIN VIEW)                 AuctionCanvasView  평소 꺼짐 · SetActive (UIManager.ShowAuction) · 중첩 Canvas · 차단막 검정 a 0.75 (T-147)
   │  └─ Body Panel                                3열 가운데 띠에 맞춘다(열 때마다 — 위젯 위치 따라) · 불투명 검정 판 · VLG 5/5
   │     ├─ Background                             ignoreLayout · PanelBg (반투명 바탕 뒤로 3열이 비치지 않게 판은 검정)
   │     ├─ Header Presenter (↓ SUB VIEW)          AuctionHeaderPresenter   pref 54 · '경매장' · 보유 골드 · [X](닫기)
   │     ├─ Auction Query Presenter (↓ SUB VIEW)   AuctionQueryPresenter   pref 50 · 입력칸 350 + [검색] 84 (= 440) · 안내 글자 — 네 탭이 함께 쓴다 · 입력칸 안 `Suggest View`(꺼짐 · ignoreLayout · 자기 Canvas — 후보 8줄)
   │     ├─ Auction Tab Presenter (↓ SUB VIEW)     AuctionTabPresenter   pref 60 · 검색 · 시세 · 판매 · 완료(폭을 넷으로 · 버튼 54) · 완료 버튼 안 `History Badge`(ignoreLayout)
   │     ├─ Auction Search Presenter (↓ SUB VIEW)  AuctionSearchPresenter   flexH 1 · HLG 12
   │     │  ├─ Left Panel                          pref 440 · flexW 0 · Option Scroll Panel(분류 트리 17칸 · 등급 · Equip Options · Character Options · 단가) / Left Foot Panel([초기화][검색])
   │     │  └─ Main Panel                          Result Head Panel(건수 · 적용 조건 · 받은 시각 · [↻ 새로고침] · 정렬) / Cols Panel(열 머리 — 아이템·단가·남은 시간은 버튼) / Result Scroll Panel(9줄) / Pager View([◀] n / N 쪽 [▶] · 몇째 건)
   │     ├─ Auction Price Presenter (↓ SUB VIEW)   AuctionPricePresenter   [off] · Empty Panel / Content Panel(Top · Stats 4칸 · Two Panel: Chart Card 1.6(Plot = `Bar 0~13` + `Avg Line` 맨 뒤 형제 · 날짜 14개는 코드가 칸 가운데에) + Levels Card 1 · 받은 시각)
   │     ├─ Auction Sell Presenter (↓ SUB VIEW)    AuctionMyListingPresenter   [off] · 판매 중 n/20 · 안내 · [+ 판매 등록] · Cols · 목록(9줄) · Pager View
   │     ├─ Auction History Presenter (↓ SUB VIEW) AuctionHistoryPresenter   [off] · 기록 N건 · 구분·기간 드롭다운 · 합계 · Cols · 목록(9줄) · Pager View
   │     └─ Auction Register Presenter (↓ SUB VIEW) AuctionRegisterPresenter   [off] · ignoreLayout · Dim Button(검정 a 0.75) + Window Panel 1240×760(Pick Panel 460 | Card Panel) · 찾기 입력칸 안 `Suggest View`
   │        ※ 표 세 개는 Body Scroll Panel(우편함의 것 복제) + 표마다 프리팹 줄 `Auction{Search,Sell,History}RowView` (런타임 생성 · 높이 62 — 한 쪽 9줄 · 열 폭 고정 · 줄 툴팁)
   │        ※ 등록 창 왼쪽 목록만 옛 `AuctionRowView` 줄([선택])을 쓴다
   ├─ #Artifact Canvas (MAIN VIEW)                ArtifactCanvasView  평소 꺼짐 · SetActive (UIManager.ShowArtifact) · 경매장 복제 — 배치는 `Artifact 규칙.md` "자리"
   ├─ #Outpost Canvas (MAIN VIEW)                 OutpostCanvasView  평소 꺼짐 · SetActive (UIManager.ShowOutpost) · 아티팩트 복제 — `Outpost 규칙.md`
   ├─ #Raid Canvas (MAIN VIEW)                    RaidCanvasView  평소 꺼짐 · SetActive (UIManager.ShowRaid) · 프리팹 `Prefabs/Raid Canvas` — `Raid 규칙.md`
   │  └─ Body Panel                               Header Presenter · Content Panel(Boss List · Boss Detail · Party Panel) · Party Edit Presenter [off] · Battle Presenter [off](Battle Stage · 위쪽 줄 · Card Row · Intro Panel · Result Presenter [off])
   ├─ Sell Cart Presenter (↓ SUB VIEW)            SellCartPresenter  판매 창 — 응축 창 바로 다음 형제 · 바탕(응축 바탕 복제) + Window 640×820 · 칸 우클릭 담기·[일괄 판매]로 열린다 · 씬에는 켠 채 저장(Start가 끈다)
   │  └─ Window > Sell Cart Panel              Head Panel(Title Text '판매' flexW 1 · Close Button) · View Row 34(인벤토리 Tab Panel 복제 버튼 3) · Bulk Row(Bulk Exclude Dropdown 136 · Bulk Rarity Dropdown 64 · Bulk Sell Button — 도구 줄에서 옮김)
   │                                             · Pick Panel(응축 Material Panel 복제 · FlexibleGridLayoutGroup 5열 — 인벤토리 격자와 같이 좌우를 채운다 · flexH 1) · Cart Head(Kind Text · High Rarity Warning(빨강) · Clear Button) · Sell Scroll View Panel(pref 200) · Button Row([골드로 판매] · [마석으로 분해])
   │  └─ Body Panel
   │     ├─ Header Presenter (↓ SUB VIEW)         OutpostHeaderPresenter  제목 · 도움말 · 계정 레벨 · 골드 · [X]
   │     ├─ Map Presenter (↓ SUB VIEW)            OutpostMapPresenter  Ground Button(Envelope) > 건물 5채(앵커 = 지도 %) + Building Menu Panel · Hint Plate
   │     └─ Building Window                       평소 꺼짐 · ignoreLayout · 어둡게 막는 바탕 > Window Panel
   │        ├─ Building Presenter (↓ SUB VIEW)    OutpostBuildingPresenter  이름 · 레벨 · 탭 · [X] (창 여닫기)
   │        ├─ Upgrade Presenter (↓ SUB VIEW)     OutpostUpgradePresenter
   │        └─ Trait Presenter (↓ SUB VIEW)       TraitPresenter  Tree Area(Link Area · Node Area) + Trait Detail Panel(폭 420)
   ├─ Gacha Result Presenter (↓ SUB VIEW)          GachaResultPresenter  CanvasGroup 토글 · 5열 x n(상자 개봉만 실행 중 8열로 넓힌다)
   │                                               가챠·상자 개봉·우편 수령 공용 (T-033 · T-083) — 제목은 코드가 '<출처> 결과'로 바꾼다
   │  └─ Panel                                    제목 · Content(5열 그리드) · 닫기 버튼
   ├─ Amount Input Presenter (↓ SUB VIEW)          AmountInputPresenter  UIManager.AskAmount 가 연다
   │  └─ Panel                                    440x240 (제목 · 수량 입력 · 확인/취소)
   ├─ Item Use Presenter (↓ SUB VIEW)              ItemUsePresenter   UIManager.AskItemUse 가 연다 (소모품 · T-194)
   │  └─ Panel                                    폭 480 · 높이는 내용에 맞춘다(ContentSizeFitter) — 대상 없는 묘약은 줄이 접힌다
   │     ├─ Title · Effect · Pick Text (TMP)      '<이름> 사용' · 효과 한 줄 · '슬롯을 고르세요 (최대 n개)'
   │     ├─ Target Scroll Panel                   ScrollRect · pref 260 · Viewport > Content(VLG) > Target Row(견본 · 꺼짐 · 취소 버튼 복제 · 40)
   │     │  └─ Empty Text (TMP)                   쓸 수 있는 대상이 없을 때만 (레이아웃 무시 · 가운데)
   │     ├─ Amount Row                            '개수 (최대 n)' + 수량 입력칸 — 1개뿐이면 꺼짐
   │     └─ Button Panel                          [사용] · [취소]
   ├─ Confirm Presenter (↓ SUB VIEW)               ConfirmPresenter   UIManager.AskConfirm 이 연다
   │  └─ Panel                                    440x240 (문구 · 확인/취소)
   ├─ Login Presenter (↓ SUB VIEW)                LoginPresenter     ← 게임의 시작점 · 꽉 찬 어두운 판 · SetActive (UIManager.ShowLogin)
   │  └─ Panel                                    200x400 (아이디 입력 · 로그인 · 종료)
   ├─ Fps Text Presenter (↓ SUB VIEW)             FpsTextPresenter   구석 FPS 표시 · 차단막·CanvasGroup 없음
   │  └─ Text (TMP)                               회색 22 · raycastTarget 끔(클릭스루)
   ├─ Loading Presenter (↓ SUB VIEW)              LoadingPresenter   차단 즉시 · 표시만 0.15s 뒤
   ├─ Notice Presenter (↓ SUB VIEW)               NoticePresenter    CanvasGroup 토글 · 닫기=확인/종료
   │  └─ Panel                                    다이얼로그(문구 · 닫기 버튼)
   └─ Tooltip Presenter (↓ SUB VIEW)               TooltipPresenter   CanvasGroup alpha만 · blocksRaycasts 늘 끔 (T-088)
      └─ Panel                                    pivot 좌상단 · VLG + CSF(Preferred) · raycastTarget 전부 끔
         ├─ Title Text (TMP)                      제목 한 줄 (흰색 22)
         └─ Row Panel                             TooltipRowView 프리팹 (라벨 / 값 / 보조 값 — 값 열 폭은 코드가 툴팁마다 가장 긴 글자에 맞춘다) — 줄이 없으면 꺼진다

(캔버스 밖)
Window Manager · Display Manager · UI Manager · Ping Manager · Network Manager · ServerWait Manager
PlayerData (MODEL)                                PlayerDataModel
SellCart (MODEL)                                  SellCartModel   판매 목록. 서버 상태가 아니다
Auction (MODEL) · Artifact (MODEL) · Raid (MODEL)  AuctionModel · ArtifactModel · RaidModel   화면마다 하나
```

> **"← 계산됨" 칸은 인스펙터에서 고쳐도 소용없다.** `WidgetPositionLayout`이 열 높이(1080)에서
> 가운데 950을 뺀 나머지를 **위젯 쪽 2 : 상태 쪽 1**로 나눠 매번 덮어쓴다. 위젯이 위 칸이면
> 위쪽이 87, 아래 칸이면 아래쪽이 87이다. **사람이 정하는 건 가운데 950 하나뿐이다**
> — 근거는 [`Layout 규칙.md`](<Layout/Layout 규칙.md>)의 "비율은 flexible이 아니라 숫자로".

> ⚠️ `!Overlay Canvas`의 SUB VIEW는 로그인을 빼고 **다른 캔버스와 달리 `SetActive`가 아니라 `CanvasGroup`으로**
> 여닫는다 — 상주 층이라 자기를 끄면 `Start`가 돌지 않거나 다시 켤 이벤트를 못 받는다. 로그인만 `UIManager`가 `SetActive`로 여닫는다(`Overlay 규칙.md`의 "로그인").
> 각 SUB VIEW 오브젝트가 스크립트 + `CanvasGroup` + 전체화면 blocker `Image`(raycastTarget 켬)를
> 함께 갖는다. 차단막 색은 **검정 a 0.75**, 로그인만 **검정 a 1**(`Overlay 규칙.md`의 "차단막 색").
> **`Tooltip Presenter`만 차단막이 없다** — 막지 않는 오버레이라 `blocksRaycasts`를 늘 끈다(`Overlay 규칙.md`의 "툴팁").
> **여기만 다른 게 아니라 기준이 있다** — 판별 축이 둘(차단 범위 / 생명주기)이라는 것과
> 전부 통일하면 안 되는 이유는 [`Overlay 규칙.md`](<Overlay/Overlay 규칙.md>).
>
> **형제 순서가 곧 앞뒤다 — 아래(나중) 형제일수록 앞에 그린다.** 맨 앞은 막지 않는 툴팁, 그 뒤가 알림(무엇에도 가려지면 안 된다) · 로딩 순이다.
> 순서의 근거와 새 오버레이를 끼울 자리는 [`Overlay 규칙.md`](<Overlay/Overlay 규칙.md>)의 "계층과 Sorting Order".

## 2. 메인 화면 전환 흐름 — 넷이 한 자리를 나눈다

```
                    ┌──────────────── #Main Canvas ────────────────┐
                    │  Title                       (문구가 바뀐다) │
                    │  ┌────────────────────────────────────────┐  │
   State Presenter  │  │  WorkStation List Presenter   [기본]   │  │
   [Setting] ──────►│  │  WorkStation Select Presenter          │  │  ← 넷 중 하나
   [우편] ─────────►│  │  Setting Presenter                     │  │
   List 의 칸 ─────►│  │  Mail Presenter                        │  │
                    │  └────────────────────────────────────────┘  │
                    │  Menu Presenter              (항상 켜져 있다)│
                    └──────────────────────────────────────────────┘

[Setting] 을 누른다        ToggleMainScreen(Setting)      → Setting 켜짐 · 제목 "설정"
같은 버튼을 다시 누른다     이미 Setting 이므로 기본으로   → List 켜짐 · 제목 "작업슬롯"
칸을 누른다                 Open(i) → ShowMainScreen(Select) → Select 켜짐 · 제목 "작업슬롯 배치"
[뒤로] · 요청 실패          ShowMainScreen(List)           → List 켜짐
```

**나가는 길은 `Header Panel`의 뒤로가기로 통일했다.** `WorkStation Select`와 `Setting`이 같은 규격의
헤더(높이 50 · 버튼 오른쪽)를 쓴다. `Setting`엔 제목을 두지 않는다 — 캔버스 `Title`이 이미 "설정"이다.

```

위젯 [열기/닫기] 로 전부 접었다 다시 열면
       │ CloseAllExceptWidget 이 #Main Canvas 까지 끄고 ResetMainScreen 을 돌려 놨다
       ▼
  언제나 WorkStation List

게임을 처음 시작하면
       │ UIManager.Start > ResetMainScreen  — 씬에 무엇이 켜진 채 저장됐든 무시한다
       ▼
  언제나 WorkStation List
```

마지막 두 줄이 중요하다 — 안 되돌리면 위젯 버튼이 "게임을 연다"가 아니라
**"마지막에 보던 걸 연다"**가 되고, 작업하다 설정을 켜 둔 채 저장한 씬은
**설정 화면으로 게임이 시작한다.**

> ⚠️ `ResetMainScreen`은 **캔버스를 켜지 않는다.** 여기서 `mainCanvas.Show(true)`를 하면
> 로그인 전에 게임 화면이 비친다. 안쪽만 정리해 두면 나중에 캔버스가 켜지는 순간
> 이미 올바른 화면이 떠 있다.

**제목은 `UI Manager > Main Screens`의 각 줄에 적혀 있다** — 코드에 없다
([`Main 규칙.md`](<Main/Main 규칙.md>)의 "캔버스 머리의 제목은 UIManager가 밀어 넣는다").

## 3. 작업슬롯 화면 흐름

```
1  WorkStation List Presenter        칸 8개
       │ 칸을 누른다 → Open(slotIndex) → ShowMainScreen(WorkStationSelect)
       │
       ├── 빈 칸 ──────────────→ 2
       └── 이미 배치된 칸 ──────→ 3

   ┌─ WorkStation Select Presenter ─ Header(뒤로가기) · Industry(산업 5개) · Industry Level(1~5) 고정 은 2·3 모두 ─┐
   │                                                                                             │
2  │  Character Assign Scroll View Panel    캐릭터 줄 목록                                       │
   │      │ 줄의 [배치] → 배치 요청 → 응답 성공 ──→ 3                                            │
   │      │                                                                                      │
3  │  Character Setting Panel               배치된 캐릭터 카드 · 장비 4칸 · 효율 계산          │
   │      │ 장비 칸을 누르면 위아래가 접히고 장비 칸 + 목록만 남는다 (3 안의 곁가지)      │
   │      │ 카드의 [해제] → 해제 요청 → 응답 성공 ──────→ 2                                             │
   └──────┴─ [뒤로가기] 또는 응답 실패 ───────────→ 1 ───────────────────────────────────────────┘
```

**레벨 정보는 레벨 탭에 올리면 툴팁으로 뜬다**(T-088). 누르면 고르기만 한다 —
예전엔 탭 아래로 펼쳐졌다 접혔다 하며 목록을 밀었다([`Main 규칙.md`](<Main/Main 규칙.md>)의 "레벨 정보는 올리면 뜨는 툴팁이다").

⭐ **머리(제목 · 산업 · 산업 레벨)만 고정이고 2·3은 통째로 한 스크롤 안에 있다**(`Body Scroll Panel`).
스크롤이 이 화면에 **하나뿐이라** 휠이 어디로 갈지 헷갈리지 않는다 — 자세한 근거는
[`Main 규칙.md`](<Main/Main 규칙.md>)의 "이 화면의 스크롤은 하나뿐이다".

2·3은 **한 Presenter 안의 단계**다(정렬용 패널을 켜고 끈다). 1↔2·3 은 **화면 전환**이라
`UIManager`를 거친다 — **경계가 어디인지가 이름에 드러난다.**

**요청이 성공한 뒤에 슬롯 목록으로 튕기지 않는다.** 배치했으면 이어서 세팅할 것이고, 해제했으면
이어서 다른 캐릭터를 고를 것이기 때문이다.

**단계는 응답을 보고 정한다.** 누르자마자 넘어가면 서버가 거절해도 넘어간다 — 아직 열리지 않은
슬롯에 배치를 걸면 실제로는 아무 일도 없는데 세팅 화면이 뜬다. 그래서 `WorkStationAssignCompleted`를
기다렸다가 성공이면 다음 단계로, **실패면 슬롯 목록으로 물러난다.**

> ⚠️ **산업 교체(3에서 산업 버튼)만 실패해도 물러나지 않는다.** 배치 실패는 대개 *열리지 않은
> 슬롯*이라 그 칸에서 배치도 해제도 할 수 없지만, 교체 실패는 **이미 열린 칸**에서 난다
> (적성 0 산업을 눌러 본 경우 등). 산업을 눌러 봤다는 이유로 화면이 튕기면 조작이 어렵다 —
> 알림만 띄우고 3에 남는다. 3의 성공·실패 모두 **제자리**다.

> 기다리는 동안 `ApplyWaitingLock`이 잠그는 것은 **카드의 해제 버튼과 캐릭터 줄**뿐이다 — 뒤로가기는
> 코드로 잠그지 않는다. 다만 **요청을 보낸 순간부터** 로딩 오버레이가 클릭을 막으므로
> (보이기 전에도 막는다 — [`Overlay 규칙.md`](<Overlay/Overlay 규칙.md>)의 "로딩은 두 축을 나눠 쓴다") 그동안은 뒤로가기도 실제로는 누를 수 없다.
> **응답이 영영 안 와도 갇히지 않는 근거는 5초 타임아웃이다** — `ServerWaitManager`가 대기를
> 스스로 닫고(`onClosed`) 잠금을 풀면서 무응답 알림을 띄운다.

**2의 산업 버튼은 잠기지 않는다** — 캐릭터를 걸러 보는 수단이라, 못 하는 산업도 눌러 봐야
"이 산업을 다루는 캐릭터가 없다"를 볼 수 있다. **3은 배치된 캐릭터의 적성으로 잠근다**(2026-09-11).

**색이 셋이고 상태도 셋이다** (2026-09-11).

| 상태 | 색 | 어디서 칠하나 |
|------|-----|--------------|
| 눌림(고른 산업) | 노랑 `(0.839, 0.682, 0.067)` — 화면 테두리에 쓰는 금색 | `normal`·`highlighted`·`pressed`·`selected` **넷 다** |
| 안 눌림 + 고를 수 있음 | 하양 | `normal`·`highlighted`·`pressed`·`selected` **넷 다** |
| 잠김(적성 0 · 3단계만) | 회색 | **`colors.disabledColor`** |

⚠️ **네 상태를 같은 색으로 덮는다.** 기본값(`highlighted`·`selected` = 0.961 흰색)을 두면
**마우스를 올렸다는 이유로, 마지막에 눌렀다는 이유로** 색이 바뀐다 — 특히 `selected`는
EventSystem이 클릭한 버튼을 계속 잡고 있어 **고른 표시가 엉뚱한 버튼에 남는다.**
이 버튼의 색은 "고른 산업인가" 하나만 말해야 한다.

⚠️ **잠긴 버튼만은 `disabledColor`로 칠해진다** — 회색을 `normalColor`에 넣으면
잠근 순간 그 값이 무시되고 직전 색이 남는다.
`Image.color`가 아니라 `colors`를 바꾸는 이유는 `Selectable`이 실행 중 `Image.color`를 덮어쓰기 때문이다.

**같은 버튼인데 누른 결과가 단계마다 다르다.** 2에서는 화면이 값만 바꿔 캐릭터 줄을 다시 그리고,
3에서는 **배치 요청을 한 번 보내 산업을 갈아 끼운다**(`C_WorkStationAssignRequest` — 캐릭터는 배치된
그대로, 산업만 바꿔 보낸다). 해제 → 배치 2연발이 아니다: 서버가 정산을 두 번 돌리고 그 사이
빈 슬롯이 한 번 내려와 **칸이 깜빡인다.** 지금 배치된 것과 같은 산업을 다시 누르면 보내지 않는다.

> **3에서 켜진 불빛은 화면이 기억한 값이 아니라 슬롯에서 파생된다**
> (`SyncSelectedIndustryToSlot`). 눌러도 값을 미리 바꾸지 않으므로 **성공하면 슬롯 갱신이 새 산업을
> 켜고, 실패하면 원래 산업이 그대로 남는다** — 되돌리는 코드가 없다.
> 3의 산업 버튼은 **배치된 캐릭터가 적성 0인 산업을 잠근다**(`CanSelectIndustry` · 2026-09-11).
> 2가 적성 0인 캐릭터를 아예 걸러 내므로, 3만 열어 두면 같은 화면이 두 말을 하게 된다.

**산업 아래에 레벨 축이 하나 더 있다** (2026-09-20 · T-068). 같은 산업이라도 레벨이 오르면
판정 1회의 시간·경험치가 3배씩 늘고 **나오는 것이 통째로 바뀐다**(밀·감자 → 보리·고구마 → …).

- **레벨은 슬롯마다 따로다.** 전역이 아니라 `t_user_workstation_slot.industry_level`에 저장된다 —
  특성으로 Lv3을 열어도 **이미 배치된 칸은 그대로다.** 올리려면 그 칸에서 다시 고른다.
- 잠금은 **그 산업 개척 특성의 레벨 ≥ 산업 레벨**이다(`PlayerDataModel.IsIndustryLevelOpen` · 2026-10-02).
  **Lv1은 늘 열려 있다.** 개척은 **거점 → 작업장 → 특성 트리의 그 산업 개척 노드**에서 올린다.
- **산업이 바뀌면 레벨 줄을 다시 그리고, 잠긴 레벨이 골라져 있으면 Lv1로 되돌린다.**
  산업마다 열어 둔 레벨이 다르기 때문이다.
- 3에서 레벨 버튼을 누르면 **산업 교체와 똑같이 재배치 요청 1회**다(같은 레벨이면 보내지 않는다).
  실패해도 제자리고, 켜진 불빛은 슬롯의 `IndustryLevel`에서 파생된다 — 산업 버튼과 같은 축이다.
- ⚠️ **해제 요청에는 레벨을 `1`로 실어 보낸다.** 해제는 산업이 `None`으로 가는데
  `None`에는 Lv2 이상이 없어, 고른 레벨을 그대로 보내면 서버가 `IndustryLevelLocked`로 거절한다.

## 4. 알려진 임시 상태

- **작업슬롯 선택 화면의 `(임시)` 자리는 데이터·리소스를 기다린다 (2026-09-14 · T-053).**
  ✅ 산업 탭 아이콘 · 줄의 초상화 · 종족 이름은 모두 들어왔다([`T-054`](../../../tasks/archive/T-054-종족과초상화.md)).
  목업의 **색은 따르지 않았다** — 지금 게임 팔레트다.
- ✅ **장비 4칸은 더 이상 "추가 예정"이 아니다** (2026-09-24 · T-074). 칸이 버튼이고, 누르면
  **효율 계산 자리가 장비 고르기 목록으로 바뀐다.** 칸은 `선택 띠 / 부위 / 아이콘 / 이름 / 효과`이고
  바탕 Image가 **등급색**이다(다른 칸들과 같은 축 — 🎨 스프라이트가 오면 함께 바뀐다).
  **빈 칸에는 글자를 적지 않는다** — `Icon (임시)`의 빈 네모가 그 역할을 한다.
  고르는 중인 칸은 **버튼 색 전이로 어두워진다** — 표시용 위젯을 따로 두지 않는다
  (`▼` → 노란 띠 → 버튼 색 순으로 두 번 되돌아왔다 · 🎨 ON/OFF 스프라이트가 올 자리다).
  목록에는 **산업 필터 5개**가 붙고(열면 **그 슬롯의 산업**이 골라져 있다), **전산업 장비는 어느 필터에서도 보인다.**
  **목록에 나오는 것은 인벤토리에 있는 장비뿐이다** — 끼워져 있으면 빠지므로, 남의 것을 가져오려면 그쪽에서 먼저 해제한다.
  줄 순서는 **효과 수치 높은 순 → 전 산업 먼저** — 등급으로 세우면 더 느린 것이 위로 올라온다.
  칸 이미지의 `Raycast Target`은 이때 **꺼짐 → 켜짐**으로 바뀌었다(안 켜면 버튼이 눌리지 않는다).
- ⚠️ **`Equipment Panel`의 칸 넷에는 `LayoutElement`가 반드시 있어야 한다**(`pref W 0 · flexW 1`).
  없으면 `childControlWidth`가 선호 폭을 **TMP 글자 폭**에서 가져와, 고르는 중인 칸에 `▼`가 붙는 순간
  **그 칸만 넓어진다**(2026-09-24 실측·수정). 같은 함정이 다른 균등 분할 줄에도 해당한다.
- ✅ **효율 계산에 `속도 가산` 줄이 생겼다** (2026-09-24 · T-074) — 값은 총합, 아래 주석은 `특성 +20% · 장비 +5%`.
  **"개발용 전역 배수" 역산도 이걸로 고쳐졌다** — 이제 가산을 걷어낸 뒤 나눈다
  (`현재 ÷ (기본값 × (1 + Σ가산))`). 2026-09-20~09-24 사이엔 찍은 특성 몫까지 배수로 보였다.
  ⚠️ 다만 **가산은 클라가 서버 식을 베껴 되짚은 값**이라 표가 갈리면 화면만 조용히 틀린다 —
  [`T-055`](../../../tasks/archive/T-055-속도보정내역전달.md)(서버가 내역을 명시 필드로)는 그대로 남는다.
- **상태 패널의 `Nick Icon (임시)`도 회색 원이다** — 작업슬롯 줄과 같은 리소스를 기다린다
  → [`T-054`](../../../tasks/archive/T-054-종족과초상화.md). ⚠️ 다만 이건 **자리표시자이면서 동시에 고리를
  만드는 부품**이라 비워 둘 수 없다 (위 항목).
- **세팅 카드는 목록 줄과 같은 `CharacterStateRowView` 프리팹이다.** 줄 모양을 고치면 카드도 바뀐다 —
  의도한 것이다. 버튼 라벨("배치"/"해제")만 코드가 넣는다.
- **선택 화면의 두 스크롤(캐릭터 목록·효율)은 스크롤바를 늘 보인다**(`Permanent` — 판매 목록과 같다).
  `AutoHideAndExpandViewport`로 두면 줄이 적을 때 스크롤바가 사라져 **빠진 것처럼 보였다.**
- **`Character State Row`의 여백은 `5 5 5 5`다.** 예전에 "여기만 `1`이다"라고 적혀 있었는데
  **씬은 이미 5로 돌아와 있다** — 낡은 메모라 지웠다(2026-09-04 실측).
  줄이 눌리면 여백이 아니라 **줄 높이**를 본다.
- ✅ **줄은 씬에 깔지 않는다 — 코드가 프리팹을 찍어 풀로 쓴다**(2026-09-11 · T-046).
  예전에는 "21줄 깔아 뒀다"고 적혀 있었는데 **씬에는 1줄뿐이라 16마리가 안 보였다.**
  프레임을 깔지 않는 이유는 **보유 수가 곧 줄 수**라 프레임 개수가 그대로 상한이 되기 때문이다
  (인벤토리 격자와 다른 점 — 거기는 칸 200개가 고정이다).
- ✅ **산업 버튼을 누르면 목록이 걸러진다**(2026-09-11 · T-046). 그 산업의 적성이 0이거나
  **다른 슬롯에서 일하는 중**인 캐릭터는 빠진다. 고를 것이 하나도 없으면 `Empty Text (TMP)`가
  *"해당 적성을 가진 캐릭터가 없습니다."* 로 뜬다 — **판매 목록의 빈 안내와 같은 자리·같은 방식**이다.
  숨긴 캐릭터의 적성은 **인벤토리 캐릭터 탭**이 보여 준다 — 칸 아래 **적성 스트립 5칸**이고
  **위치가 곧 산업**(농사·채굴·벌목·사냥·발굴)이며 적성 0은 `X`다(2026-09-12 · T-048).
- **인벤토리 탭은 화면 왼쪽부터 `자원 · 캐릭터 · 장비 · 특성`이고,
  `InventoryTab` enum과 인스펙터 `Tabs` 배열도 같은 순서다.** 셋을 나란히 맞춰 둔다 —
  ⚠️ **enum을 재정렬할 때는 씬 배선을 함께 고친다**(씬에 int로 저장된다).
- ✅ **세 탭이 모두 실재한다** (기본 탭은 자원 · 특성 탭은 거점 건물 창으로 옮겼다 — 2026-11-01 · T-182).
  잠금 판정은 `InventoryTabPresenter.HasScreen` **한 곳**에서 — 격자가 공급자를 갖고 있는지로 본다.
  - 장비 칸은 **이름 + 효과 한 줄**(`발굴 +30%`)이고, 캐릭터가 끼고 있으면 **'배' 마크**가 켜진다
    (캐릭터 탭의 배치 마크와 같은 표시다). 지금 장비를 넣는 경로는 **치트 창의 `장비 지급`뿐**이다 —
    뽑기는 서버·엑셀 선행(`tasks/archive/T-067-장비뽑기.md`).
- **탭이 달라도 격자는 하나다.** `Grid Presenter`가 칸 200개를 쥐고 공급자만 갈아 끼운다.
  구조와 "탭 하나를 채우는 절차"는 [`Inventory 규칙.md`](<Inventory/Inventory 규칙.md>).
- **상태 패널의 계정 경험치는 `Nick Image`를 두르는 원형 진행도다**(2026-09-21 · `Image.fillAmount` · Slider가 아니다).
  처음엔 줄 아래 가로 띠였는데 43px을 위아래로 나누니 재화 줄이 눌려서, **줄을 건드리지 않고 아이콘 안으로** 옮겼다.
  🔴 **고리 스프라이트가 없어 원반 두 장 + 가운데를 덮는 `Nick Icon (임시)`으로 만든다** —
  그 칸을 지우면 진행도가 고리가 아니라 파이 차트가 된다(근거는 [`State 규칙.md`](<State/State 규칙.md>)).
  **남은 특성 포인트는 상태 패널이 아니라 건물 창 특성 정보 영역의 조건 줄**(`Requirement Text`)에 있다 — 43px에 더 넣으면 배치가 깨진다.
  (2026-10-03까지 표 위 `Point Text`에 있었는데, 조건 줄과 같은 숫자가 두 번 나와 걷어냈다.)
- **특성 표의 줄을 씬에 깔지 않는다** — `TraitRowView` 프리팹(칸 `TraitNodeView` 셋)을 찍어 풀로 쓴다(캐릭터 줄과 같은 판단).
- **`xxx Button (1)`~`(3)`(상태 패널)는 아직 열 화면이 없다.** `Screen Buttons` 배열에 넣지 않았고
  **씬에서도 꺼 두었다**(2026-09-21) — 빈 버튼이 줄의 가로 몫을 먹고 있었다.
- **`Title`만 Presenter 없이 캔버스 직속이다.** `#Main Canvas`의 것만 문구가 바뀌고
  (`MainCanvasView.SetTitle`), 인벤토리·길드의 것은 고정이다. 어느 쪽이든 표기는 붙이지 않는다.
- ✅ **`Sell Cart Presenter`로 개명했다 (2026-09-12 · T-049).** 예전 `Information Presenter`는
  아이템 상세를 띄우는 자리였는데 2026-09-04에 판매 목록이 들어와 **이름이 거짓이 된 상태**였다.
  **좌클릭 상세 표시는 이 패널로 돌아오지 않는다** — 칸 정보는 칸에 올리면 뜨는 툴팁으로 갔다
  ([`T-050`](../../../tasks/archive/T-050-칸정보호버.md) · 패널 자리를 다투지 않는 쪽을 골랐다. 씬 변경 없음 — 트리거는 격자가 코드로 붙인다).
- **판매는 자원 탭에서만 된다.** 서버 판매 패킷이 아이템 TID 축이라 캐릭터를 담을 수 없어서,
  격자가 다른 탭의 우클릭을 무시한다 — 근거는 [`Inventory 규칙.md`](<Inventory/Inventory 규칙.md>).
- 🔴 **수량 팝업은 `#Inventory Canvas`에 있다가 `!Overlay Canvas`로 옮겼다 (2026-09-05).**
  열 캔버스는 넷 다 Sorting Order가 **0인 형제**라, 인벤토리 안에 깐 차단막이 다른 열에 닿지 않아
  **확인을 누르기 전인데 상태바·메인·거래 버튼이 눌렸다.** 옮기면서 이름도
  `Amount Input Presenter`로 바꾸고(판매 전용이 아니다) 차단막 겹 하나를 걷어냈다.
  인벤토리는 `UIManager.AskAmount(...)` 한 줄로 부르므로 팝업 참조를 들지 않는다.
- ✅ **Presenter 오브젝트 이름의 낱말을 띄우는 것으로 통일했다 (2026-09-12 · T-049).**
  `AmountInput Presenter`·`GachaResult Presenter` 둘만 붙여 써서 나머지 13개와 어긋나 있었다
  → `Amount Input Presenter`·`Gacha Result Presenter`. **`WorkStation`은 한 낱말인 도메인 용어라**
  `WorkStation List Presenter`처럼 그대로 둔다. 컴포넌트·배선은 건드리지 않았다(이름만 바뀐다).
- **`Sell Mark`·`Assign Mark`는 임시 표시다** (배지 + "판"/"배"). 아이콘 리소스가 생기면 갈아 끼운다.
- **`Lock Mark`**(2026-10-15 · T-137) — 잠긴 캐릭터·장비. 오른쪽 위 (-3,-3) 16px, `Sprites/ui/lock.png`(임시 픽셀 자물쇠 · Highlight 노랑 + 검은 외곽선). 왼쪽 위는 이름 줄이라 오른쪽에 둔다 — `Sell Mark`보다 앞 형제라 `Assign Mark`가 위에 그려진다.
  자리는 같지만 **자원 탭과 캐릭터 탭에서 따로 켜져** 겹치지 않는다.
- **스프라이트·여백을 씬 전체에서 한 번 맞췄다 (2026-09-04).** `Tab`·`Menu`·`Setting`·`Gacha`
  Presenter의 배경이 `null` → `Background`로, `Setting Presenter`의 여백이 `5` → `0`(패널을
  쌓기만 하는 자리)으로 바뀌었다. 기준은 [`UI 규칙.md`](<UI 규칙.md>) 3장의 여백·스프라이트 표다.
- **`WorkStation Select Presenter`는 상태 패널 버튼으로 못 연다.** 슬롯 번호가 있어야 열리는
  화면이라 `Screen Buttons`에 넣을 수 없다 — 목록의 칸 클릭만이 입구다.
- **`WorkStationListPresenter`에 `#region A-2 진단 (임시)`가 남아 있다.** 원인이 확정되면 통째로 지운다.
- **위젯 상단의 `Per Hour Text`·`Total Text`는 씬의 더미 문구가 그대로 보인다.** 산출 정의가
  기획에서 안 정해져 코드가 손대지 않는다 — 참조만 잡혀 있다. 정해지면 `WidgetPresenter`에 연결한다.
- **`WidgetMiniSlotView`의 `Character Image`는 회색 네모다.** 캐릭터 스프라이트가 없어 자리만
  잡아 뒀고, `Harvest Text (TMP)`도 빈 문자열이다. 수확 때는 루트의 `ItemGainEffectView`가 머리 자리에서 아이템 아이콘을 띄운다(2026-10-08).
  `Character Image`에는 `WidgetHeadMotion`이 붙어 일하는 동안 통통 튀고 수확 때 펄쩍 뛴다(`headMotion`으로 연결).

> 씬의 `m_EditorClassIdentifier`에 옛 클래스 이름이 남아 있어도 **문제 없다.**
> 스크립트 연결은 GUID로 이뤄지고, 그 문자열은 다음 씬 저장 때 Unity가 갱신한다.
