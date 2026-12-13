using System;
using UnityEngine;
using UnityEngine.UI;

// 보스 상세의 초상 무대 — 고른 보스의 대기 자세를 돌린다. 그림이 없는 보스면 실루엣이 선다('VisualCatalog.RaidBossBodyOf').
public class RaidBossPortraitView : MonoBehaviour
{
    [CenterHeader("참조")]
    [SerializeField, Tooltip("보스 몸 — 피벗 아래 가운데(발 자리)")]
    private Image body = null!;

    [CenterHeader("조정")]
    [SerializeField, Min(0.5f), Tooltip("그림 한 점을 몇 배로 그리나")]
    private float pixelScale = 3f;

    [SerializeField, Min(0.02f), Tooltip("대기 자세 한 장을 보여 주는 초")]
    private float frameSeconds = 0.22f;

    private Sprite[] _frames = Array.Empty<Sprite>();

    private int _shown = -1; // 지금 걸린 장 — 같은 장이면 다시 걸지 않는다

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(body, nameof(body));
    }

    //   isStandIn : 빌린 그림이다 — 실루엣으로 칠한다
    public void Bind(CharacterVisual? visual, bool isStandIn)
    {
        _frames = visual != null ? visual.IdleFrames : Array.Empty<Sprite>();
        _shown  = -1;

        body.enabled = _frames.Length > 0;
        body.color   = isStandIn ? VisualCatalog.StandInTint : Color.white;

        if (visual != null && _frames.Length > 0)
        {
            body.rectTransform.sizeDelta = _frames[0].rect.size * (pixelScale * visual.CharacterScale);
        }
    }

    // 대기 자세를 넘긴다 (Unity 메시지)
    private void Update()
    {
        if (_frames.Length == 0)
        {
            return;
        }

        int index = (int)(Time.unscaledTime / frameSeconds) % _frames.Length;

        if (index != _shown)
        {
            _shown      = index;
            body.sprite = _frames[index];
        }
    }
}
