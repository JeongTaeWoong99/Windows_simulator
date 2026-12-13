using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 전투 무대의 배우 하나 — 그림자 · 몸 · 공격 이펙트 · 맞은 자리 · 회복 이펙트 · 머리 위 이름과 체력.
// 어디에 어떤 자세로 있을지는 'RaidBattleStage'가 매 프레임 정해 넘긴다 — 이 View는 시간을 모른다.
//
// ■ 피벗은 발이다 — 루트의 자리가 곧 발 자리라, 깊이에 따라 크기가 바뀌어도 땅에서 뜨지 않는다.
// ■ 땅속으로 들어가는 배우는 그림 묶음을 내리면서 바닥 아래로 내려간 만큼 잘라 낸다('SetSunk') — 가림막 없이 'Image'의 세로 채우기로 한다.
// ■ 캐릭터 그림은 전부 왼쪽을 본다 — 오른쪽을 볼 배우(아군)는 그림 묶음만 뒤집는다. 이름은 뒤집히지 않는다.
public class RaidActorView : MonoBehaviour
{
    [CenterHeader("그림")]
    [SerializeField, Tooltip("몸과 공격 이펙트 묶음 — 좌우 뒤집기 · 움찔 · 쓰러짐은 이것만 바꾼다")]
    private RectTransform art = null!;

    [SerializeField, Tooltip("그림 묶음의 투명도 — 쓰러지면 흐려진다")]
    private CanvasGroup artGroup = null!;

    [SerializeField, Tooltip("몸")]
    private Image body = null!;

    [SerializeField, Tooltip("공격 이펙트 — 몸과 같은 칸 규격이라 같은 자리에 겹친다")]
    private Image attackFx = null!;

    [SerializeField, Tooltip("맞은 자리 이펙트 — 몸 가운데")]
    private Image hitFx = null!;

    [SerializeField, Tooltip("물약 회복 이펙트 — 몸 가운데, 몸보다 앞")]
    private Image healFx = null!;

    [SerializeField, Tooltip("발밑 그림자")]
    private RectTransform shadow = null!;

    [CenterHeader("머리 위")]
    [SerializeField, Tooltip("이름과 체력 막대 묶음 — 쓰러지면 꺼진다")]
    private RectTransform overhead = null!;

    [SerializeField, Tooltip("이름")]
    private TMP_Text nameText = null!;

    [SerializeField, Tooltip("작은 체력 막대")]
    private RaidHealthBarView healthBar = null!;

    private float _pixelScale = 1f; // 그림 한 점의 배율 (깊이를 곱하기 전)
    private float _bodyHeight;      // 몸 높이 — 이름 자리와 맞은 자리를 정한다(깊이를 곱하기 전)
    private bool  _facesRight;
    private bool  _isFallen;
    private bool  _isSunk;

    public RectTransform Rect => (RectTransform)transform;

    // 몸 가운데 (배우 발 기준 위로) — 피해 숫자가 뜨는 자리
    public float CenterHeight => _bodyHeight * 0.5f * Rect.localScale.y;

    // 필수 참조 검증 (Unity 메시지)
    private void Awake()
    {
        this.RequireRef(art,       nameof(art));
        this.RequireRef(artGroup,  nameof(artGroup));
        this.RequireRef(body,      nameof(body));
        this.RequireRef(attackFx,  nameof(attackFx));
        this.RequireRef(hitFx,     nameof(hitFx));
        this.RequireRef(healFx,    nameof(healFx));
        this.RequireRef(shadow,    nameof(shadow));
        this.RequireRef(overhead,  nameof(overhead));
        this.RequireRef(nameText,  nameof(nameText));
        this.RequireRef(healthBar, nameof(healthBar));
    }

    // 전투를 시작할 때 한 번 (RaidBattleStage.Setup)
    //   bodyPixels : 그림에서 몸이 실제로 차지하는 크기(아트 픽셀) — 칸(기본 224×96)에는 빈 자리가 많다
    //   headPixels : 몸 위로 더 솟은 높이(아트 픽셀) — 이름을 그만큼 올린다. 키 큰 칸의 보스(나뭇잎 · 뿔)만 0보다 크다
    //   bodyTint   : 몸 색 — 흰색이면 그림 그대로, 그림을 빌린 보스는 실루엣 색
    public void Bind(string displayName, bool facesRight, float pixelScale, Vector2 bodyPixels, float headPixels, Color bodyTint)
    {
        _facesRight = facesRight;
        _pixelScale = pixelScale;
        _bodyHeight = bodyPixels.y * pixelScale;

        nameText.text = displayName;
        body.color    = bodyTint;

        shadow.sizeDelta          = new Vector2(bodyPixels.x * pixelScale * 1.1f, bodyPixels.x * pixelScale * 0.28f);
        overhead.anchoredPosition = new Vector2(0f, _bodyHeight + headPixels * pixelScale + 10f);

        healthBar.Set(1f, instant: true);
        SetFallen(0f, 1f);
        SetSunk(0f);
        SetHitFx(null, 1f);
        SetHealFx(null, 1f);
    }

    public void SetHealth(float ratio, bool instant = false) => healthBar.Set(ratio, instant);

    // 발 자리와 깊이 배율
    public void Place(Vector2 feet, float depthScale)
    {
        Rect.anchoredPosition = feet;
        Rect.localScale       = new Vector3(depthScale, depthScale, 1f);
    }

    // 몸과 공격 이펙트 한 장씩. 'flinch'(0~1)만큼 뒤로 밀리고 납작해진다.
    public void SetPose(Sprite? bodySprite, Sprite? effectSprite, float flinch)
    {
        Draw(body,     bodySprite,   _pixelScale);
        Draw(attackFx, effectSprite, _pixelScale);

        float facing = _facesRight ? -1f : 1f;

        art.anchoredPosition = new Vector2(facing * 12f * flinch, 0f);
        art.localScale       = new Vector3(facing * (1f + 0.1f * flinch), 1f - 0.1f * flinch, 1f);
    }

    // 맞은 자리 이펙트. null이면 끈다. 'scale'은 그림 한 점의 배율.
    public void SetHitFx(Sprite? sprite, float scale) => DrawOnBody(hitFx, sprite, scale);

    // 물약 회복 이펙트. null이면 끈다. 'scale'은 그림 한 점의 배율.
    public void SetHealFx(Sprite? sprite, float scale) => DrawOnBody(healFx, sprite, scale);

    // 쓰러진 정도 — 기울기(도)와 남은 진하기. 조금이라도 쓰러졌으면 머리 위 이름을 끈다.
    public void SetFallen(float tiltDegrees, float alpha)
    {
        art.localRotation = Quaternion.Euler(0f, 0f, _facesRight ? tiltDegrees : -tiltDegrees);
        artGroup.alpha    = alpha;

        _isFallen = alpha < 1f;
        ShowOverhead();
    }

    // 땅속으로 들어간 정도 — 0이면 땅 위, 1이면 다 들어갔다. 'SetPose' 다음에 부른다(그림의 높이를 쓴다).
    public void SetSunk(float sunk)
    {
        bool isSunk = sunk > 0f;

        if (isSunk || _isSunk)
        {
            body.type       = isSunk ? Image.Type.Filled : Image.Type.Simple;
            body.fillMethod = Image.FillMethod.Vertical;
            body.fillOrigin = (int)Image.OriginVertical.Top;
            body.fillAmount = 1f - sunk;

            body.rectTransform.anchoredPosition = new Vector2(0f, -sunk * body.rectTransform.sizeDelta.y);
        }

        _isSunk = isSunk;
        ShowOverhead();
    }

    // 이름과 체력은 땅 위에 서 있을 때만 보인다
    private void ShowOverhead()
    {
        bool shown = !_isFallen && !_isSunk;

        if (overhead.gameObject.activeSelf != shown)
        {
            overhead.gameObject.SetActive(shown);
        }
    }

    private void DrawOnBody(Image image, Sprite? sprite, float scale)
    {
        Draw(image, sprite, scale);

        if (sprite != null)
        {
            image.rectTransform.anchoredPosition = new Vector2(0f, _bodyHeight * 0.5f);
        }
    }

    private static void Draw(Image image, Sprite? sprite, float scale)
    {
        if (image.enabled != (sprite != null))
        {
            image.enabled = sprite != null;
        }

        if (sprite != null && image.sprite != sprite)
        {
            image.sprite                  = sprite;
            image.rectTransform.sizeDelta = sprite.rect.size * scale;
        }
    }
}
