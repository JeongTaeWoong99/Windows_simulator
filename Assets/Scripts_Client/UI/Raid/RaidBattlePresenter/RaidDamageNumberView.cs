using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

// 떠오르며 사라지는 글자 하나 — 피해 숫자와 스킬 이름. 풀('PrefabPool')에서 빌려 쓰고, 다 뜨면 주인에게 알려 돌아간다.
public class RaidDamageNumberView : MonoBehaviour
{
    private const float RisePixels = 90f;

    [CenterHeader("참조")]
    [SerializeField, Tooltip("숫자")]
    private TMP_Text text = null!;

    private Sequence? _seq;

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(text, nameof(text));
    }

    //   seconds    : 뜨는 시간 — 배속이면 그만큼 짧다
    //   onFinished : 다 떴다(끊기면 부르지 않는다 — 그때는 무대가 한꺼번에 거둔다)
    public void Play(string content, Color color, Vector2 position, float seconds, Action<RaidDamageNumberView> onFinished)
    {
        var rect = (RectTransform)transform;

        _seq?.Kill();

        text.text             = content;
        text.color            = color;
        rect.anchoredPosition = position;
        rect.localScale       = Vector3.one * 1.35f;

        _seq = DOTween.Sequence()
            .Join(rect.DOAnchorPosY(position.y + RisePixels, seconds).SetEase(Ease.OutCubic))
            .Join(rect.DOScale(1f, seconds * 0.2f).SetEase(Ease.OutQuad))
            .Insert(seconds * 0.55f, text.DOFade(0f, seconds * 0.45f))
            .SetUpdate(true)
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => onFinished(this));
    }
}
