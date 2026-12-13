# CLAUDE.md — 게임 기획 · 데이터

> 최종 업데이트: 2026-12-14 (엑셀 생성물은 커밋하지 않는다 — main 봇이 생성 · T-232) · 2026-11-21 (`generate-tables.sh` — macOS·Linux용 파이프라인 사본 · T-150) · 2026-10-16 (번역을 `Excel/Localization/Loc_<테이블>.xlsx` 파일로 분리 · EN 전부 채움) · 2026-10-16 (다국어 — `lstring` · `Localization.xlsx` — T-135) · 2026-10-12 (예시의 낚시 → 유적 발굴 · 폴더 `fishing/` → `excavation/` — T-142) · 2026-10-08 (문서 사이트가 `DataLog/`도 읽는다 — `/data` · T-132) · 2026-10-07 (검사기 `-Fix`가 한글 문서 이름을 지킨다 — T-090) · 2026-10-07 (플레이어용 설명 `Tooltip` · `{컬럼}` 보간 — T-093) · 2026-10-06 (생성물 줄바꿈 LF 고정 — 생성기 `WriteText` · `.gitattributes`) · 2026-10-01 (창고 → 인벤토리 용어 정리 — T-101) · 2026-09-26 (공용 상수 시트 `Constants.xlsx` — T-085 · 속도 스케일·기준 주기도 시트로)

게임 시스템·콘텐츠·데이터에 닿는 작업에서 참고하는 문서다.
공통 규칙(환경·협업·스킬)은 저장소 루트의 [`CLAUDE.md`](../CLAUDE.md)를 함께 본다.

대상 작업: 채취·퀘스트·특성·아이템·거래·성장곡선·위젯 UI 로직, `GameDesign/Excel` 데이터 변경,
게임 데이터 테이블/패킷/DB 스키마 설계, 기획 문서 수정.
(게임 규칙과 무관한 순수 인프라 작업은 제외)

---

## ⚠️ 착수 전 필독 — 게임기획코어.md

**게임 시스템·콘텐츠에 닿는 작업은 착수 전에
[`design/게임기획코어.md`](design/게임기획코어.md)를 반드시 먼저 읽는다.**

- 이 문서가 게임의 **단일 진입점**이다. 정체성·설계 원칙(P1~P4)·코어 루프·시스템 지도·
  **확정/미확정 현황**을 담는다.
- 게임기획코어를 읽은 뒤, 해당 영역의 **상세 기획안**(`design/<시스템>/README.md`)을 이어서 읽는다.
- **게임기획코어 5장의 "미확정" 항목은 임의로 결정하지 않는다.** 필요하면 사용자에게 먼저 확인한다.
- 절차·예외·문서 갱신 규칙은 [`game-design-reference`](../.claude/skills/common/game-design-reference/SKILL.md) 스킬 참조.

---

## 폴더

| 경로 | 내용 |
|------|------|
| `design/게임기획코어.md` | **게임 기획 최상위 문서** — 게임 작업 착수 전 필독. 정체성·설계 원칙·코어 루프·시스템 지도·확정/미확정 현황 |
| `design/문서관계도.md` | **기획 문서 의존 그래프** — 무엇을 함께 읽고 함께 고치는가. 전파 규칙 + 엑셀·코드 대응표 |
| `design/` | **게임 기획 단일 진실** — 게임기획코어 + 시스템별 상세 기획안(`<시스템>/README.md`) + 1차 산업(`gathering/<산업>/README.md`) + 설계 평가(`기획평가.md`) |
| `design/research/` · `design/proposals/` | **완결된 기록** — 사례조사 2편(각 36KB)과 날짜별 제안 정리. 결정은 이미 게임기획코어·상세 기획안에 반영됐으므로 **평소 열지 않는다.** "그때 왜 그렇게 정했나"를 되짚을 때만 |
| `Excel/` | **게임 데이터 단일 진실** — 기획 데이터 엑셀(`Enum.xlsx`·`Item.xlsx` …). 서버/클라 어느 쪽 폴더에도 속하지 않는 공용 입력 |
| `DataLog/` | (생성) 생성된 `.bytes`를 되읽어 덤프한 JSON. 엑셀 대조·diff 리뷰용 — **직접 수정 금지** |
| `check-doc-graph.ps1` | **문서 그래프 검사기.** 깨진 링크·헤더 블록 불일치·**갱신일 역전**(전파 누락)을 잡는다. 역전 검사는 `최종 업데이트`가 있는 문서(게임기획코어·산업레벨 등)만 — README에는 날짜가 없다 |
| `format-excel.py` | **엑셀 서식 정리.** 모든 시트를 서식 기준(정렬·칠·열 너비)에 맞춘다. 값은 건드리지 않는다 — [`excel-table-creator`](../.claude/skills/common/excel-table-creator/SKILL.md) "서식" |
| `generate-tables.ps1` | **데이터 파이프라인 실행 스크립트.** 입력(엑셀) 옆에 두어 기획자가 그 자리에서 돌린다 |
| `generate-tables.sh` | **같은 파이프라인의 macOS·Linux용 사본** (2026-11-21 · T-150). `Server/sync-protocol-to-unity.sh`를 함께 쓴다. **둘 중 하나를 고치면 다른 하나도 고친다** — 갈리면 생성물이 머신에 따라 달라진다 |
| `web/` | **문서 사이트(Astro).** `tasks/`·`GameDesign/design/`·`DataLog/`(→ `/data` 데이터 뷰어)를 그대로 읽어 정적 사이트로 만든다 — 문서를 복사하지 않는다. 사용법은 [`사이트.md`](web/사이트.md) |

---

## 기획 문서는 "지금 상태"만 담는다 — 이력을 남기지 않는다

**기획이 바뀌면 이전 서술을 지우고 새 내용으로 대체한다.**
취소선(`~~…~~`)·"폐지"·"재정의됨" 같은 변경 이력을 문서에 쌓지 않는다 —
**변경 이력은 git이 갖는다.** 문서가 이력을 겸하면 지금 무엇이 유효한지 읽기 어려워진다.

- 폐지된 시스템은 **항목째 삭제한다.** 지금도 유효한 규칙이 남으면
  (예: "요일 보너스 없음") 긍정문 한 줄로 적는다.
- `게임기획코어.md` 5장 확정/미확정 표에 `❌ 폐지` 행을 쌓지 않는다.

## 기획 문서를 고쳤으면 재귀적으로 전파한다

**기획 문서는 서로 촘촘히 물려 있다**(17개 문서 · 참조 113개).
한 문서만 고치고 끝내면 상위·형제 문서가 낡은 서술로 남는다 —
실제로 `Hunting` enum·아이템 종수·`ItemRarity` 개명이 이렇게 새어 나갔다(2026-08-02 확인).

1. 고친 문서 헤더의 **`> **바뀌면 갱신:**`** 블록에 적힌 문서를 **전부 열어 본다.**
2. 고친 문서가 생기면 **그 문서의 블록을 따라 또 퍼진다** (순환은 방문 표시로 멈춘다).
3. 전체 그래프·전파 규칙·엑셀/코드 대응표는
   [`design/문서관계도.md`](design/문서관계도.md)에 있다.
4. 커밋 전에 검사한다:

```powershell
powershell -File GameDesign/check-doc-graph.ps1 -Changed
```

> **엑셀만 앞서 나가면 "미구현"이 아니라 "오동작"이 된다.** 엑셀 구조를 바꿀 때는
> 그 시트를 읽는 서버 코드를 **같은 작업 단위로** 본다. 코드가 못 따라가면
> `tasks/`에 등록하고 문서에 `❌ 미구현 (일감 T-0XX)`를 적는다.

---

## 게임 데이터 파이프라인

엑셀 하나를 고치고 `GameDesign/generate-tables.ps1`(윈도우) 또는 `./GameDesign/generate-tables.sh`(macOS·Linux)를
돌리면 서버·Unity 양쪽 산출물이 한 번에 갱신된다. **둘은 같은 생성물을 낸다.**

```
GameDesign/Excel/*.xlsx            ← 사람이 편집하는 유일한 원본
        │  [1/2] ExcelGenerator (코드 생성 + 런타임 인메모리 컴파일로 .bytes까지)
        ├─ 정의(.cs)   → Server/GameData/        ─[2/2]→ Assets/Scripts_Server/GameData/
        ├─ 데이터(.bytes) → Server/Shared/Data/   ─[2/2]→ Assets/StreamingAssets/Data/
        └─ 리뷰(.json) → GameDesign/DataLog/
```

- 서버는 `GameData` 프로젝트를 참조하고 `.bytes`를 Content로 bin에 복사받는다.
- Unity는 미러된 `.cs` + StreamingAssets의 `.bytes`를 읽는다. 양쪽 MemoryPack 와이어 포맷이 동일하다.
- 엑셀을 Excel에서 열어 둔 채로 실행하면 파일 잠금으로 즉시 실패한다. 닫고 다시 실행한다.
- **경로는 전부 저장소 루트에서 유도한다.** 어디에 체크아웃하든 동작하도록 절대경로를 박지 않는다.
  ps1은 `$RepoRoot`/`$ServerRoot`/`$UnityRoot`에서, `ExcelGenerator`는 `Program.cs` 상단의
  루트 상대 상수(`ExcelDirRel` 등)에서 조합한다. **프로젝트 폴더 상대(`../GameData`)로 두지 않는다** —
  프로젝트를 옮기면 컴파일은 통과하면서 엉뚱한 위치에 파일을 쓴다.
- **시트 이름 `<테이블명>.<접미사>`는 병합 규약이다** — 베이스 이름이 같은 시트들이
  한 테이블로 합쳐진다(예: `ExcavationBasicTable.Lv1`~`.Lv5` → `ExcavationBasicTable`).
  상세는 [`excel-table-creator`](../.claude/skills/common/excel-table-creator/SKILL.md) 스킬 참조.
- **시트를 지우면 그 테이블의 `.bytes`·`.json`도 자동 삭제된다**(Unity 미러까지 전파).
  생성물을 손으로 지울 필요가 없다.
- **생성물(`.cs`·`.json`)의 줄바꿈은 LF다** — 생성기는 `CodeGenUtil.WriteText`로만 쓰고, `.gitattributes`가 그 경로를 `eol=lf`로 고정한다.
  ⚠️ 생성기에 `File.WriteAllText`를 직접 쓰면 줄바꿈이 섞여, 내용이 같아도 git이 매번 "수정됨"으로 잡는다(2026-10-06 — 윈도우 `autocrlf=true`).
  pull 직후 생성물이 내용 차이 없이 "수정됨"으로 보이면 그 경로를 `git add` 하면 사라진다.

### 엑셀 마커 행 (A열)

| 마커 | 의미 |
|------|------|
| `Type` | `int`·`long`·`float`·`string`·`lstring`(번역 대상 문자열 — 아래 "다국어")·`bool`·`ID`·`eEnum` (+ `[]` 배열은 `,` 구분) |
| `Min`·`Max` | 값 범위 |
| `Default(Null)` | 빈 셀일 때 쓸 값. **비워 두면 "빈 셀 = 오류"**(fail-fast) |
| `Ref` | `대상시트.대상컬럼` — 값이 실재하는지 검사. `?`를 붙이면 빈 셀·`0` 허용 |

> `Default(Null)`에 **`""`(따옴표 두 개)** 를 적으면 빈 문자열이 기본값이 된다.
> 배열 컬럼(`int[]` 등)에 적으면 **빈 배열**이 기본값이다 (2026-09-14).
> 설명·비고처럼 비워 두는 게 정상인 string 컬럼에 쓴다. 이 표기가 없으면 빈 셀은 오류다.

### 공용 상수 — `Constants.xlsx` (2026-09-26)

**클라·서버가 함께 쓰는 단일 값**(인벤토리 칸 수 · 우편함 상한 · 판매가 비율 · 경매 수수료 …)은 `Constants.xlsx`의 `ConstantsTable`에 둔다.

- 컬럼은 `Name` · `Value` · `Description`. **이름이 곧 키**이고 **값은 전부 `long`** — 소수는 천분율 정수로 적고 이름 끝에 `Permille`을 붙인다
- 생성기가 **행 하나마다 속성 하나**를 가진 `GameData.Constants`를 만든다 → 서버·클라가 `Constants.StorageCapacity`로 읽는다
- **행을 지우면 쓰던 코드가 컴파일에서 깨진다.** 이름은 PascalCase 영문 식별자, 중복 금지 — 어기면 파이프라인이 멈춘다
- 넣지 않는 것: enum 원소 수(코드에서 파생) · 이미 자기 시트가 있는 밸런스 표 · 기술 한도(`ChanceScale` · `MinWorkSpeed` · 조회 페이지 크기)
- ⚠️ **`WorkSpeedScale`(1000)·`BaseCycleSeconds`(30)도 여기 있다** (2026-09-26). `WorkSpeedScale`은 모든 `‰` 데이터(속도 특성 `EffectValue` 등)의 분모다 — **바꾸면 그 데이터를 전부 다시 적어야 한다**

### 예약 컬럼 — `Description`

**`Description` 컬럼은 게임 로직에 아무 영향을 주지 않는다.** 기획자가 시트에 남기는 메모다.

- 값을 바꿔도, 통째로 비워도 **동작이 달라지지 않는다.** 서버·클라 어느 쪽도 읽지 않는다.
- 그래서 `Default(Null)`에 `""`를 지정해 **빈 셀을 정상으로 둔다.**
- 생성된 Row 클래스에 `[기획 메모 — 로직에서 읽지 않는다]` 주석이 자동으로 붙는다.

> ⚠️ **로직에 쓰는 수치를 `Description`에 적지 않는다.** 확률·배수 같은 값을 메모로 적어 두면
> 실제 컬럼(`Weight` 등)과 따로 놀다가 조용히 어긋난다. 계산에 쓸 값은 반드시 자기 컬럼을 갖는다.

### 예약 컬럼 — `Tooltip` (플레이어용 설명 · 2026-10-07 T-093)

**화면에 보여 줄 설명은 `Description`이 아니라 `Tooltip`에 쓴다.** 지금 `ItemTable`·`EquipTable`에 있다.
`Default(Null) = ""` — 비워 두면 설명이 없는 것이다.

숫자는 직접 적지 않고 **같은 행의 컬럼을 토큰으로** 부른다. 생성기가 `.bytes`를 만들 때 치환한다:

| 엑셀에 적는 것 | 들어가는 것 |
|---|---|
| `작업속도 +{SpeedAddPermille:permille}` (값 50) | `작업속도 +5%` |
| `{Name} 장착 시` | `목검 장착 시` |
| `{{고정}}` | `{고정}` — 중괄호를 글자로 쓸 때 |

- `{컬럼}` = 값 그대로 · `{컬럼:permille}` = 천분율 → `%` (15 → `1.5%`). 지정자는 이 둘뿐이다
- **같은 행만** 부른다 — 다른 시트 값(큐브의 등급 상승 확률 등)은 못 부른다
- 없는 컬럼 · 모르는 지정자 · 닫히지 않은 `{` · 숫자 아닌 값에 `:permille` → **파이프라인이 멈춘다**(테이블·TID·원문을 찍는다)
- 결과는 `DataLog/*.json`에 치환된 문장으로 찍힌다 — diff로 확인한다
- 다른 테이블에 플레이어용 설명이 필요하면 같은 이름(`Tooltip`)으로 컬럼만 추가하면 보간이 따라온다

### 다국어 — `lstring` · `Excel/Localization/Loc_*.xlsx` (2026-10-16 T-135)

**플레이어에게 보이는 문구 컬럼은 `Type`을 `lstring`으로 적는다.** 데이터 시트에는 지금처럼 **한국어 원문만** 쓴다.
코드에서는 `string` 그대로이고(`row.Name` = KR), 생성기가 값을 번역 파일로 옮긴다.
지금 대상: 아이템·장비·캐릭터·아티팩트·뽑기·산업 레벨·해금·특성의 `Name` · 아이템·장비 `Tooltip` · 우편 템플릿 `Title`·`Body`·`Sender`.

번역은 **`GameDesign/Excel/Localization/` 폴더**에 테이블마다 파일 하나로 둔다. 파일마다 시트 하나(`LocalizationTable`)이고, 모두 테이블 하나(`LocalizationTable`)로 합쳐진다.
파일을 나눈 이유: xlsx는 바이너리라 한 파일이면 어느 시트를 고쳐도 머지가 충돌한다. 이름에 `Loc_`를 붙인 이유: Excel은 이름이 같은 파일 둘을 동시에 못 연다(`Item.xlsx` 원본과 나란히 띄워야 한다).

| 파일 | 누가 쓰나 | 내용 |
|---|---|---|
| `Loc_Item.xlsx` · `Loc_Equip.xlsx` … | **생성기가 파일과 행을 만든다** — 원본 테이블마다 한 파일(키 앞부분 = 이름). 사람은 언어 칸(`EN` …)만 | `Key`(`Item.100061.Name` = 테이블명에서 `Table` 뺀 것 · 첫 컬럼 값 · 컬럼명) · `KR`(원문, 생성기가 덮어씀) · 언어 칸 · `Status` |
| `Loc_UI.xlsx` | 사람이 키까지 | 클라 고정 문구 — 키는 `UI.<화면>.<이름>` |

- **`Status`** — 생성기가 적는다. `⚠️ EN 없음` = 번역 빈 칸 · `🔄 EN` = **원문이 바뀌었다.** 다시 번역한 뒤 **상태 칸을 손으로 지운다**(생성기는 재번역 여부를 모른다 — 지울 때까지 남긴다)
- 원본에서 행을 지우면 그 키는 파일에서도 빠진다(테이블이 통째로 사라지면 그 파일도 지운다). 원문이 빈 셀(빈 `Tooltip`)은 올리지 않는다
- 새 `lstring` 테이블은 파일이 자동으로 생긴다(`Loc_UI.xlsx`를 복사). 내용이 같은 파일은 다시 저장하지 않는다
- 서식: `python GameDesign/format-excel.py Localization/Loc_Item.xlsx` (인자 없이 돌리면 이 폴더도 포함)
- **빈 번역은 KR로 대신하고 경고만 낸다.** 배포용은 `generate-tables.ps1 -LocStrict`(또는 `generate-tables.sh --loc-strict`) — 빈 칸이 하나라도 있으면 멈춘다
- **`Tooltip`은 언어마다 보간한다.** 번역문에도 같은 토큰을 쓴다(`Pay {OpenCostGold} gold …`). `{Name}`은 그 언어의 이름으로 들어간다.
  **토큰이 KR과 다르면 멈춘다**
- 클라는 `Loc.Get(row.NameLocKey)`로 지금 언어(`Loc.Current`) 문구를 읽는다. 없는 키는 키 문자열이 그대로 나온다
- 서버는 문구를 보내지 않는다 — 우편은 `TemplateTid`, 거절은 오류 코드만 보내고 클라가 번역 테이블로 그린다
- **언어 추가** = `Localization/` 모든 파일에 같은 컬럼(예: `JA`)을 하나씩 추가하고 파이프라인을 돌린다. `Language` enum이 따라 늘어난다.
  ⚠️ 생성기가 고쳐야 할 `Loc_*.xlsx`가 Excel에 열려 있으면 저장하지 못해 멈춘다 — 닫고 돌린다

---

## 작업 규칙

- 게임 시스템·콘텐츠 작업은 `design/게임기획코어.md` → 해당 상세 기획안 순으로 먼저 읽는다.
  기획이 확정·변경되면 상세 기획안과 게임기획코어의 확정/미확정 현황을 함께 갱신하고,
  **`문서관계도.md`의 역참조를 따라 재귀적으로 전파한 뒤 `check-doc-graph.ps1 -Changed`로 검사한다.**
- 게임 데이터는 `GameDesign/Excel`의 엑셀에서만 수정한다. 여긴 **공용**이라 서버·클라 모두 편집해도 된다.
  생성물(`Server/GameData`, `Server/Shared/Data`, `GameDesign/DataLog`, Unity 미러)은 직접 고치지 않는다.
- 엑셀을 수정했으면 `GameDesign/generate-tables.ps1`(또는 `.sh`)를 돌려 빌드·테스트하되, **생성물은 커밋하지 않는다** (2026-12-14 · T-232).
  커밋하는 것은 엑셀(`Excel/*.xlsx`)과 번역 파일(`Excel/Localization/Loc_*.xlsx` — 원본이다)뿐이다.
  생성물(`Server/GameData` · `Server/Shared/Data` · `Server/ExcelGenerator/Output` · `GameDesign/DataLog` · `Assets/Scripts_Server/GameData` · `Assets/StreamingAssets/Data`)은
  **작업 트리에 둔 채 커밋에서만 뺀다** — 새 컬럼을 읽는 코드가 로컬에서 컴파일돼야 한다:
  `git add -A -- . ':!Server/GameData' ':!Server/Shared/Data' ':!Server/ExcelGenerator/Output' ':!GameDesign/DataLog' ':!Assets/Scripts_Server/GameData' ':!Assets/StreamingAssets/Data'`
  - main을 머지·pull하기 전에는 생성물 변경을 되돌린다(`git restore -- <위 경로>`) — 봇이 올린 생성물과 겹쳐 git이 멈춘다. 머지한 뒤 파이프라인을 다시 돌린다.
  - main에 엑셀 변경이 들어오면 봇(`.github/workflows/generate-data.yml`)이 생성 → 새 미러 파일의 `.meta`(`make-mirror-meta.sh`) → main에 커밋한다.
  - PR에 생성물이 섞이면 `data-guard.yml`이 실패시킨다. PR의 서버·클라 CI는 빌드 전에 PR의 엑셀로 생성한다.
  - 데이터 변경 리뷰는 PR의 엑셀 diff 대신 로컬 `DataLog/*.json` diff로 확인하고, 바뀐 행을 작업 보고에 적는다.

---

## 이름 규칙 (문서·폴더)

**폴더는 영문, 문서(`.md`) 파일명은 한글이다.** (2026-08-08 변경 — 이전 규칙은 폴더도 한글이었다)

| 대상 | 규칙 | 예 |
|------|------|-----|
| **모든 폴더** | **영문 소문자 · kebab-case** | `GameDesign/design/gathering/farming/`, `tasks/archive/` |
| 기획·설계 `.md` 파일 | **한글** | `게임기획코어.md`, `산업레벨.md`, `요일로테이션.md` |
| 일감 파일 | `T-<3자리>-<한글슬러그>.md` | `T-005-드롭테이블.md` |
| **엑셀 파일 (`.xlsx`)** | **영문 PascalCase** (2026-08-09 변경 — `Drop농사` 등 한글 5개를 개명) | `Item.xlsx`, `DropFarming.xlsx` |
| 문서 안의 링크·경로 | 실제 경로 그대로 (영문 폴더 + 한글 파일) | `[자원채취](gathering/README.md)` |

**폴더를 영문으로 되돌린 이유:** 문서를 웹으로 배포할 때 한글 폴더가
percent-encoding(`진행%20및%20성장`)으로 깨지고, 공백이 섞이면 URL·스크립트 양쪽에서 사고가 난다.
파일명은 사람이 목록에서 찾는 이름이라 한글을 유지한다.

### 폴더 이름 대응 (2026-08-08 개명)

| 옛 이름 | 새 이름 | | 옛 이름 | 새 이름 |
|---------|---------|---|---------|---------|
| `일감/` | `tasks/` | | `자원채취/` | `gathering/` |
| `일감/보관/` | `tasks/archive/` | | `농사/` `벌목/` | `farming/` `logging/` |
| `문서/` | `docs/` | | `사냥/` `채굴/` | `hunting/` `mining/` |
| `Server/문서/` | `Server/docs/` | | `작업슬롯/` | `workslot/` |
| `GameDesign/기획/` | `GameDesign/design/` | | `진행 및 성장/` | `progression/` |
| `아키텍처리뷰/` | `architecture-review/` | | `캐릭터/` `퀘스트/` `특성/` | `character/` `quest/` `trait/` |
| `거래/` `아이템/` | `trade/` `item/` | | `게임UI/` (+`참고 사진/`) | `ui/` (+`references/`) |
| `리서치/` `방향제안/` | `research/` `proposals/` | | `fishing/` (2026-10-12 산업 교체 — T-142) | `excavation/` |

### 그대로 두는 것

| 대상 | 이유 |
|------|------|
| `GameDesign/Excel/` · `GameDesign/DataLog/` | `Server/ExcelGenerator/Program.cs`가 경로를 문자열로 직접 참조 |
| 모든 코드 폴더·소스 파일 (`Assets/`, `Server/`, `.cs` 등) | 빌드·네임스페이스·Unity 규약 |
| `.claude/` 하위 (스킬명·`SKILL.md`·`Agent` 로그) | 스킬 이름은 kebab-case 영문, 로그 파일명은 `YYYY-MM-DD-<kebab-slug>.md` |
| 관례적 파일명 (`README.md`, `CLAUDE.md`) | 표준 관례 |
| **한글 `.md` 파일명** | 개명 대상이 아니다. 문서는 계속 한글로 만든다 |

> 폴더명을 바꾸면 **참조하는 모든 문서의 상대 링크가 깨진다.**
> 이름을 변경했으면 링크를 전수 확인하고(`check-doc-graph.ps1`), `CLAUDE.md`와 관련 스킬 문서의
> 경로도 함께 고친다. 검사기의 `$DesignRoot`·`$ExcludeDirs`처럼 **폴더 이름이 코드에 박힌 곳**도 본다.
> 폴더명을 **이름으로 쓰던 코드**도 같다 — 검사기가 README 문서 이름을 폴더명에서 뽑아, 개명 뒤 `-Fix`가 블록 19개를 `trade`·`gathering` 같은 영문으로 덮어썼다(T-090 · 지금은 블록에 적힌 한글 이름을 따른다).

---

## 관련 스킬

| 스킬 | 경로 | 내용 |
|------|------|------|
| `game-design-reference` | [`.claude/skills/common/game-design-reference/SKILL.md`](../.claude/skills/common/game-design-reference/SKILL.md) | 게임 작업 **착수 전** `게임기획코어.md` + 상세 기획안 필독 |
| `excel-table-creator` | [`.claude/skills/common/excel-table-creator/SKILL.md`](../.claude/skills/common/excel-table-creator/SKILL.md) | 게임 데이터 엑셀 시트·컬럼 작성 규칙 (TID 필수·마커 행·`Ref`) |
