using UnityEngine;
using UnityEngine.UI;

// 레이드 그림 한 장 — 'fx/raid/<이름>.png'를 이름으로 찾아 자기 'Image'에 건다(무대 배경 · 발밑 그림자).
// 프리팹이 그림을 직접 물지 않는 것은 그림 저장소가 따로라서다 — 없으면 프리팹의 단색이 남는다.
[RequireComponent(typeof(Image))]
public class RaidArtView : MonoBehaviour
{
    [SerializeField, Tooltip("그림 이름 — 'raid_stage' · 'raid_shadow'")]
    private string spriteKey = "";

    // 그림을 건다 (Unity 메시지)
    private void Awake()
    {
        Sprite? sprite = VisualCatalog.FxOf(spriteKey);

        if (sprite == null)
        {
            return;
        }

        Image image = GetComponent<Image>();

        image.sprite = sprite;
        image.type   = Image.Type.Simple;
        image.color  = Color.white;
    }
}
