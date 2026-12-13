---
name: unity-editor-ops
description: 유니티 에디터를 조작해야 할 때 연다 — 씬·프리팹·인스펙터·컴포넌트 변경, SO 생성, 플레이 모드·테스트·빌드, 콘솔 확인. 어떤 경로로 실행할지(Unity CLI → MCP → 사람 인계)와, 복구가 불가능해 실행 전 확인이 필요한 작업을 정한다. 코드 파일만 고치고 끝나면 해당 없음.
---

> 최종 업데이트: 2026-12-12 (창에 포커스를 주는 호출 금지 — `GetWindow` 기본값 · `Focus` 대신 `FindObjectsOfTypeAll` + `Repaint`) · 2026-12-06 (창을 앞으로 올리지 않는 플레이 시험 — 게임 창 Play Unfocused · 가상 키보드 · 카메라 렌더 · 결과 파일 대기) · 2026-11-05 (C#은 `unity cmd eval` 우선 · 재컴파일 뒤 씬 더티의 원인과 대처) · 2026-11-02 (AI 에셋 생성을 `unity-ai-assets`로 분리) · 2026-10-03

# 유니티 에디터 작업

> 에디터 조작은 **MCP만 있어도 된다** — 매번 C# 코드를 짜서 실행 도구로
> 컴파일·실행하면 된다. Unity CLI(`com.unity.pipeline`)를 붙이면 그 경로가
> 짧아진다: 에디터 안의 경량 서버에 **사전 등록된 명령을 한 줄로 호출**하고,
> C# 작성은 등록된 명령에 없을 때만 한다.
> 이 문서는 **어느 경로로 실행할지**와 **어디서 멈춰 물어볼지**를 정한다.

> 🔵 **Unity CLI가 없는 프로젝트라면 1·2절은 해당 없다.** 5·6·7절(핸드오프·에디터 동기화·창을 올리지 않는 시험)만 본다.
> 붙었는지는 `unity status`로 확인한다 — 연결된 에디터가 없으면 안 붙은 것이다.

---

## 1. 실행 경로 — 위에서부터 시도한다

| 순위 | 경로 | 쓸 때 |
|------|------|-------|
| ① | `unity cmd <명령>` | **기본.** 등록된 명령에 있으면 무조건 이것 |
| ② | `unity cmd eval` (C#) | ①에 없는 조작일 때 |
| ③ | MCP의 C# 실행 도구 | ②로 안 될 때만 — 예: `eval`이 런타임 필드를 빈 값으로 읽을 때. 쓴 뒤에는 아래 "재컴파일 뒤 씬 더티"의 대처를 한다 |
| ④ | 핸드오프 프롬프트 | ①②③으로 안 되는 것 — 5절 |

**①을 먼저 확인하는 법** — 기억으로 넘겨짚지 말고 찾는다.

```bash
unity list --query prefab      # 이름·설명 검색
unity cmd <명령> --help        # 인수 확인
```

명령 체계 전반은 Unity 공식 `unity-cli` 스킬에 있다
(`unity skill install claude-code`로 설치).

**자주 쓰는 흐름**

```bash
unity cmd editor_status        # 컴파일 중·플레이 중인지 먼저 확인
unity cmd console_status       # compilationFailed / 에러 개수 (로그 파싱 불필요)
unity cmd get_scene_hierarchy
unity cmd create_script  →  recompile  →  recompile_status(폴링)  →  attach_script
unity cmd set_component_properties  →  save_prefab_contents / save_scene
```

> ⚠️ `create_script`로 만든 타입은 **리컴파일 전에는 존재하지 않는다.**
> `recompile` → `recompile_status`가 끝난 뒤에 `attach_script`를 부른다.

### 재컴파일 뒤 씬 더티 — 자동화가 Undo 기록을 남긴 경우

**증상:** 씬을 고치지 않았거나 이미 저장했는데, 재컴파일 뒤 씬 탭에 `*`가 뜬다.

**원인:** `DrivenRectTransformTracker`는 **현재 Undo 그룹에 기록이 있을 때만** 자기 변경도 Undo에 기록한다(`CanRecordModifications`).
재컴파일 때 켜진 Scrollbar·Slider가 핸들 앵커를 다시 쓰면서 이 기록이 씬을 더티로 만든다.
사람이 Hierarchy를 클릭하면 Undo 그룹이 넘어가 조건이 꺼지지만, 입력이 없는 자동화에서는 그대로 남는다.

| 재컴파일 전에 한 일 | 재컴파일 후 `*` |
|---|---|
| MCP의 C# 실행 도구(`Unity_RunCommand`) — 읽기만 해도. 실행 때 `Undo.SetCurrentGroupName`을 부른다 | 뜸 |
| `unity cmd`의 씬 수정 명령 뒤 저장 (`create_gameobject`로 시험) | 뜸 |
| 코드로 `Selection` 변경 · `Undo.SetCurrentGroupName` 호출 | 뜸 |
| `unity cmd`·`eval`의 조회만 · 사람이 Hierarchy 클릭 | 안 뜸 |
| 위 "뜸" 뒤에 사람이 클릭하거나 아래 대처를 함 | 안 뜸 |

플레이 모드 왕복은 Undo 기록이 있어도 `*`를 켜지 않았다(1회 시험).

**대처:** 위 "뜸"에 해당하는 작업을 마치면 재컴파일 전에 Undo 그룹을 넘긴다. 되돌리기 기록은 지워지지 않는다.

```bash
unity cmd eval --code 'UnityEditor.Undo.IncrementCurrentGroup(); return "ok";'
```

- `Undo.ClearAll`은 쓰지 않는다 — 되돌리기 기록이 사라진다.
- 저장 경로(`save_scene` · `eval` · C# 실행 도구 · 에디터 저장)로는 파일 내용이 달라지지 않았다. **더티 자체가 내용 변경은 아니다.**
- ⚠️ 저장 전에는 `git diff --stat`으로 규모를 본다. 씬에 레이아웃 구동 값이 숫자로 들어 있으면 저장 때 0으로 바뀌어 diff가 크게 난다.
- ⚠️ 프리팹 인스턴스가 든 꺼진 Canvas를 편집 모드에서 켰다 끄고 저장하면 프리팹 오버라이드가 대량으로 추가될 수 있고, 다시 저장해도 빠지지 않는다. 그 저장은 되돌린다.

---

## 2. 실행 전 사용자에게 알리고 기다릴 것

**기준은 하나 — 되돌릴 수 있는가.** git·Undo·세션 기록으로 복구되는 작업은 묻지 않고 진행한다.
아래 **복구가 불가능한 것만** 실행 직전에 한 줄로 알리고 답을 기다린다.

| 작업 | 명령 | 왜 |
|------|------|-----|
| AI 에셋 생성 | 에셋 생성 계열 도구 | 쓴 크레딧이 돌아오지 않는다 ([`unity-ai-assets`](../../common/unity-ai-assets/SKILL.md)) |
| git이 추적하지 않는 것을 지우기 | `delete_*` · `remove_*` · `DestroyImmediate` · `AssetDatabase.Delete*` · `File`/`Directory.Delete` 등이 **미추적·미커밋 파일**이나 저장소 밖을 건드릴 때 | 복구할 사본이 없다 |

알릴 때는 **무엇을·왜** 한 줄이면 된다.

> 커밋 안 된 `Foo.prefab`을 지웁니다 — 복구 불가. 진행할까요?

**이 목록 밖은 전부 묻지 않고 진행한다** — 조회, 생성·수정, 리컴파일, 저장, 캡처,
플레이 모드 진입·종료, 테스트, 빌드·빌드 타깃 변경, 베이크, 추적 중인 에셋 삭제,
패키지 제거(`manifest.json`이 git에 있다). 진행했다는 사실은 결과 보고에 적는다.

> 📌 2026-10-03에 좁혔다 — 플레이·테스트·빌드·삭제까지 묻던 동안 에디터 작업마다
> 흐름이 끊겼다. auto 모드로 맡긴 사용자에게는 복구 불가 작업만 물으면 된다.

### `eval`·`run_script`는 그 자체로는 묻지 않는다

**기준은 실행 수단이 아니라 안에서 무엇을 하느냐다.** 등록된 명령으로 안 되는
씬·프리팹 편집은 대부분 임의 C#으로 가게 되는데, 여기에 확인을 걸면
**씬을 한 번 만질 때마다 멈추게 된다.**

| 안에서 하는 일 | 판단 |
|----------------|------|
| 생성·수정·삭제·씬 교체, 플레이·빌드·베이크 호출 — 대상이 git에 있거나 Undo로 돌아오는 것 | **묻지 않는다** |
| 미추적·미커밋 파일이나 저장소 밖을 지우는 것 | **묻는다** — 위 표와 같다 |

> 📌 2026-09-22에 이 조건을 좁혔다. `eval`·`run_script` 전체가 확인 대상이던 동안
> **일상적인 씬 작업마다 확인 요청이 붙어** 작업이 계속 끊겼다.
> 확인은 **되돌릴 수 없는 것**에만 건다.

### 이 절은 설정으로 강제되지 않는다

Claude Code의 `permissions.ask`·PreToolUse 훅의 `ask`·`autoMode.soft_deny`는
**auto 모드에서 사용자에게 도달하지 않는다**(2026-09-20 실측, Claude Code 2.1.278).
프롬프트 없이 그대로 실행된다. 작동하는 것은 `permissions.deny` 하나뿐인데,
그건 **아예 호출을 막는** 것이라 "물어보고 하기"가 되지 않는다.

**그래서 이 표는 순전히 이 문서를 읽은 쪽이 지키는 약속이다.** git이 안전망을 맡는다.

> ⚠️ **모델은 자기 권한 규칙을 지울 수 없다.** `deny`·`allow` 줄을 빼려 하면
> 분류기가 `[Self-Modification]`으로 막는다. 설정 변경이 필요하면 **어느 파일의
> 어느 줄인지 짚어 사용자에게 부탁한다.** `deny`로 막힌 작업도 우회하지 않고 그대로 알린다.

---

## 3. AI 에셋 생성 — 별도 스킬

Unity AI로 리소스를 만들거나 고치면 [`unity-ai-assets`](../../common/unity-ai-assets/SKILL.md)를 연다.
실행 전 동의 · 구독·크레딧 상태 진단 · 리소스별 크레딧 보고가 거기 있다.

---

## 4. 손대기 전에 확인할 것

- **생성물·미러는 직접 고치지 않는다.** 원본에서 고치고 파이프라인을 돌린다.
  무엇이 생성물인지는 프로젝트 `CLAUDE.md`에 있다.
- **새 스크립트·에셋을 만들면 `.meta`가 생겼는지 확인하고 원본과 함께 커밋한다.**
  CLI로 만들었다면 에디터가 이미 만들어 두었다.

---

## 5. 핸드오프 — CLI로도 MCP로도 안 될 때

아래는 여전히 사람이 해야 한다. 이때만 **복사용 프롬프트**를 만든다.

- **시각적 판단** — "이 배치가 보기 좋은가", 애니메이션 느낌, 색감
- **에디터 GUI 전용** — 일부 Project Settings, 패키지 Import 창
- **플레이 중 인터랙션** — 직접 조작해봐야 아는 것
- **AI 에셋 생성이 구독·크레딧 문제로 막힐 때** (`unity-ai-assets`) — 사람이 다른 수단으로 만든다
- **사용자가 직접 하겠다고 한 작업**

### 하지 않을 것

- CLI로 되는 일에 프롬프트를 만들지 않는다. **먼저 `unity list`로 찾아본다.**
- 코드 변경만으로 끝나면 만들지 않는다.
- 사용자가 직접 하는 게 더 빠른 클릭 한두 번은 본문 안내로 충분하다.

### 프롬프트 작성 규칙

1. **복사 편의** — 전체를 코드블록으로 감싼다.
2. **정확한 경로·값** — 대상 파일·오브젝트 경로와 설정할 값을 구체적으로.
3. **전제 설명** — 코드 변경으로 생긴 전제를 함께 적는다.
   (예: "새 int 필드는 직렬화 시 기존 항목에 기본값 0이 들어가므로 직접 지정해야 함")
4. **그래픽 요청** — 저장 폴더와 "기존 에셋 포맷(크기·형태·스타일)에 맞추라"는 지시.
5. **실행 가능 형태** — 한국어로, 작업이 여러 개면 `[1] [2] …` 단계로 구분한다.

### 예시

```
<경로>/XxxSO.asset 의 entries 배열을 편집해줘.
Xxx에 int 필드 duration이 추가되었다 (0=영구, N=N회).
새 필드라 기존 항목에는 기본값 0이 들어가 있으니 직접 지정해야 한다.

[1] "A", "B"의 duration = 1 로 설정
[2] 모든 description을 지속시간이 드러나게 다시 작성
[3] 새 항목 "C"(duration 0) 추가
    - 아이콘은 <아이콘 폴더>에 기존 아이콘과 같은 포맷으로 제작
```

---

## 6. 에디터 동기화 안내

**유니티 밖(IDE·파일 탐색기 등)에서 에셋을 옮기거나 이름을 바꿨을 때**만 답변 말미에 넣는다.
CLI로 조작했다면 에디터가 이미 갱신했으므로 해당 없음.

> ⚠️ **유니티 에디터를 한 번 열어(포커스를 줘) 동기화시킨 뒤 커밋하세요.**
> 밖에서 옮긴 에셋은 Unity가 켜질 때 참조·메타·빌드 세팅을 자동으로 갱신합니다.
> 동기화로 바뀐 `ProjectSettings/` 등의 변경분까지 **함께 커밋**해야
> 경로 어긋남·stash 충돌을 막을 수 있습니다.

> **배경:** 과거에 씬 파일을 유니티 밖에서 `Assets/Scenes/`로 옮긴 뒤
> `EditorBuildSettings.asset`의 경로 갱신을 빼먹고 커밋해, 협업자 커밋과
> 동일한 한 줄 수정이 충돌하며 stash가 발생한 사례가 있었다.

---

## 7. 창을 앞으로 올리지 않고 플레이 시험하기

사용자가 다른 일을 하는 동안 자동화로 플레이 시험을 돌리면, 플레이에 들어갈 때마다 유니티 창이
맨 앞으로 올라와 작업을 가로챈다. **창이 앞에 없어도 시험은 된다** — 아래대로 하면 창은 그대로 두고
입력 · 캡처 · 결과 읽기를 모두 할 수 있다. 알림 · 작업 표시줄 깜빡임 같은 다른 알림 설정은 건드리지 않는다.

### 창이 올라오는 원인 — 게임 창의 "플레이 시작 동작"

게임 창 도구 막대의 플레이 시작 동작(`GameView.m_EnterPlayModeBehavior`)이 기본값 `0 = Play Focused`이면
플레이에 들어갈 때 게임 창에 포커스를 주면서 에디터 창이 앞으로 온다.

| 값 | 뜻 |
|----|----|
| 0 | Play Focused — 기본. 창이 앞으로 온다 |
| 1 | Play Maximized |
| 2 | **Play Unfocused** — 포커스를 주지 않는다. 시험 동안 이 값 |

시험 전에 2로 바꾸고, **끝나면 원래 값(보통 0)으로 되돌린다** — 사람이 직접 플레이할 때는 포커스가 가야 키가 먹는다.

```csharp
var type = System.Type.GetType("UnityEditor.GameView,UnityEditor");
foreach (var view in Resources.FindObjectsOfTypeAll(type))
{
    var so = new SerializedObject(view);
    so.FindProperty("m_EnterPlayModeBehavior").intValue = 2;   // 끝나면 0
    so.ApplyModifiedPropertiesWithoutUndo();
}
```

### ⛔ 창에 포커스를 주는 호출을 쓰지 않는다

플레이 시작 동작을 2로 둬도, **C# 실행 도구에서 창을 여는 호출 하나가 에디터 전체를 앞으로 올린다.**
에디터 창(직접 만든 도구 창 · 인스펙터 등)을 찍거나 다시 그리려고 열 때 특히 걸린다.

| 쓰지 않는다 | 대신 |
|-------------|------|
| `EditorWindow.GetWindow<T>()` (기본값 `focus = true`) | 이미 열린 창을 찾는다 — `Resources.FindObjectsOfTypeAll<T>()` 후 `Repaint()` |
| `window.Focus()` · `Show()` · `ShowUtility()` · 메뉴 실행으로 창 열기(`[MenuItem]`이 `GetWindow`를 부르는 것) | 꼭 열어야 하면 `GetWindow<T>(false, null, false)` — 마지막 인자 `focus = false` |
| 창을 앞으로 가져와서 화면 캡처 | 창 그림이 필요하면 사용자에게 부탁한다 — 시험 결과는 카메라 렌더 · 로그로 본다 |

> 경위 — 플레이 시작 동작을 2로 두는 규칙을 만든 뒤에도 창이 가끔 올라왔다. 도구 창을 확인하려고
> `GetWindow` · `Focus()`를 부른 것이 원인이었다 (2026-12-12).

### 포커스 없이 키 넣기 — 가상 키보드 (Input System)

창이 뒤에 있으면 에디터가 게임 루프를 덜 돌리고, 실제 키보드 입력은 게임 창 포커스를 따른다.
가상 장치를 붙여 상태를 직접 넣는다.

| 단계 | 할 일 |
|------|-------|
| 시작 | `Application.runInBackground = true` · `InputSystem.settings.backgroundBehavior = IgnoreFocus` · `editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView` · `InputSystem.AddDevice<Keyboard>("SimKeyboard")` |
| 매 갱신 (`EditorApplication.update`) | `EditorApplication.QueuePlayerLoopUpdate()` 로 게임 루프를 돌리고 · `Time.frameCount`가 바뀐 프레임에만 `InputSystem.QueueStateEvent(kb, new KeyboardState(눌린 키들))` |
| 끝 | 빈 상태 한 번 · `RemoveDevice` · 두 설정을 기본값(`ResetAndDisableNonBackgroundDevices` · `PointersAndKeyboardsRespectGameViewFocus`)으로 · 구독 해제 |

- ⚠️ **갱신 훅은 스스로 구독을 푼다.** 첫 줄에서 `!EditorApplication.isPlaying` 이거나 장치가 빠졌으면
  `update -= 훅` 하고 나간다. 안 그러면 플레이를 멈춘 뒤에도 훅이 남아 매 갱신 예외를 쏟는다.
- 게임 쪽 객체가 아직 준비되지 않은 프레임(씬 재구성 직후 등)은 건너뛴다 — 준비 여부를 알려 주는 속성을 두면 편하다.

### 화면 확인 — 화면 캡처 대신 카메라 렌더

사용자 화면을 캡처하지 않는다. 카메라를 잠깐 옮겨 렌더 텍스처에 그리고 PNG로 쓴 뒤 되돌린다.

```csharp
cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;   // 위치 · 크기는 찍은 뒤 원래대로
RenderTexture.active = rt; tex.ReadPixels(...); File.WriteAllBytes(path, tex.EncodeToPNG());
```

### 결과 기다리기 — 결과 파일 + 셸 폴링

C# 실행 도구는 훅을 걸고 바로 돌아온다. 훅이 끝날 때 결과를 파일에 쓰고, 셸에서 그 파일을 기다린다.

```bash
for i in $(seq 1 90); do grep -q running out.txt || break; sleep 1; done; cat out.txt
```

- 시작할 때 파일을 **지우지 말고** `running` 한 줄로 **덮어쓴다** — C# 실행 도구 안의 `File.Delete`는
  "User interactions are not supported" 오류로 실행이 멈췄다.
- 재컴파일이 끝났는지는 `Temp/pipeline_recompile_status.json`과 `Library/ScriptAssemblies/Assembly-CSharp.dll`의
  수정 시각으로 본다.

### C# 실행 도구에서 걸리는 것

- 유니티 C#은 9 — 확장 속성 패턴(`{ A.B: x }`)은 컴파일되지 않는다. `{ A: { B: x } }`로 쓴다.
- 플레이 중 스크립트 파일을 고치지 않는다 — 재컴파일이 플레이 상태를 흔든다. 멈춘 뒤 고친다.
