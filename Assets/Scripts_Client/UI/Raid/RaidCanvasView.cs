using UnityEngine;

// 레이드 화면 — 3열 폭 전부 × 가운데 띠를 쓰는 화면 (#136 · T-218). 하단 메뉴 [레이드]로 열고, 안쪽 [X]·판 밖 차단막으로 닫는다.
// 마을('OutpostCanvasView')과 같은 틀이다 — '!Overlay Canvas' 안에 있고, 다른 전체 화면과 함께 열리지 않는다('UIManager.ShowRaid').
//
// ■ 열 때마다 상태를 청한다 — 서버가 먼저 보내지 않는다('RaidModel').
public class RaidCanvasView : MonoBehaviour
{
    [CenterHeader("가운데 띠")]
    [SerializeField, Tooltip("레이드 판 — 3열의 가운데 칸과 같은 자리에 맞춘다. 앵커는 화면 전체로 늘려 둔다")]
    private RectTransform body = null!;

    [SerializeField, Tooltip("3열 배치 — 가운데 칸의 위·아래 여백을 여기서 읽는다 (!Horizontal Columns)")]
    private WidgetPositionLayout columnLayout = null!;

    [CenterHeader("안쪽 창")]
    [SerializeField, Tooltip("편성 창 — 떠 있으면 판 밖 차단막이 화면 대신 이 창부터 닫는다")]
    private RaidPartyEditPresenter partyEdit = null!;

    [SerializeField, Tooltip("전투 화면 — 재생 중에는 판 밖을 눌러도 닫히지 않는다")]
    private RaidBattlePresenter battle = null!;

    // 지금 열려 있는가 — 닫히는 중이면 false
    public bool IsOpen => PanelTransition.IsShown(gameObject);

    // 판 밖 차단막을 누르면 닫는다 (Unity 메시지 — 처음 켜질 때 한 번)
    private void Awake()
    {
        this.RequireRef(partyEdit, nameof(partyEdit));
        this.RequireRef(battle,    nameof(battle));

        BackdropClose.Bind(gameObject, OnBackdropClicked);
    }

    // 맨 위 것부터 하나씩 닫는다 — 전투(끝났을 때만) → 편성 창 → 화면.
    private void OnBackdropClicked()
    {
        if (battle.IsOpen)
        {
            // 재생 중 실수로 누른 것에 결과를 놓치면 안 된다 — 결과 창이 떠 있을 때만 닫는다
            if (battle.IsFinished)
            {
                battle.Close();
            }

            return;
        }

        if (partyEdit.IsOpen)
        {
            partyEdit.Close();

            return;
        }

        Services.Get<UIManager>().ShowRaid(false);
    }

    // 화면을 열고 닫는다 (UIManager가 호출). 닫힘은 연출이 끝난 뒤에 꺼진다('PanelTransition').
    public void Show(bool on)
    {
        if (on)
        {
            FitBodyToBand();

            // 지난번에 안쪽 창을 띄운 채 닫혔을 수 있다(로그아웃 등) — 늘 첫 화면부터
            battle.Close();
            partyEdit.Close();

            Services.Get<RaidModel>().RequestStatus();
        }

        PanelTransition.SetActive(gameObject, on, body);
    }

    // 판을 3열의 가운데 칸 자리에 맞춘다 (Show에서 호출) — 'AuctionCanvasView.FitBodyToBand'와 같다.
    private void FitBodyToBand()
    {
        this.RequireRef(body,         nameof(body));
        this.RequireRef(columnLayout, nameof(columnLayout));

        if (!columnLayout.TryGetCenterBandInsets(out float top, out float bottom))
        {
            return; // 배치를 못 읽었으면 저장된 자리 그대로 — 원인은 'WidgetPositionLayout'이 이미 알린다
        }

        body.offsetMin = new Vector2(body.offsetMin.x, bottom);
        body.offsetMax = new Vector2(body.offsetMax.x, -top);
    }
}
