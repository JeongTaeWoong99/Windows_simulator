using UnityEngine;

// 체력 막대 — 앞 막대는 바로 줄고, 뒤 막대(잔상)가 따라 줄어 방금 얼마를 맞았는지 보인다.
// 'Slider'를 쓰지 않는다 — 잔상까지 막대가 둘이고 손잡이·입력이 필요 없다. 채움은 앵커 오른쪽 끝만 옮긴다.
public class RaidHealthBarView : MonoBehaviour
{
    private const float GhostPerSecond = 0.6f; // 잔상이 1초에 줄어드는 비율

    [CenterHeader("참조")]
    [SerializeField, Tooltip("앞 막대 — 지금 체력. 앵커가 왼쪽 끝부터 늘어난다")]
    private RectTransform fill = null!;

    [SerializeField, Tooltip("뒤 막대(잔상). 비우면 없음")]
    private RectTransform? ghost;

    private float _ratio = 1f;
    private float _ghost = 1f;

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(fill, nameof(fill));
    }

    // 지금 체력 비율(0~1). 'instant'면 잔상도 바로 맞춘다(전투 시작).
    public void Set(float ratio, bool instant = false)
    {
        _ratio = Mathf.Clamp01(ratio);

        if (instant)
        {
            _ghost = _ratio;
        }

        Apply();
    }

    // 잔상을 따라 줄인다 (Unity 메시지)
    private void Update()
    {
        if (_ghost <= _ratio)
        {
            return;
        }

        _ghost = Mathf.Max(_ratio, _ghost - GhostPerSecond * Time.unscaledDeltaTime);
        Apply();
    }

    private void Apply()
    {
        fill.anchorMax = new Vector2(_ratio, fill.anchorMax.y);

        if (ghost != null)
        {
            ghost.anchorMax = new Vector2(_ghost, ghost.anchorMax.y);
        }
    }
}
