using System;
using System.Collections.Generic;
using System.Globalization;           // 배율 라벨의 소수점(로캘에 따라 쉼표가 되지 않게)
using System.Runtime.InteropServices; // MONITORINFO.cbSize 를 채우는 Marshal.SizeOf
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// 데스크톱 창 제어 핵심 클래스. 타이틀바(+테두리) 표시 · 투명 배경 · 항상 위 · 클릭 스루 ·
// 위치/크기 지정을 담당한다 — Win32 선언은 'DesktopWindow/Win32Native'에 있다.
//
// ⚠️ 실제 Win32 호출은 '#if !UNITY_EDITOR'로 빌드에서만 돈다 — 에디터에서는 값만 바뀌고
// 창은 그대로다.
// 창 정책(크기 프리셋·캔버스 기준 해상도)은 'Managers 규칙.md' 5장,
// Win32 함정(좌표계 뒤집힘·스타일 교체·클릭스루)은 'DesktopWindow 규칙.md' 5장 참조.

// 창을 배치할 6칸 앵커(위치). 'WidgetPosition'과 같은 나열 순서(가로 3 × 세로 2)를 써서
// index%3 = 가로(0=좌,1=중,2=우), index/3 = 세로(0=위,1=아래)로 계산할 수 있다.
// 위젯 위치와 인덱스가 1:1이라 설정에서 드롭다운 하나가 창·위젯 위치를 함께 정한다.
public enum ScreenAnchor
{
    UpperLeft, UpperCenter, UpperRight,
    LowerLeft, LowerCenter, LowerRight,
}

// 창 크기 배율 프리셋. 기준 960x540(16:9)에 배율을 곱한 절대 픽셀이다.
//   X1 = 960x540, X1_25 = 1200x675, X1_5 = 1440x810, X2 = 1920x1080.
//
// 모니터 비례가 아닌 이유와 16:9 유지 규칙은 'Managers 규칙.md' 5장 참조.
//
// ⚠️ 새 항목은 맨 뒤에만 붙인다 — 이 값은 씬과 'PlayerPrefs'에 int로 저장돼 있어, 중간에 끼우면
//   저장값이 조용히 다른 배율을 가리킨다. 드롭다운 표시 순서는 'WindowManager.SizeOrder'가 따로 정한다.
public enum WindowScale
{
    X1,    // 960x540
    X1_25, // 1200x675
    X1_5,  // 1440x810
    X2,    // 1920x1080

    // 작업표시줄에 맞춤 — 위젯 바 높이가 작업표시줄과 같아지는 배율. 고정값이 아니라 런타임에
    // 계산되므로('WindowManager.RecalculateFitScale') 고정 배율('PresetFactor')이 없다.
    //
    // ※ 크기를 감각으로 고르는 프리셋들과 같은 드롭다운에 둔 이유 — 둘은 상호배타다.
    //   맞춤은 크기와 "함께" 고르는 게 아니라 크기 선택을 대체한다. 별도 토글로 두면
    //   "1x + 맞춤" 처럼 성립하지 않는 조합(위젯이 상태 칸을 다 먹는다)을 표현할 수 있게 된다.
    FitTaskbar,

    // ※ 5·6은 한때 X0_75·X0_5였다(T-070 → 너무 작아 2026-09-30 제거). 저장값에 남아 있으면
    //   'Enum.IsDefined'가 걸러 공장값으로 떨어진다. 다음 항목은 7부터 쓴다 — 옛 저장값이 새 배율로 읽히지 않게.
}

public class WindowManager : MonoService<WindowManager>
{
    // ─── 창 크기 기준값 (16:9) ───
    private const int BaseWidth  = 960; // 배율 1x 일 때의 가로
    private const int BaseHeight = 540; // 배율 1x 일 때의 세로

    // CanvasScaler 의 기준 해상도 세로. Match=Height 라 이 값이 캔버스 좌표 ↔ 화면 픽셀 환산의 분모다.
    // ⚠️ 씬의 CanvasScaler 와 같아야 한다 — 어긋나면 '작업표시줄 맞춤' 배율이 그 비율만큼 틀어진다.
    private const float CanvasReferenceHeight = 1080f;

    // 맞춤 배율을 계산하지 못했을 때 대신 쓸 프리셋.
    private const WindowScale FitFallbackScale = WindowScale.X1_25;

    // 크기 드롭다운의 표시 순서 — 작은 것부터, 맞춤은 맨 끝. 드롭다운 인덱스는 이 표의 인덱스다.
    // ⚠️ enum 값 순서(=저장값)와 다르다. 저장은 enum 값으로, 드롭다운은 이 표로 오간다.
    private static readonly WindowScale[] SizeOrder =
    {
        WindowScale.X1, WindowScale.X1_25, WindowScale.X1_5, WindowScale.X2, WindowScale.FitTaskbar,
    };

    // ─── 공장 초기값 (인스펙터) ───
    // ⚠️ 여기 적은 값은 "저장된 설정이 없을 때"만 쓰인다. 사용자가 한 번이라도 토글·드롭다운을
    //   만지면 그 값이 PlayerPrefs에 저장되고, 다음 실행부터는 저장값이 이긴다(WindowSettings 참조).
    [CenterHeader("Window Settings - 저장값이 없을 때 쓸 초기 상태")]
    [SerializeField] private bool         setStartTopmost             = true;                    // 항상 위
    [SerializeField] private bool         setStartTitleBar            = false;                   // OS 타이틀바+테두리 표시(끄면 보더리스 — 창 이동은 캔버스 드래그로). 토글 제거로 이제 이 값이 고정값이다
    [SerializeField] private bool         setStartTransparent         = true;                    // 투명 배경 상태
    [SerializeField] private bool         setStartDynamicClickThrough = true;                    // 동적 클릭 스루: 매 프레임 커서로 자동 On/Off(콘텐츠 위=클릭, 빈 영역=통과)
    [SerializeField] private WindowScale  setStartScale               = WindowScale.X1;          // 창 크기 배율(프리셋 1개 선택)
    [SerializeField] private ScreenAnchor setStartAnchor              = ScreenAnchor.LowerRight; // 창 위치(9분할 앵커 1개 선택)

    // ─── 런타임 상태 ───
    // 6개 설정 전부가 여기 짝을 갖는다. 인스펙터 필드를 직접 읽으면 사용자가 바꾼 값이 무시된다.
    private bool         _isTitleBar;                              // 현재 타이틀바 표시 상태
    private bool         _isTransparent;                           // 현재 투명 배경 상태
    private bool         _isTopmost;                               // 현재 항상 위 상태(창 이동·리사이즈 시 Z순서 유지에 사용)
    private bool         _dynamicClickThrough;                     // 현재 동적 클릭 스루 상태
    private WindowScale  _currentScale  = WindowScale.X1;          // 현재 적용된 크기 배율 프리셋
    private ScreenAnchor _currentAnchor = ScreenAnchor.LowerRight; // 현재 적용된 위치 앵커

    // ─── 작업표시줄 맞춤 ───
    // 창 배율 프리셋과 달리 이 둘은 고정값이 아니라 환경에서 계산된다.
    private float _widgetSlotHeight; // 위젯 칸이 캔버스 좌표에서 차지하는 높이(UI가 알려 준다). 0이면 모름
    private float _fitScaleFactor;   // 맞춤이 요구하는 배율. 0이면 계산 불가 → 'FitFallbackScale'로 떨어진다
                                     //   (에디터에서는 'RecalculateFitScale'이 돌지 않아 늘 0이다 — 창 제어와 같은 규칙)

    // ─── 손으로 만든 창 위치 ───
    // 드래그로 옮긴 좌표. 앵커 배치와 배타다 — 이게 있으면 앵커를 무시하고 이 좌표로 되돌린다.
    // 위치·크기 드롭다운을 만지면 버린다('ClearCustomPosition').
    private bool       _hasCustomPosition; // 저장된 좌표가 있는가
    private Vector2Int _customPosition;    // 그 좌표(데스크톱 절대, 외곽 좌상단)

    // 마지막으로 요청한 렌더(클라이언트) 크기. 감시가 이 값과 비교해 되돌린다.
    private Vector2Int _targetClient;
    private bool       _hasTargetClient;

    // ─── 내부 상태 ───
    private Camera? _raycastCamera;                 // 2D 스프라이트 판정용 카메라(Start에서 Camera.main 자동 확보 — 없을 수 있어 nullable)
    private IntPtr  _hWnd           = IntPtr.Zero;  // 제어 대상 창 핸들(HWND). 모든 Win32 호출의 첫 인자.
    private bool    _isClickThrough = false;        // 현재 클릭 스루 상태(중복 호출 방지용 캐시). 매 프레임 바뀌므로 저장하지 않는다.
    private bool    _initialized    = false;        // 초기화 완료 여부

    // 타이틀바 등 "항상 클릭을 받아야 하는" 상황에서 동적 클릭 스루를 잠시 풀도록 하는 내부 플래그
    private bool _forceInteractive = false;

    // 항상 위 재확정 : 작업표시줄(그 자체가 topmost)이 앞으로 오면 우리 창이 topmost 밴드 안에서
    //   뒤로 밀린다. 켜져 있는 동안 주기적으로 맨 앞으로 되돌리기 위한 누적 시간.
    private       float _topmostReassertTimer;
    private const float TopmostReassertInterval = 0.5f; // 초. 짧을수록 즉각적이지만 SetWindowPos 호출이 잦아진다

    // 부팅 직후 창 크기 감시('WatchWindowSize'). 유니티가 저장된 해상도를 늦게 되살리는 경우가 있어
    // 우리 적용이 덮일 수 있다. 그 구간만 짧게 지킨다.
    private const float WatchDuration = 8f;
    private const float WatchInterval = 0.5f;

    // RaycastAll 결과 재사용 버퍼(매 프레임 new 방지 → GC 부담 감소)
    private readonly List<RaycastResult> _raycastResults = new List<RaycastResult>();
    private          int                 _raycastFrame   = -1; // 위 버퍼를 채운 프레임 ('UIHitsUnderCursor')
    private          Vector2             _raycastPosition;      // 그때의 커서 좌표 — 안 움직였으면 몇 프레임 쉰다
    private          PointerEventData?   _raycastPointer;       // 레이캐스트 입력 재사용(매 프레임 new 방지)

    // 커서가 멈춰 있을 때 레이캐스트를 다시 쏘는 간격(프레임). 화면이 커서 밑에서 바뀌는 것만 잡으면 되므로 드물어도 된다.
    private const int StillCursorRaycastInterval = 4;

    // ─── 프로퍼티 ───
    // 현재 설정 게터 — 창 제어 패널이 토글/드롭다운 초기 상태를 맞추는 데 쓴다.
    // 저장에서 복원된 값이므로 "시작값"이 아니라 "지금 값"이다.
    public bool TitleBar            => _isTitleBar;
    public bool Transparent         => _isTransparent;
    public bool Topmost             => _isTopmost;
    public bool DynamicClickThrough => _dynamicClickThrough;
    public int  SizeIndex           => Array.IndexOf(SizeOrder, _currentScale); // 드롭다운 인덱스('SizeOrder')
    public int  AnchorIndex         => (int)_currentAnchor;

    // ──────────────────────────────────────────────
    // Unity 생명주기
    // ──────────────────────────────────────────────

    // 서비스 등록('base.Awake') 후 저장된 설정을 런타임 상태로 읽어 온다.
    // ⚠️ 매니저 중 유일하게 'Awake'에서 초기화한다 — 'SettingPresenter.Start()'가
    // 이 값을 읽기 때문이다. 다른 서비스를 건드리지 않는 순수 값 로드라 안전하다
    // ('Managers 규칙.md' 3장).
    protected override void Awake()
    {
        base.Awake();
        LoadSettings();
    }

    // 창 제어 초기화 (Unity 메시지)
    private void Start()
    {
        if (_raycastCamera == null)
        {
            _raycastCamera = Camera.main;
        }

        // 창 핸들 확보는 타이밍이 중요하므로 프레임을 넘기며 대기한 뒤 초기화한다.
        InitializeWhenReadyAsync(destroyCancellationToken).Forget();
    }

    private void Update()
    {
        // 항상 위 유지 : 작업표시줄 등 다른 topmost 창이 앞으로 오면 밴드 안에서 밀리므로 주기적으로 재확정.
        //   (동적 클릭 스루와 무관하게 돌아야 하니 아래 early-return 앞에 둔다)
        if (_isTopmost && _initialized)
        {
            _topmostReassertTimer += Time.unscaledDeltaTime;
            if (_topmostReassertTimer >= TopmostReassertInterval)
            {
                _topmostReassertTimer = 0f;
                ReassertTopmost();
            }
        }

        // 동적 클릭 스루 : 마우스가 콘텐츠(UI/스프라이트) 위면 클릭을 받고, 빈 영역이면 통과시킨다.
        if (!_dynamicClickThrough || !_initialized)
        {
            return;
        }

        // _forceInteractive(타이틀바 표시 중 등) 또는 콘텐츠 위면 클릭을 받도록 클릭스루를 끈다.
        bool pointerOverContent = _forceInteractive || IsPointerOverContent();
        SetClickThrough(!pointerOverContent);
    }

    #region 초기화

    // 시작 상태를 런타임 상태로 읽어 온다 (Awake에서 호출). 값만 채우고 Win32는 건드리지 않는다 —
    // 실제 적용은 'InitializeWindow'다.
    //
    // ■ 권위 소스 — 에디터=인스펙터 / 빌드=저장값
    // Topmost·크기·위치는 에디터(편집·플레이)에선 인스펙터('setStart*')가 진실이라 저장값을
    // 읽지 않는다. 값을 바꿔 바로 테스트할 수 있고, 옛 실행이 남긴 저장값이 인스펙터를 덮어써
    // "왜 안 바뀌지?"가 되는 것을 막는다('WidgetPositionLayout'과 같은 철학).
    // 빌드(.exe)에선 사용자 저장값('PlayerPrefs')이 진실이라 실행 간 유지된다(없으면 인스펙터 공장값).
    // ⚠️ 트레이드오프: 에디터 플레이 중 UI로 바꾼 값은 종료 시 인스펙터로 리셋된다(공장 기본값 보존) —
    //    지속은 빌드에서만 일어난다.
    private void LoadSettings()
    {
        // 타이틀바·투명·동적 클릭스루는 설정 UI에서 토글을 걷어내 저장값을 읽지 않고 인스펙터 공장값을 고정한다.
        _isTitleBar          = setStartTitleBar;
        _isTransparent       = setStartTransparent;
        _dynamicClickThrough = setStartDynamicClickThrough;

#if UNITY_EDITOR
        // 에디터: 인스펙터가 진실 — 저장값을 읽지 않는다.
        _isTopmost     = setStartTopmost;
        _currentScale  = setStartScale;
        _currentAnchor = setStartAnchor;
#else
        // 빌드: 사용자 저장값이 진실. 없으면(첫 실행) 인스펙터 공장값을 fallback으로 쓴다.
        _isTopmost = WindowSettings.LoadBool(WindowSettings.TopmostKey, setStartTopmost);

        int scale  = WindowSettings.LoadInt(WindowSettings.ScaleKey,  (int)setStartScale);
        int anchor = WindowSettings.LoadInt(WindowSettings.AnchorKey, (int)setStartAnchor);

        // 모르는 배율 값이면 공장값으로 돌린다. 범위 클램프를 쓰지 않는다 — 마지막 enum 값을
        // 상한으로 가정하면 뒤에 붙인 항목이 잘린다(T-070).
        _currentScale  = Enum.IsDefined(typeof(WindowScale), scale) ? (WindowScale)scale : setStartScale;
        _currentAnchor = (ScreenAnchor)MigrateAnchor(anchor);

        // 위젯 칸 높이는 씬 레이아웃에서 나오는 값이라 UI가 알려 줘야 하는데, 그건 설정 패널을
        // 열어야 온다. 이전 실행에서 받아 둔 값을 여기서 되살려 부팅 직후부터 맞춤이 성립하게 한다.
        // (작업표시줄 높이는 지금 다시 재므로 모니터·DPI가 바뀌어도 따라간다)
        _widgetSlotHeight = WindowSettings.LoadFloat(WindowSettings.WidgetSlotHeightKey, 0f);
        RecalculateFitScale();

        // 드래그로 만든 좌표가 있으면 앵커보다 우선한다 — 손으로 맞춘 자리를 그대로 되살린다.
        // 0도 음수도(보조 모니터) 유효한 좌표라 sentinel 을 둘 수 없어 키 존재로 판단한다.
        _hasCustomPosition = WindowSettings.HasKey(WindowSettings.PositionXKey)
                          && WindowSettings.HasKey(WindowSettings.PositionYKey);

        if (_hasCustomPosition)
        {
            _customPosition = new Vector2Int(WindowSettings.LoadInt(WindowSettings.PositionXKey, 0),
                                             WindowSettings.LoadInt(WindowSettings.PositionYKey, 0));
        }
#endif
    }

#if !UNITY_EDITOR
    // 레거시 9분할 앵커 저장값(0~8)을 현재 6칸(0~5)으로 옮긴다. Upper 행(0~2)은 그대로,
    // 옛 Middle(3~5)·Lower(6~8) 행은 모두 새 Lower 행(3~5)으로 접는다.
    // 새 6칸 값에 대해서는 자기 자신을 돌려주므로(멱등) 여러 번 실행해도 안전하다.
    // ※ 저장값을 읽는 빌드에서만 필요하다 — 에디터는 인스펙터 값을 그대로 써서 마이그레이션이 없다('LoadSettings').
    private static int MigrateAnchor(int saved)
    {
        int mapped = saved <= 2 ? saved : saved >= 6 ? saved - 3 : saved;

        return Mathf.Clamp(mapped, 0, (int)ScreenAnchor.LowerRight);
    }
#endif

    // Unity 메인 창이 실제로 생성될 때까지 기다린 뒤 창 제어를 적용한다.
    // - Start() 시점엔 유니티 스플래시/초기화 때문에 GetActiveWindow 가 엉뚱한(또는 빈) 핸들을
    //   반환할 수 있다. 그래서 Process.MainWindowHandle 이 유효(0이 아님)해질 때까지 폴링한다.
    // - 'UniTask.NextFrame' : 매 프레임 한 번씩 끊어가며 대기한다(옛 코루틴의 'yield return null').
    private async UniTask InitializeWhenReadyAsync(CancellationToken ct)
    {
#if !UNITY_EDITOR
        // 프로세스의 메인 창 핸들이 잡힐 때까지 최대 5초 대기 (못 잡으면 GetActiveWindow 로 폴백)
        float timeout = 5f;

        while (timeout > 0f)
        {
            // 현재 실행 중인 프로세스(이 게임)의 메인 윈도우 핸들. 창 생성 전에는 IntPtr.Zero 일 수 있다.
            _hWnd = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
            if (_hWnd != IntPtr.Zero)
            {
                break;
            }
            timeout -= Time.unscaledDeltaTime; // timeScale 영향 안 받는 실제 경과 시간
            await UniTask.NextFrame(ct);       // 다음 프레임까지 대기
        }
        if (_hWnd == IntPtr.Zero)
        {
            _hWnd = Win32Native.GetActiveWindow(); // 폴백
        }

        await UniTask.NextFrame(ct); // 창을 한 프레임 더 안정화시킨 뒤 효과 적용
#else
        await UniTask.CompletedTask; // 에디터는 창 핸들을 기다리지 않는다 — Start 안에서 바로 초기화된다
#endif
        InitializeWindow();
    }

    // 확보된 창 핸들에 현재 상태(타이틀바 → 크기/위치 → 투명 → 항상위 → 클릭스루)를 적용한다.
    // 값은 'LoadSettings'가 이미 채워 뒀다 — 여기선 Win32에 반영만 한다.
    private void InitializeWindow()
    {
#if !UNITY_EDITOR
        LogWindowState("초기화 진입");

        // 타이틀바(+테두리) 표시 여부를 먼저 적용한다(프레임 스타일이 이후 크기 적용에 영향).
        SetTitleBar(_isTitleBar);
        LogWindowState("타이틀바 적용 후");

        // ⚠️ 맞춤 배율을 여기서 다시 계산한다 — 'LoadSettings'는 'Awake'에서 도는데 그땐 아직
        //   '_hWnd'가 없어 'MonitorFromWindow'가 실패하고 주 모니터로 폴백한다. 창이 보조
        //   모니터에 있으면 그 값이 틀리므로, 핸들을 잡은 지금 실제 모니터로 다시 잰다.
        RecalculateFitScale();

        // ⚠️ 'SetWindowSizeByIndex'를 부르지 않는다 — 그건 사용자 조작 경로라 저장된 좌표를
        //   버린다('ClearCustomPosition'). 부팅은 그 좌표를 되살리는 쪽이므로 적용만 직접 한다.
        ApplySizeAndPosition(_currentScale, _currentAnchor);
        LogWindowState("크기·위치 적용 후");

        SetTransparent(_isTransparent);
        SetTopmost(_isTopmost);
        SetClickThrough(false); // 정적 클릭스루 시작값은 동적 클릭스루가 있으면 무의미 → 클릭 받는 상태로 시작(동적ON이면 Update가 관리)

        LogWindowState("초기화 완료");
        WatchWindowSizeAsync(destroyCancellationToken).Forget();
#endif
        _initialized = true;
    }

#if !UNITY_EDITOR
    // ── 진단 로그 (창 크기·위치 어긋남 추적) ───────────────────────────────────
    // 빌드에서만 돈다. 결과는 Player.log 에 쌓인다 —
    //   %USERPROFILE%\AppData\LocalLow\<회사>\<제품>\Player.log
    private void LogWindowState(string phase)
    {
        Win32Native.GetWindowRect(_hWnd, out Win32Native.RECT w);
        Win32Native.GetClientRect(_hWnd, out Win32Native.RECT c);

        uint style   = Win32Native.GetWindowLong(_hWnd, Win32Native.GWL_STYLE);
        uint exStyle = Win32Native.GetWindowLong(_hWnd, Win32Native.GWL_EXSTYLE);

        ClientLogger.Info(ClientLogger.Window,
            $"[{phase}] 외곽=({w.left},{w.top})-({w.right},{w.bottom}) {w.right - w.left}x{w.bottom - w.top}" +
            $" · 클라={c.right - c.left}x{c.bottom - c.top} · Screen={Screen.width}x{Screen.height}" +
            $" · style=0x{style:X8} ex=0x{exStyle:X8} · 타이틀바={_isTitleBar}" +
            $" · 배율={_currentScale} 맞춤={_fitScaleFactor:F4} 위젯칸={_widgetSlotHeight:F1}" +
            $" · 좌표={_hasCustomPosition}({_customPosition.x},{_customPosition.y})");
    }

    // 초기화 뒤 창 크기를 잠시 감시하며, 우리가 요청한 렌더 크기에서 벗어나 있으면 되돌린다.
    //
    // 🔴 왜 필요한가 — 창 크기를 정하는 주체가 우리만이 아니다. 유니티 플레이어도 이전 실행의
    //   해상도('Screenmanager Resolution ...')를 되살리는데, 그 시점이 우리 적용보다 늦을 수 있다.
    //   늦게 덮이면 잘못된 크기가 종료 시 다시 저장되어 다음 실행으로 이어진다 —
    //   **스스로 재생산되는 고장**이라 한 번 어긋나면 재빌드로도 풀리지 않는다.
    // ※ 감시는 부팅 직후 짧게만 돈다. 사용자가 창 크기를 바꿀 수단이 없으므로(리사이즈 비트 제거)
    //   이후에 크기가 달라지는 정상 경로는 없다.
    private async UniTask WatchWindowSizeAsync(CancellationToken ct)
    {
        float elapsed = 0f;

        while (elapsed < WatchDuration)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(WatchInterval), ignoreTimeScale: true, cancellationToken: ct);
            elapsed += WatchInterval;

            LogWindowState($"감시 +{elapsed:0.0}s");

            if (!_hasTargetClient || !Win32Native.GetClientRect(_hWnd, out Win32Native.RECT c))
            {
                continue;
            }

            int w = c.right - c.left;
            int h = c.bottom - c.top;

            if (w == _targetClient.x && h == _targetClient.y)
            {
                continue;
            }

            ClientLogger.Warn(ClientLogger.Window,
                $"창 크기가 밖에서 바뀌었다 — 실제 {w}x{h} ≠ 요청 {_targetClient.x}x{_targetClient.y}. 되돌린다");

            ApplySizeAndPosition(_currentScale, _currentAnchor);
        }
    }
#endif

    #endregion

    #region 창 상태 제어 (타이틀바 · 투명 · 항상위 · 클릭스루)

    // OS 타이틀바+테두리를 켜고 끈다.
    // - show=true  : 타이틀바(WS_CAPTION)+시스템 메뉴(WS_SYSMENU)만 켠다. 이 타이틀바를 잡고 창을 이동할 수 있다.
    //                ※ 리사이즈용 WS_THICKFRAME / 최대화 WS_MAXIMIZEBOX 는 넣지 않아 가장자리 드래그로 크기 조절 불가.
    // - show=false : 타이틀바/테두리 비트를 모두 제거하고 WS_POPUP 으로 만든다(보더리스).
    public void SetTitleBar(bool show)
    {
        _isTitleBar = show;
        // ※ 저장하지 않는다 — 타이틀바·투명·동적 클릭스루는 UI 토글을 걷어낸 고정 설정이라 'LoadSettings'가
        //   저장값을 읽지 않는다(인스펙터 'setStart*' 고정). 쓰기만 남기면 읽히지 않는 죽은 값이 된다.
        //   재활성화하려면 여기 저장('SaveBool')과 'LoadSettings' 읽기를 함께 되살린다.

        // 타이틀바가 켜지면 그 바를 잡아야 하므로 동적 클릭 스루를 잠시 풀도록 강제한다.
        _forceInteractive = show;
#if !UNITY_EDITOR
        // 기존 스타일을 읽어와 관련 비트만 켜고 끈다.
        //   ※ 통째로 덮어쓰면 WS_CLIPCHILDREN 등 Unity가 필요로 하는 필수 비트까지 사라져
        //     창이 깨질 수 있으므로 "비트만 조작" 방식을 쓴다.
        uint style = Win32Native.GetWindowLong(_hWnd, Win32Native.GWL_STYLE);

        // 어느 경우든 리사이즈/최대화/최소화 관련 비트는 항상 제거(사용자 리사이즈 차단).
        style &= ~(Win32Native.WS_CAPTION | Win32Native.WS_THICKFRAME
                 | Win32Native.WS_MINIMIZEBOX | Win32Native.WS_MAXIMIZEBOX | Win32Native.WS_SYSMENU
                 | Win32Native.WS_POPUP);

        if (show)
        {
            style |= Win32Native.WS_CAPTION | Win32Native.WS_SYSMENU | Win32Native.WS_VISIBLE; // 타이틀바+시스템 메뉴(이동 O, 리사이즈 X)
        }
        else
        {
            style |= Win32Native.WS_POPUP | Win32Native.WS_VISIBLE;                             // 보더리스
        }

        Win32Native.SetWindowLong(_hWnd, Win32Native.GWL_STYLE, style);

        // ⚠️ SetWindowLong 만으로는 변경이 화면에 반영되지 않는다.
        //    SWP_FRAMECHANGED 로 비클라이언트 영역(프레임)을 강제 재계산해야 실제로 적용된다.
        uint flags = Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOZORDER
                   | Win32Native.SWP_FRAMECHANGED | Win32Native.SWP_SHOWWINDOW;
        Win32Native.SetWindowPos(_hWnd, IntPtr.Zero, 0, 0, 0, 0, flags);

        // ⚠️ 위 호출은 'SWP_NOSIZE'라 외곽 크기를 그대로 둔다 — 프레임 두께만 바뀌므로
        //   그만큼 클라이언트(렌더) 영역이 늘거나 줄어 16:9가 깨진다. 캔버스가 그 폭으로
        //   레이아웃을 한 번 계산하면 3열 폭이 어긋난 채 굳는다 (A-1 버그).
        //   → 스타일이 바뀐 직후 크기·위치를 다시 적용해 렌더 영역과 앵커를 되돌린다.
        ApplySizeAndPosition(_currentScale, _currentAnchor);

        // 프레임 재계산으로 DWM 투명 확장이 풀릴 수 있어, 투명 상태면 다시 적용한다.
        // ⚠️ 인스펙터의 공장 초기값이 아니라 현재 상태를 봐야 한다 — 사용자가 투명을 끈 뒤
        //   타이틀바를 토글하면 껐던 투명이 되살아난다.
        if (_isTransparent)
        {
            SetTransparent(true);
        }
#endif
    }

    // 투명 배경 On/Off — DWM 프레임(유리)을 클라이언트 영역 전체로 확장/해제한다.
    public void SetTransparent(bool enable)
    {
        _isTransparent = enable; // 저장하지 않는다 — 고정 설정(SetTitleBar 주석 참조)
#if !UNITY_EDITOR
        // 각 변 -1 : DWM 프레임(유리 영역)을 창 전체로 확장한다.
        //   → 카메라가 알파 0으로 클리어한 영역이 그대로 투명해져 바탕화면이 비친다.
        //   끌 때는 0 으로 주어 확장을 해제한다.
        Win32Native.MARGINS margins = new Win32Native.MARGINS
        {
            leftWidth    = enable ? -1 : 0,
            rightWidth   = enable ? -1 : 0,
            topHeight    = enable ? -1 : 0,
            bottomHeight = enable ? -1 : 0
        };
        Win32Native.DwmExtendFrameIntoClientArea(_hWnd, ref margins);
#endif
    }

    // 항상 위 On/Off — Z순서를 HWND_TOPMOST/HWND_NOTOPMOST 로 바꾼다(위치·크기는 유지).
    public void SetTopmost(bool enable)
    {
        _isTopmost            = enable; // 창 이동·리사이즈가 Z순서를 유지하도록 상태 저장
        _topmostReassertTimer = 0f;     // 방금 확정했으니 재확정 주기를 처음부터
        WindowSettings.SaveBool(WindowSettings.TopmostKey, enable);
#if !UNITY_EDITOR
        // hWndInsertAfter 에 HWND_TOPMOST/HWND_NOTOPMOST 를 주어 Z순서만 바꾼다.
        //   SWP_NOMOVE|SWP_NOSIZE 로 위치·크기는 건드리지 않는다.
        IntPtr insertAfter = enable ? Win32Native.HWND_TOPMOST : Win32Native.HWND_NOTOPMOST;
        uint   flags       = Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_SHOWWINDOW;
        Win32Native.SetWindowPos(_hWnd, insertAfter, 0, 0, 0, 0, flags);

        // 항상 위를 끈 순간 '작업표시줄 맞춤' 이하 크기 창이 작업표시줄에 겹쳐 있었다면 그 위로 올린다('AvoidTaskbar').
        // 손으로 만든 자리였으면 올라간 좌표를 새 자리로 저장한다 — 다음 실행에서 다시 묻히지 않게. 왜 올렸는지는 팝업으로 알린다.
        if (ClampIntoMonitor())
        {
            if (_hasCustomPosition)
            {
                SaveCurrentPosition("항상 위 끔 → 작업표시줄 위로");
            }

            // 부팅 중(저장값 적용)에는 사용자가 한 일이 아니므로 알리지 않는다.
            if (_initialized)
            {
                NotifyTaskbarAvoided();
            }
        }
#endif
    }

    // 항상 위를 다시 확정한다 — Z순서만 topmost 밴드 맨 앞으로 되돌린다(작업표시줄에 가려지지 않게).
    // 위치·크기·포커스는 건드리지 않는다('SWP_NOACTIVATE' 로 활성 창을 뺏지 않음).
    // Update 의 주기 재확정과 포커스 상실 시 호출된다.
    private void ReassertTopmost()
    {
#if !UNITY_EDITOR
        if (_hWnd == IntPtr.Zero)
        {
            return;
        }

        uint flags = Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOACTIVATE;
        Win32Native.SetWindowPos(_hWnd, Win32Native.HWND_TOPMOST, 0, 0, 0, 0, flags);
#endif
    }

    // 포커스를 잃는 순간(다른 창이 앞으로 옴) 항상 위면 즉시 재확정한다 — 주기(0.5초)를 기다리지 않고
    // 바로 작업표시줄·다른 창 위로 되돌린다. 'NOACTIVATE' 라 포커스를 도로 뺏지는 않는다. (Unity 메시지)
    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && _isTopmost && _initialized)
        {
            ReassertTopmost();
        }
    }

    // 클릭 스루 On/Off — WS_EX_TRANSPARENT 로 빈 영역 입력을 뒤 창으로 통과시킨다.
    // ⚠️ 저장하지 않는다. 동적 클릭 스루가 켜져 있으면 Update가 커서 위치에 따라
    // 매 프레임 이 값을 뒤집는다 — 저장할 "사용자 설정"이 아니라 순간 상태다.
    public void SetClickThrough(bool enable)
    {
        if (enable == _isClickThrough)
        {
            return; // 상태가 같으면 불필요한 Win32 호출 생략(Update 에서 매 프레임 불릴 수 있으므로 중요)
        }

        _isClickThrough = enable;
#if !UNITY_EDITOR
        // 확장 스타일을 읽어와 WS_EX_TRANSPARENT 비트를 켜고 끈다.
        uint exStyle = Win32Native.GetWindowLong(_hWnd, Win32Native.GWL_EXSTYLE);

        if (enable)
        {
            // WS_EX_TRANSPARENT : 마우스 입력을 이 창이 받지 않고 뒤 창으로 통과시킨다.
            // WS_EX_LAYERED 도 함께 켠다(전제 플래그).
            // ⚠️ SetLayeredWindowAttributes 는 호출하지 않는다 — 호출하면 DWM per-pixel
            //    투명(DwmExtendFrameIntoClientArea)이 균일 알파 모드로 덮여 창이 검게 변한다.
            exStyle |= Win32Native.WS_EX_LAYERED | Win32Native.WS_EX_TRANSPARENT;
            Win32Native.SetWindowLong(_hWnd, Win32Native.GWL_EXSTYLE, exStyle);
        }
        else
        {
            // 입력 통과 플래그만 제거 → 창이 다시 클릭을 받는다. (WS_EX_LAYERED 는 유지)
            exStyle &= ~Win32Native.WS_EX_TRANSPARENT;
            Win32Native.SetWindowLong(_hWnd, Win32Native.GWL_EXSTYLE, exStyle);
        }
#endif
    }

    // 동적 클릭 스루(마우스 위치 자동 판정)를 켜고 끈다.(디버그 패널 토글에서 호출)
    public void SetDynamicClickThrough(bool value)
    {
        _dynamicClickThrough = value; // 저장하지 않는다 — 고정 설정(SetTitleBar 주석 참조)
    }

    #endregion

    #region 위치 · 크기

    // 크기 드롭다운 옵션 라벨을 'SizeOrder' 순서대로 만든다 — 프리셋 4개(작은 것부터) + '작업표시줄 맞춤'.
    public List<string> GetSizeLabels()
    {
        var labels = new List<string>(SizeOrder.Length);

        foreach (WindowScale scale in SizeOrder)
        {
            labels.Add(scale == WindowScale.FitTaskbar
                           ? FitTaskbarLabel()
                           : PresetFactor(scale).ToString("0.##", CultureInfo.InvariantCulture) + "x");
        }

        return labels;
    }

    // '작업표시줄 맞춤' 항목의 라벨. 계산이 됐으면 그 배율을 함께 보여 준다 —
    // 이 값은 환경(작업표시줄 높이 · 위젯 비율)마다 달라서, 사용자가 자기가 무엇을 고른 것인지
    // 볼 수 있어야 한다. 계산이 안 된 상태면 배율 없이 이름만 내놓는다.
    private string FitTaskbarLabel()
    {
        return _fitScaleFactor > 0f
            ? Lang.Format("UI.Setting.FitTaskbarWithScale", _fitScaleFactor.ToString("0.00", CultureInfo.InvariantCulture))
            : Lang.Get("UI.Setting.FitTaskbar");
    }

    // 위치 드롭다운 옵션 라벨(6칸)을 ScreenAnchor enum 순서대로 만든다.
    public List<string> GetAnchorLabels() => new List<string>
    {
        Lang.Get("UI.Setting.UpperLeft"), Lang.Get("UI.Setting.UpperCenter"), Lang.Get("UI.Setting.UpperRight"),
        Lang.Get("UI.Setting.LowerLeft"), Lang.Get("UI.Setting.LowerCenter"), Lang.Get("UI.Setting.LowerRight"),
    };

    // 크기 프리셋을 인덱스로 적용한다(드롭다운 onValueChanged / 시작 초기화에서 호출).
    // 크기·위치를 하나의 기준 모니터로 원자 적용한다('ApplySizeAndPosition').
    // ⚠️ 'Screen.SetResolution'과 캔버스 기준 해상도 변경을 쓰지 않는다 —
    // 둘 다 창 제어를 망가뜨린다 ('Managers 규칙.md' 5장).
    // ⚠️ 'index'는 enum 값이 아니라 드롭다운 인덱스('SizeOrder')다.
    public void SetWindowSizeByIndex(int index)
    {
        _currentScale = SizeOrder[Mathf.Clamp(index, 0, SizeOrder.Length - 1)];
        WindowSettings.SaveInt(WindowSettings.ScaleKey, (int)_currentScale);
        ClearCustomPosition(); // 드롭다운으로 고른 순간 손으로 만든 자리는 무효다
#if !UNITY_EDITOR
        ApplySizeAndPosition(_currentScale, _currentAnchor);
#endif
    }

    // 위젯 칸이 캔버스 좌표에서 차지하는 높이를 UI에게서 받아 둔다 ('SettingPresenter'가 알려 준다).
    // '작업표시줄 맞춤' 배율의 분모라, 이 값이 없으면 맞춤이 계산되지 않는다.
    //
    // ⚠️ 값을 "받는" 형태인 이유 — 여기서 직접 읽으려면 UI 계층을 알아야 해서
    //   Managers → UI 실행 의존이 생긴다. 그 방향은 만들지 않는다.
    // ※ 저장까지 하는 이유는 부팅 때문이다 — 설정 패널을 한 번도 열지 않아도 이전 실행에서
    //   받아 둔 값으로 맞춤을 계산할 수 있다('WindowSettings.WidgetSlotHeightKey').
    public void SetWidgetSlotHeight(float canvasHeight)
    {
        if (canvasHeight <= 0f || Mathf.Approximately(canvasHeight, _widgetSlotHeight))
        {
            return;
        }

#if !UNITY_EDITOR
        ClientLogger.Info(ClientLogger.Window,
            $"UI가 알려준 위젯칸 높이 {canvasHeight:F1} (직전 {_widgetSlotHeight:F1})");
#endif
        _widgetSlotHeight = canvasHeight;
        WindowSettings.SaveFloat(WindowSettings.WidgetSlotHeightKey, canvasHeight);
#if !UNITY_EDITOR
        RecalculateFitScale();

        // 지금 맞춤을 쓰고 있었다면 새 근거로 창을 다시 맞춘다(위젯 비율을 조정한 직후가 이 경우다).
        if (_currentScale == WindowScale.FitTaskbar)
        {
            ApplySizeAndPosition(_currentScale, _currentAnchor);
        }
#endif
    }

#if !UNITY_EDITOR
    // 위젯 바 높이가 작업표시줄과 같아지는 창 배율을 계산해 '_fitScaleFactor'에 담는다.
    // 계산할 수 없으면 0을 넣어 'ScaleFactorOf'가 프리셋으로 떨어지게 한다.
    //
    // ■ 식
    //   캔버스가 Match=Height 라 위젯의 화면 픽셀 높이 = 위젯칸높이 × 클라이언트높이 / 1080 이다.
    //   이것이 작업표시줄 높이 T와 같아지는 클라이언트 높이를 역산하고 기준 540으로 나눈다.
    //     클라이언트높이 = 1080 × T / 위젯칸높이   ·   배율 = 클라이언트높이 / 540
    //
    // ⚠️ 프리셋과 달리 이 값은 환경마다 다르다 — 작업표시줄 높이가 OS(11=48 · 10=40 논리px)·DPI
    //   배율·사용자 설정에 따라 달라진다. 그래서 상수로 굳히지 않고 실행할 때마다 다시 계산한다.
    private void RecalculateFitScale()
    {
        _fitScaleFactor = 0f;

        if (_widgetSlotHeight <= 0f || !TryGetMonitorRects(out Win32Native.RECT work, out Win32Native.RECT full))
        {
            ClientLogger.Info(ClientLogger.Window,
                $"맞춤 계산 불가 — 위젯칸={_widgetSlotHeight:F1} (0이거나 모니터 조회 실패) → 프리셋 폴백");

            return;
        }

        // 작업표시줄이 좌우에 붙어 있거나 자동 숨김이면 세로 차이가 0이다 — 맞출 대상이 없다.
        int taskbar = (full.bottom - full.top) - (work.bottom - work.top);

        if (taskbar <= 0)
        {
            ClientLogger.Info(ClientLogger.Window,
                $"맞춤 계산 불가 — 작업표시줄 세로 두께 {taskbar} → 프리셋 폴백");

            return;
        }

        float clientHeight = CanvasReferenceHeight * taskbar / _widgetSlotHeight;
        float clientWidth  = clientHeight * BaseWidth / BaseHeight;

        // ⚠️ 작업 영역을 넘으면 'ClampToWorkArea'가 조용히 줄여 버려, 드롭다운은 "맞춤"이라고
        //   말하는데 위젯은 작업표시줄과 어긋나는 상태가 된다. 그럴 바엔 계산 실패로 두고
        //   프리셋으로 떨어뜨린다. 위젯 칸 비중을 크게 줄이면(예: 위젯:상태 = 1:2) 여기 걸린다.
        if (clientHeight > work.bottom - work.top || clientWidth > work.right - work.left)
        {
            ClientLogger.Warn(ClientLogger.UI,
                $"작업표시줄 맞춤이 화면을 넘어 성립하지 않는다 — 필요 {clientWidth:F0}x{clientHeight:F0}, " +
                $"작업 영역 {work.right - work.left}x{work.bottom - work.top}. " +
                "위젯 칸 비중(widgetWeight/stateWeight)을 키우거나 맞춤을 쓰지 않는다.");

            return;
        }

        _fitScaleFactor = clientHeight / BaseHeight;

        ClientLogger.Info(ClientLogger.Window,
            $"맞춤 계산 — 위젯칸={_widgetSlotHeight:F1} 작업표시줄={taskbar}" +
            $" · full=({full.left},{full.top})-({full.right},{full.bottom})" +
            $" work=({work.left},{work.top})-({work.right},{work.bottom})" +
            $" → 클라={clientWidth:F0}x{clientHeight:F0} 배율={_fitScaleFactor:F4}");
    }
#endif

    // 위치 앵커를 인덱스로 적용한다(드롭다운 onValueChanged에서 호출).
    // 크기·위치를 함께 재적용한다 — 위치만 따로 옮기면 이전 크기 적용이 남긴 외곽 오차가
    // 그대로 위치에 실려 어긋날 수 있어, 매번 같은 기준으로 원자 적용한다.
    public void SetAnchorByIndex(int index)
    {
        // 마지막 앵커(LowerRight)를 상한으로 클램프 — 매직 넘버(8) 대신 enum 값 사용
        _currentAnchor = (ScreenAnchor)Mathf.Clamp(index, 0, (int)ScreenAnchor.LowerRight);
        WindowSettings.SaveInt(WindowSettings.AnchorKey, (int)_currentAnchor);
        ClearCustomPosition(); // 드롭다운으로 고른 순간 손으로 만든 자리는 무효다
#if !UNITY_EDITOR
        ApplySizeAndPosition(_currentScale, _currentAnchor);
#endif
    }

    // 창 크기를 공장값('setStartScale')으로 되돌린다 (설정의 [창 크기 복원]).
    // 드롭다운을 고른 것과 같은 경로라 저장·손 좌표 폐기까지 함께 일어난다.
    public void ResetWindowSize()
    {
        SetWindowSizeByIndex(Array.IndexOf(SizeOrder, setStartScale));
    }

    // 창 위치를 공장 앵커('setStartAnchor')로 되돌린다 (설정의 [창 위치 복원]).
    // 드래그로 옮긴 자리도 버린다 — 화면 밖에서 잃어버린 창을 되찾는 용도다.
    // ⚠️ 위젯 위치는 여기서 맞추지 않는다 — 부른 쪽이 'AnchorIndex'로 함께 맞춘다(Managers → UI 의존 금지).
    public void ResetWindowPosition()
    {
        SetAnchorByIndex((int)setStartAnchor);
    }

#if !UNITY_EDITOR
    // 크기와 위치를 하나의 기준 모니터·단일 'SetWindowPos'로 원자 적용한다(A-1 근본 수정).
    //
    // 왜 통합했나 — 예전엔 리사이즈(SWP_NOMOVE)와 이동(SWP_NOSIZE)을 따로 불렀는데,
    //   ① 리사이즈가 좌상단을 고정한 채 창을 키우면 그 과도 상태에서 'MonitorFromWindow' 판정이
    //      다른 모니터로 넘어가 클램프·앵커가 서로 다른 작업 영역을 기준으로 계산됐고,
    //   ② 위치 계산이 외곽 크기를 다시 추정해, 리사이즈의 실측 보정(dx/dy)과 어긋나
    //      오른쪽·아래 앵커가 프레임 두께만큼 넘쳤다.
    // → 작업 영역을 한 번만 고정하고, 실측 보정 시 위치까지 같은 외곽으로 재계산한다.
    //
    // ⚠️ 'SetWindowPos'는 클라이언트가 아니라 외곽 크기를 받는다 — 그대로 넘기면 렌더 영역이
    // 프레임 두께만큼 줄어 16:9가 깨진다('Managers 규칙.md' 5장). 'ClientSizeToOuterSize'로 부풀린다.
    private void ApplySizeAndPosition(WindowScale scale, ScreenAnchor anchor)
    {
        // ① 기준 모니터를 한 번만 고정 — 크기 클램프와 위치 계산이 같은 모니터(작업 영역 wa ·
        //    전체 full)를 쓰게 해 리사이즈 도중 모니터 판정이 바뀌는 것을 막는다. 실패하면 건너뛴다.
        if (!TryGetMonitorRects(out Win32Native.RECT wa, out Win32Native.RECT full))
        {
            return;
        }

        IntPtr after = _isTopmost ? Win32Native.HWND_TOPMOST : Win32Native.HWND_NOTOPMOST;
        uint   flags = Win32Native.SWP_NOACTIVATE | Win32Native.SWP_SHOWWINDOW; // 이동+크기 동시(NOMOVE/NOSIZE 없음)

        // ② 렌더 크기를 기준 작업 영역에 맞춰 16:9 유지 클램프 → ③ 외곽 크기·앵커 좌표 계산 → 원자 적용.
        Vector2Int client = ClampToWorkArea(BaseSize(scale), wa);
        Vector2Int outer  = ClientSizeToOuterSize(client.x, client.y);
        Vector2Int pos    = ResolvePosition(anchor, outer, wa, full);

        ClientLogger.Info(ClientLogger.Window,
            $"적용 요청 — 배율={scale} 앵커={anchor} 클라={client.x}x{client.y} 외곽={outer.x}x{outer.y}" +
            $" pos=({pos.x},{pos.y}) 타이틀바={_isTitleBar}" +
            $" 저장좌표={_hasCustomPosition}({_customPosition.x},{_customPosition.y})" +
            $" wa=({wa.left},{wa.top})-({wa.right},{wa.bottom}) full=({full.left},{full.top})-({full.right},{full.bottom})");

        Win32Native.SetWindowPos(_hWnd, after, pos.x, pos.y, outer.x, outer.y, flags);

        // ④ 실측 보정 — 프레임 두께 추정이 빗나가는 환경(DPI 가상화 등)에서도 렌더 영역이 정확히
        //    client가 되도록 외곽 크기를 실측 차이만큼 보정하고, 위치도 보정된 외곽으로 재계산한다.
        //    크기와 위치가 항상 같은 외곽 값을 공유하므로 오른쪽·아래 앵커가 어긋나지 않는다.
        //
        // ⚠️ 두 번까지 돈다. 예전엔 한 번이었는데, 'GetClientRect'가 방금 건 'SetWindowPos'를 아직
        //   반영하지 않은 값을 돌려주면 dx·dy가 0으로 보여 **어긋난 크기가 그대로 굳었다.**
        //   차이가 0이면 즉시 빠져나오므로 정상 경로에서는 여전히 한 번만 잰다.
        for (int pass = 0; pass < 2; pass++)
        {
            if (!Win32Native.GetClientRect(_hWnd, out Win32Native.RECT actual))
            {
                break;
            }

            int dx = client.x - (actual.right  - actual.left);
            int dy = client.y - (actual.bottom - actual.top);

            ClientLogger.Info(ClientLogger.Window,
                $"실측 {pass}회차 — 실제클라={actual.right - actual.left}x{actual.bottom - actual.top}" +
                $" 목표={client.x}x{client.y} dx={dx} dy={dy}");

            if (dx == 0 && dy == 0)
            {
                break;
            }

            outer = new Vector2Int(outer.x + dx, outer.y + dy);
            pos   = ResolvePosition(anchor, outer, wa, full);
            Win32Native.SetWindowPos(_hWnd, after, pos.x, pos.y, outer.x, outer.y, flags);
        }

        // ⑤ 감시가 비교할 기준을 남긴다 — 우리가 요청한 렌더 크기가 곧 참값이다.
        _targetClient    = client;
        _hasTargetClient = true;

        // ⑥ 손으로 만든 좌표를 썼다면 클램프·보정을 거친 결과로 저장을 갱신한다.
        //    ⚠️ 이게 없으면 창 크기가 달라져 좌표가 잘렸을 때 저장은 낡은 값 그대로라,
        //      다음 실행에서 같은 어긋남을 그대로 반복한다.
        if (_hasCustomPosition && (pos.x != _customPosition.x || pos.y != _customPosition.y))
        {
            _customPosition = pos;
            WindowSettings.SaveInt(WindowSettings.PositionXKey, pos.x);
            WindowSettings.SaveInt(WindowSettings.PositionYKey, pos.y);
        }
    }

    // 9분할 앵커의 외곽 좌상단 좌표를 작업 영역(wa)과 외곽 크기로 계산한다.
    // ⚠️ 클라이언트가 아니라 외곽 크기로 계산한다 — 'SetWindowPos'가 옮기는 게 외곽 사각형이라,
    // 클라이언트 크기로 계산하면 타이틀바가 켜졌을 때 오른쪽·아래 앵커가 프레임 두께만큼 넘친다.
    // 창이 작업 영역보다 커도 좌상단(타이틀바)은 보이도록 안쪽으로 클램프한다.
    private static Vector2Int AnchorPosition(ScreenAnchor anchor, Vector2Int outer, Win32Native.RECT wa)
    {
        int waW = wa.right - wa.left;

        int hi = (int)anchor % 3; // 0=Left 1=Center 2=Right
        int vi = (int)anchor / 3; // 0=Upper 1=Lower

        int x = hi == 0 ? wa.left : hi == 1 ? wa.left + (waW - outer.x) / 2 : wa.right - outer.x;
        int y = vi == 0 ? wa.top  : wa.bottom - outer.y;

        return new Vector2Int(Mathf.Max(wa.left, x), Mathf.Max(wa.top, y));
    }

    // 이번에 창을 놓을 외곽 좌상단 좌표를 정한다 — 손으로 만든 좌표가 있으면 그것을, 없으면 앵커를 쓴다.
    //
    // ⚠️ 커스텀 좌표는 '작업 영역(wa)'이 아니라 '모니터 전체(full)' 안으로 클램프한다.
    //   작업 영역으로 자르면 작업표시줄 위에 겹쳐 둔 배치가 재시작마다 그 높이만큼 위로 밀린다 —
    //   바로 그 버그를 고치려고 만든 길이라 여기서 기준을 바꾸면 원상복귀한다.
    // ※ 클램프를 '지금 창이 있는 모니터' 기준으로 하는 이유 — 부팅 시 유니티가 이전 실행의 위치로
    //   창을 띄워 두므로 대개 맞는 모니터다. 모니터 구성이 바뀌었으면 그 모니터 안으로 당겨진다.
    private Vector2Int ResolvePosition(ScreenAnchor anchor, Vector2Int outer,
                                       Win32Native.RECT wa, Win32Native.RECT full)
    {
        if (!_hasCustomPosition)
        {
            return AnchorPosition(anchor, outer, wa);
        }

        // 창이 모니터보다 크면 하한이 상한을 넘으므로 좌상단을 우선한다(Max로 접는다).
        int x = Mathf.Clamp(_customPosition.x, full.left, Mathf.Max(full.left, full.right - outer.x));
        int y = Mathf.Clamp(_customPosition.y, full.top,  Mathf.Max(full.top,  BottomLimit(wa, full) - outer.y));

        return new Vector2Int(x, y);
    }

    // 창 아랫변이 내려갈 수 있는 한계. 보통은 모니터 끝(작업표시줄 위에 겹쳐 두는 배치 허용)이고,
    // 'AvoidTaskbar'일 때만 작업 영역 끝(작업표시줄 위)이다.
    private int BottomLimit(Win32Native.RECT wa, Win32Native.RECT full) => AvoidTaskbar ? wa.bottom : full.bottom;
#endif

    // 창이 작업표시줄을 침범하지 못하게 할 때인가 — 항상 위를 끄고 '작업표시줄 맞춤' 이하 크기를 쓸 때 (T-099).
    //
    // ■ 왜 이 조합만인가
    //   맞춤이면 위젯 높이가 작업표시줄과 같고, 그보다 작은 배율이면 더 낮다. 항상 위가 꺼져 있으면
    //   작업표시줄(그 자체가 topmost)이 창을 덮는데, 겹친 부분에 위젯이 통째로 들어가
    //   **잡아 올릴 손잡이가 전부 가려진다.**
    //   항상 위가 켜져 있으면 창이 앞에 있고, 맞춤보다 큰 배율이면 가려지지 않은 부분이 남아 겹쳐 두는 배치를 막지 않는다.
    // ※ 맞춤 배율을 계산하지 못했으면(에디터 · 작업표시줄 없음) 비교할 기준이 없어 맞춤 항목만 해당한다.
    private bool AvoidTaskbar => !_isTopmost && FitsInTaskbar(_currentScale);

    // 그 배율의 위젯이 작업표시줄 높이 안에 들어가는가 — 맞춤 자신과 그보다 작은 프리셋.
    private bool FitsInTaskbar(WindowScale scale)
    {
        if (scale == WindowScale.FitTaskbar)
        {
            return true;
        }

        return _fitScaleFactor > 0f && PresetFactor(scale) <= _fitScaleFactor + 0.0001f;
    }

#if !UNITY_EDITOR
    // 작업표시줄에서 창을 밀어낸 이유를 알림 팝업으로 알린다 (드래그 끝 · 항상 위를 끈 순간).
    // 알림 화면('NoticePresenter')이 'ServerWaitManager'만 구독하므로 그 창구를 쓴다 — Managers → UI 의존을 만들지 않는다.
    private void NotifyTaskbarAvoided()
    {
        Services.Get<ServerWaitManager>().RaiseNotice(Lang.Format("UI.Setting.TaskbarAvoided", FitTaskbarLabel()));
    }
#endif

#if !UNITY_EDITOR
    // 원하는 클라이언트 크기를, 그 크기를 얻는 데 필요한 외곽 크기로 바꾼다 ('ApplySizeAndPosition'에서 호출).
    // 현재 스타일과 창이 놓인 모니터의 DPI를 OS에 그대로 물어보므로,
    // 타이틀바 On/Off·배율 100/125/150% 어디서든 렌더 영역이 정확히 요청한 값이 된다.
    // 보더리스(WS_POPUP)면 프레임이 없어 결과가 입력과 같다.
    private Vector2Int ClientSizeToOuterSize(int width, int height)
    {
        // 보더리스면 프레임이 없다 — OS에 묻지 않고 그대로 돌려준다.
        //
        // 🔴 묻지 않는 것이 최적화가 아니라 버그 차단이다. 'GetWindowLong'이 스타일 교체 직후
        //   유니티 기본 스타일(WS_OVERLAPPEDWINDOW)을 돌려주는 순간이 있는데, 그러면 프레임
        //   두께(125% DPI에서 18x47)가 통째로 더해진 외곽이 나온다. 창은 보더리스라 그 외곽이
        //   곧 클라이언트가 되어 렌더 영역이 그만큼 커진다.
        //   타이틀바 상태는 우리가 정하는 값이므로 OS 조회보다 그쪽을 신뢰한다.
        //
        // ⚠️ 이건 예방이지 2026-08-30 증상의 원인이 아니었다 — 이 보호를 넣고도 창은 그대로
        //   1342x792로 떴다. 그 숫자가 프레임 두께와 맞아떨어진 건 유니티가 저장해 둔 해상도가
        //   마침 그 값이었기 때문이다('WatchWindowSize' 주석). 수치 일치를 원인 확정으로 읽지 말 것.
        if (!_isTitleBar)
        {
            return new Vector2Int(width, height);
        }

        var rect = new Win32Native.RECT { left = 0, top = 0, right = width, bottom = height };

        uint style   = Win32Native.GetWindowLong(_hWnd, Win32Native.GWL_STYLE);
        uint exStyle = Win32Native.GetWindowLong(_hWnd, Win32Native.GWL_EXSTYLE);

        try
        {
            // Windows 10 1607+ : 모니터별 DPI를 반영해 프레임 두께를 계산한다.
            uint dpi = Win32Native.GetDpiForWindow(_hWnd);

            if (dpi == 0)
            {
                dpi = 96; // 조회 실패 — 100% 로 간주
            }

            if (!Win32Native.AdjustWindowRectExForDpi(ref rect, style, false, exStyle, dpi))
            {
                return new Vector2Int(width, height);
            }
        }
        catch (EntryPointNotFoundException)
        {
            // 구형 Windows 폴백 — 주 모니터 DPI 기준이라 배율이 섞인 환경에선 약간 어긋날 수 있다.
            if (!Win32Native.AdjustWindowRectEx(ref rect, style, false, exStyle))
            {
                return new Vector2Int(width, height);
            }
        }

        return new Vector2Int(rect.right - rect.left, rect.bottom - rect.top);
    }
#endif

    // 배율 프리셋의 실제 렌더(클라이언트) 픽셀 크기를 구한다. 기준 960x540(16:9)에 배율을 곱한 절대
    // 픽셀이며, 모니터 해상도에 비례시키지 않는다(WindowScale 주석 참조). 작업 영역 클램프는 'ClampToWorkArea'가 따로 한다.
    private Vector2Int BaseSize(WindowScale scale)
    {
        float factor = ScaleFactorOf(scale);

        return new Vector2Int(Mathf.RoundToInt(BaseWidth * factor), Mathf.RoundToInt(BaseHeight * factor));
    }

    // 그 프리셋이 기준 960x540에 곱할 배율. 'FitTaskbar'만 고정값이 없어 따로 답한다
    // — 작업표시줄과 위젯 칸에서 계산되는 값이기 때문이다('RecalculateFitScale').
    // 계산이 안 됐으면(에디터 · 작업표시줄 없음 · 크기 초과) 프리셋 하나로 떨어뜨린다.
    private float ScaleFactorOf(WindowScale scale)
    {
        if (scale != WindowScale.FitTaskbar)
        {
            return PresetFactor(scale);
        }

        return _fitScaleFactor > 0f ? _fitScaleFactor : PresetFactor(FitFallbackScale);
    }

    // 고정 프리셋의 배율. 'FitTaskbar'는 고정값이 없다 — 'ScaleFactorOf'가 따로 답한다.
    private static float PresetFactor(WindowScale scale) => scale switch
    {
        WindowScale.X1    => 1f,
        WindowScale.X1_25 => 1.25f,
        WindowScale.X1_5  => 1.5f,
        WindowScale.X2    => 2f,
        _                 => throw new ArgumentOutOfRangeException(nameof(scale), scale, "고정 배율이 없는 항목"),
    };

    // 창이 작업 영역(작업표시줄 제외)을 넘으면 16:9를 유지한 채 안으로 줄인다. 이미 들어가면 그대로 돌려준다.
    // 가로·세로 중 더 많이 넘치는 쪽 비율 하나로 양쪽을 함께 줄여야 비율이 보존된다
    // — 축마다 따로 상한을 걸면 UI가 찌그러진다. 기준 작업 영역(wa)은 호출부가 한 번 고정해 넘긴다.
    private static Vector2Int ClampToWorkArea(Vector2Int size, Win32Native.RECT wa)
    {
        int waW = wa.right  - wa.left;
        int waH = wa.bottom - wa.top;

        if (waW <= 0 || waH <= 0)
        {
            return size; // 작업 영역이 비정상 — 줄이지 않는다
        }

        float fitRatio = Mathf.Min(1f, (float)waW / size.x, (float)waH / size.y);

        return new Vector2Int(Mathf.RoundToInt(size.x * fitRatio), Mathf.RoundToInt(size.y * fitRatio));
    }

#if !UNITY_EDITOR
    // 창이 실제로 올라가 있는 모니터의 작업 영역(작업표시줄 제외) 사각형을 얻는다.
    private bool TryGetWorkArea(out Win32Native.RECT workArea) => TryGetMonitorRects(out workArea, out _);

    // 창이 놓인 모니터의 작업 영역과 전체 사각형을 한 번의 조회로 함께 얻는다
    // ('MONITORINFO'가 둘을 같이 담아 오므로 나눠 부를 이유가 없다).
    //
    // ⚠️ 두 값은 쓰임이 다르다 — 앵커 배치는 '작업 영역'(작업표시줄을 피해 정돈되게),
    // 드래그 클램프는 '전체'(작업표시줄 위에 겹쳐 두는 배치를 손으로 만들 수 있게).
    //
    // ⚠️ 'SPI_GETWORKAREA'는 주 모니터의 값만 돌려준다 — 듀얼 모니터에서 창을 보조
    // 모니터로 옮기면 위치·클램프 계산이 전부 어긋난다. 그래서 'MonitorFromWindow'로
    // 현재 모니터를 먼저 찾고, 그게 실패할 때만 주 모니터 값으로 폴백한다.
    private bool TryGetMonitorRects(out Win32Native.RECT work, out Win32Native.RECT full)
    {
        IntPtr monitor = Win32Native.MonitorFromWindow(_hWnd, Win32Native.MONITOR_DEFAULTTONEAREST);

        if (monitor != IntPtr.Zero)
        {
            // cbSize 를 구조체 크기로 채워야 호출이 성공한다 — Win32 규약.
            var info = new Win32Native.MONITORINFO { cbSize = Marshal.SizeOf(typeof(Win32Native.MONITORINFO)) };

            if (Win32Native.GetMonitorInfo(monitor, ref info))
            {
                work = info.rcWork;
                full = info.rcMonitor;

                return true;
            }
        }

        // 폴백 — 주 모니터 기준. 전체 사각형은 좌상단이 (0,0)이라 크기만 물어보면 된다.
        full = new Win32Native.RECT
        {
            left   = 0,
            top    = 0,
            right  = Win32Native.GetSystemMetrics(Win32Native.SM_CXSCREEN),
            bottom = Win32Native.GetSystemMetrics(Win32Native.SM_CYSCREEN)
        };
        work = new Win32Native.RECT();

        // 여기서 작업 영역 조회마저 실패하면 두 값 다 신뢰할 수 없다.
        return Win32Native.SystemParametersInfo(Win32Native.SPI_GETWORKAREA, 0, ref work, 0);
    }
#endif

    #endregion

    #region 창 이동 · 종료

    // 캔버스(타이틀바 역할)를 잡아 끌 때 창 이동을 시작한다('WindowDragArea'의 드래그 시작에서 호출).
    // 직접 좌표를 옮기지 않고 OS 이동 루프에 위임한다 — 'ReleaseCapture'로 캡처를 푼 뒤
    // 'WM_SYSCOMMAND(SC_MOVE_HTCAPTION)'을 보내면 "타이틀바를 잡은 것"처럼 동작해
    // 스냅·모니터 간 이동을 OS가 그대로 처리한다(보더리스라도 됨).
    // ⚠️ 이 호출 동안 OS 모달 이동 루프가 돌아 마우스를 놓을 때까지 Unity가 잠깐 멈춘다(정상).
    public void BeginWindowDrag()
    {
#if !UNITY_EDITOR
        if (_hWnd == IntPtr.Zero)
        {
            return;
        }

        Win32Native.ReleaseCapture();
        Win32Native.SendMessage(_hWnd, Win32Native.WM_SYSCOMMAND, Win32Native.SC_MOVE_HTCAPTION, 0);

        // 'SendMessage'는 OS 이동 루프가 끝날 때까지 돌아오지 않는다 — 즉 여기는 마우스를 놓은 뒤다.
        // 창이 화면 아래로 묻힌 채 끝났으면 되올린다. 작업표시줄에서 밀어냈으면 이유를 알린다.
        if (ClampIntoMonitor() && AvoidTaskbar)
        {
            NotifyTaskbarAvoided();
        }

        SaveCurrentPosition();
#endif
    }

#if !UNITY_EDITOR
    // 드래그가 끝난 창이 화면 위아래를 벗어나 있으면 세로만 안으로 되돌린다 ('BeginWindowDrag'에서 호출).
    //
    // 왜 필요한가 — 위쪽은 OS 이동 루프가 알아서 막아 준다(캡션이 화면 위로 못 넘어간다). 하지만
    // 아래쪽은 막지 않아 창이 그대로 묻히고, 되올릴 손잡이까지 같이 묻혀 곤란해진다.
    //
    // ⚠️ 기준은 작업 영역이 아니라 '모니터 전체'다 — 작업표시줄 위에 창을 겹쳐 두는 배치는
    //   의도된 사용이라 막지 않는다. 화면 밖으로 나가는 것만 되돌린다.
    //   **예외는 'AvoidTaskbar'** — 그때는 작업표시줄 위까지만 허용한다(가려져 못 잡는 것을 막는다).
    //   앵커 배치('AnchorPosition')는 그대로 작업 영역 기준이다 — 둘은 목적이 다르다.
    //   여기서 만든 자리는 'SaveCurrentPosition'이 저장해, 다음 실행에서 앵커보다 먼저 쓰인다.
    // ⚠️ 가로는 건드리지 않는다 — 좌우로 걸쳐 두는 것도 의도된 배치다.
    // 옮겼으면 true.
    private bool ClampIntoMonitor()
    {
        // 'GetWindowRect'는 외곽 사각형이라 'SetWindowPos'가 옮기는 대상과 좌표계가 같다
        // → 프레임 두께를 따로 보정할 필요가 없다.
        if (_hWnd == IntPtr.Zero
            || !Win32Native.GetWindowRect(_hWnd, out Win32Native.RECT rect)
            || !TryGetMonitorRects(out Win32Native.RECT wa, out Win32Native.RECT full))
        {
            return false;
        }

        int height = rect.bottom - rect.top;

        // 창이 모니터보다 크면 아래를 맞추다 위가 잘린다 → 그럴 땐 위를 우선한다(maxTop이 full.top으로 접힘).
        int maxTop = Mathf.Max(full.top, BottomLimit(wa, full) - height);
        int y      = Mathf.Clamp(rect.top, full.top, maxTop);

        if (y == rect.top)
        {
            return false; // 이미 안에 있다 — 불필요한 SetWindowPos로 Z순서·프레임을 흔들지 않는다
        }

        IntPtr after = _isTopmost ? Win32Native.HWND_TOPMOST : Win32Native.HWND_NOTOPMOST;
        uint   flags = Win32Native.SWP_NOSIZE | Win32Native.SWP_NOACTIVATE;
        Win32Native.SetWindowPos(_hWnd, after, rect.left, y, 0, 0, flags);

        return true;
    }

    // 지금 창이 있는 자리를 "손으로 만든 위치"로 저장한다 (드래그가 끝난 직후 호출).
    // 다음 실행에서 앵커 대신 이 좌표로 복원되어, 작업표시줄에 맞춰 둔 자리가 그대로 재현된다.
    //
    // ⚠️ 'ClampIntoMonitor' 뒤에 불러야 한다 — 그게 되올린 뒤의 최종 좌표를 저장해야 하고,
    //   클램프가 필요 없어 일찍 빠져나간 경우에도 저장은 되어야 하기 때문이다.
    private void SaveCurrentPosition(string reason = "드래그 끝")
    {
        if (_hWnd == IntPtr.Zero || !Win32Native.GetWindowRect(_hWnd, out Win32Native.RECT rect))
        {
            return;
        }

        _hasCustomPosition = true;
        _customPosition    = new Vector2Int(rect.left, rect.top);

        WindowSettings.SaveInt(WindowSettings.PositionXKey, rect.left);
        WindowSettings.SaveInt(WindowSettings.PositionYKey, rect.top);

        LogWindowState(reason + " → 좌표 저장");
    }
#endif

    // 손으로 만든 위치를 버리고 앵커 배치로 돌아간다 (위치·크기 드롭다운을 만졌을 때).
    //
    // ※ 크기를 바꿀 때도 버리는 이유 — 창 크기가 달라지면 그 좌표는 더 이상 맞는 자리가 아니다.
    //   유지하면 커진 창이 화면 밖으로 밀리는 처리가 또 필요해지고, 사용자는 어차피 다시 끌게 된다.
    //   "크기를 고치면 정돈된 자리로 돌아간다"가 예측하기 쉽다.
    // ⚠️ 부팅 경로에서는 부르면 안 된다 — 'InitializeWindow'가 'SetWindowSizeByIndex'를 쓰지 않고
    //   'ApplySizeAndPosition'을 직접 부르는 이유가 이것이다.
    private void ClearCustomPosition()
    {
        if (!_hasCustomPosition)
        {
            return;
        }

        _hasCustomPosition = false;

        WindowSettings.DeleteKey(WindowSettings.PositionXKey);
        WindowSettings.DeleteKey(WindowSettings.PositionYKey);
    }

    // 앱을 종료한다(종료 버튼에서 호출). 보더리스라 창 'X'가 없어 명시적 출구가 필요하다.
    // ※ ESC 종료는 없앴다(2026-10-11) — 마우스 게임이라 실수로 눌러 꺼지는 일만 생겼다. 출구는 종료 버튼뿐이다.
    // 에디터에서는 Application.Quit이 동작하지 않으므로 플레이 모드를 멈춘다.
    public void QuitApplication()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        LogWindowState("종료 직전");
        Application.Quit();
#endif
    }

    #endregion

    #region 콘텐츠 위 판정 (클릭 스루용)

    // ★ 클릭 스루 ON 상태에선 OS가 마우스 메시지를 창에 안 보내므로,
    //   Unity의 Mouse.current / EventSystem.IsPointerOverGameObject 는 동작하지 않는다.
    //   → Win32 GetCursorPos 로 전역 커서를 직접 폴링해서 판정한다.

    // 커서 밑의 UI 레이캐스트 결과 — 맨 위(가장 앞에 그려진 것)가 [0]이다.
    // 동적 클릭스루 판정과 툴팁('TooltipPresenter')이 함께 읽는다.
    //
    // ■ 프레임당 한 번만 쏘고, 커서가 멈춰 있으면 'StillCursorRaycastInterval' 프레임에 한 번만 쏜다
    // 둘이 각자 쏘면 같은 좌표에 같은 레이캐스트를 두 번 한다 — 상시 실행 앱이라 매 프레임 비용이 곧 생존 조건이다.
    // 먼저 읽는 쪽이 쏘고, 같은 프레임의 다음 읽기는 결과를 그대로 받는다.
    // 레이캐스트 한 번이 0.4ms로 게임 스크립트 중 가장 비쌌다(2026-12-14 프로파일러) — 커서가 움직이면 그 프레임에 바로 쏜다.
    // ⚠️ 돌려주는 목록은 재사용 버퍼다. 붙들어 두지 말고 그 프레임 안에서만 읽는다.
    public IReadOnlyList<RaycastResult> UIHitsUnderCursor
    {
        get
        {
            if (_raycastFrame == Time.frameCount)
            {
                return _raycastResults;
            }

            var position = GetCursorScreenPosition();

            if (CanReuseRaycast(position))
            {
                return _raycastResults;
            }

            _raycastFrame    = Time.frameCount;
            _raycastPosition = position;
            _raycastResults.Clear();

            // 커서 좌표를 직접 넣어 수동 레이캐스트한다 — 보통은 EventSystem이 자동 처리하지만,
            // 클릭스루 중이거나 창에 포커스가 없으면 입력이 안 와 그쪽 호버가 멈춘다.
            if (EventSystem.current != null)
            {
                _raycastPointer          ??= new PointerEventData(EventSystem.current);
                _raycastPointer.position   = position;
                EventSystem.current.RaycastAll(_raycastPointer, _raycastResults);
            }

            return _raycastResults;
        }
    }

    // 지난 결과를 그대로 써도 되는가 — 커서가 그대로이고, 쏜 지 얼마 안 됐고, 걸린 것이 모두 살아 켜져 있을 때.
    // 마지막 조건이 없으면 방금 닫힌 팝업·사라진 칸이 몇 프레임 더 '커서 밑'으로 남는다.
    private bool CanReuseRaycast(Vector2 position)
    {
        if (_raycastFrame < 0 || position != _raycastPosition || Time.frameCount - _raycastFrame >= StillCursorRaycastInterval)
        {
            return false;
        }

        foreach (RaycastResult hit in _raycastResults)
        {
            if (hit.gameObject == null || !hit.gameObject.activeInHierarchy)
            {
                return false;
            }
        }

        return true;
    }

    // 마우스가 콘텐츠(uGUI UI / 2D 스프라이트) 위에 있는지 판정한다. (Update 의 동적 클릭스루에서 호출)
    private bool IsPointerOverContent()
    {
        // 1) uGUI UI 위에 있는지 — UI가 하나라도 걸리면 콘텐츠 위
        if (UIHitsUnderCursor.Count > 0)
        {
            return true;
        }

        // 2) 2D 스프라이트(콜라이더) 위에 있는지 : 스크린 좌표 → 월드 좌표 → Physics2D 점 검사.
        if (_raycastCamera != null)
        {
            Vector3   worldPoint = _raycastCamera.ScreenToWorldPoint(GetCursorScreenPosition());
            Collider2D hit        = Physics2D.OverlapPoint(worldPoint);

            if (hit != null)
            {
                return true;
            }
        }

        return false; // 아무것도 없으면 빈 영역 → 클릭 통과 대상
    }

    // 전역 커서(데스크톱) 좌표를 Unity 화면 좌표(좌하단 0,0)로 변환해 반환한다.
    // 클릭 스루 ON 상태에서도 마우스 위치를 얻기 위함.
    private Vector2 GetCursorScreenPosition()
    {
#if !UNITY_EDITOR
        // 전역 커서 위치와 창의 화면 사각 영역을 모두 얻을 수 있을 때만 변환한다.
        if (_hWnd != IntPtr.Zero
            && Win32Native.GetCursorPos(out Win32Native.POINT cursor)
            && Win32Native.GetWindowRect(_hWnd, out Win32Native.RECT rect))
        {
            // 데스크톱 좌표 → 창 클라이언트 기준 좌표 (보더리스 popup이라 client ≈ window 로 근사)
            float localX = cursor.x - rect.left;
            float localY = cursor.y - rect.top;

            // Win32는 위가 0, Unity는 아래가 0 → Y축 뒤집기
            return new Vector2(localX, Screen.height - localY);
        }
#endif

        // 에디터 / 폴백. 마우스가 없는 환경(원격·터치 전용)이면 Mouse.current 가 null 이라 0을 돌려준다.
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
    }

    #endregion

#if UNITY_EDITOR
    #region 에디터 미리보기 (편집 중 위젯 동기화)

    // 인스펙터에서 창 설정을 바꾸면 편집 중에도 미리보기를 맞춘다 (Unity 메시지, 에디터 전용).
    //
    // 창 자체는 빌드에서만 움직이므로(클래스 remarks) 편집 모드에서 미리볼 수 있는 건 위젯 위치뿐이다 —
    // 'setStartAnchor'를 씬의 'WidgetPositionLayout'에 거울질해 위젯이 즉시 같은 6칸으로 따라오게 한다.
    // 설정 드롭다운 하나가 창·위젯을 함께 몰이하는 런타임 규칙('SettingPresenter')을 편집 모드에서도 재현한다.
    //
    // ⚠️ 순수 에디터 미리보기 글루다 — 런타임 의존이 아니라 'UNITY_EDITOR'로 격리해 Managers→UI 실행
    //    의존을 만들지 않는다. 플레이 중엔 'SettingPresenter'가 몰이하므로 여기선 편집 모드에서만 반영한다.
    private void OnValidate()
    {
        // ⚠️ 걸기 전에 먼저 뗀다. 'OnValidate'는 사람이 인스펙터를 만졌을 때만 오는 콜백이 아니라
        //    씬 로드·도메인 리로드(스크립트 컴파일)·Undo 에도 오므로, 떼지 않으면 큐에 콜백이 쌓인다.
        UnityEditor.EditorApplication.delayCall -= MirrorAnchorToWidgetIfAlive;

        // OnValidate 안에서 다른 오브젝트의 계층을 바꾸면 경고가 나므로 다음 에디터 틱으로 미룬다.
        UnityEditor.EditorApplication.delayCall += MirrorAnchorToWidgetIfAlive;
    }

    // 'setStartAnchor'를 씬의 'WidgetPositionLayout'에 반영한다 (OnValidate의 지연 콜백, 에디터 전용).
    private void MirrorAnchorToWidgetIfAlive()
    {
        // delayCall 사이에 이 오브젝트가 사라졌거나, 플레이가 시작됐으면 하지 않는다.
        if (this == null || Application.isPlaying)
        {
            return;
        }

        var widget = FindFirstObjectByType<WidgetPositionLayout>(FindObjectsInactive.Include);

        if (widget == null)
        {
            return;
        }

        var target = (WidgetPosition)(int)setStartAnchor;

        // ⚠️ 값이 같으면 아무것도 하지 않는다. 'SetDirty'는 값이 정말 바뀌었는지 보지 않고
        //    씬을 더티로 만든다. 무조건 부르면 'OnValidate'가 오는 모든 순간 — 즉 씬을 열거나
        //    스크립트를 고치기만 해도 — 씬에 '*'가 붙는다. 내용은 안 바뀌어 저장해도 diff 가 0이라
        //    원인을 찾기가 특히 어렵다 (2026-08-28에 이걸로 헤맸다).
        if (widget.Position == target)
        {
            return;
        }

        widget.SetPosition(target);                 // 편집 모드 SetPosition은 Apply만, 저장은 안 한다
        UnityEditor.EditorUtility.SetDirty(widget); // 바뀐 위젯 position이 씬에 남도록 더티 표시
    }

    #endregion
#endif
}
