using UnityEngine;

namespace DesktopWindowControl.EditorTools
{
    // 캐릭터 하나를 어떻게 가공할지 — 원본 팩의 무엇을 쓰고, 어느 방향을 보며, 어디를 잘라 낼지.
    // 'Assets/Art/characters/<키>/<키>_recipe.asset'에 둔다. **폴더 이름이 곧 키다.**
    //
    // 원본은 애니메이션 클립이나 스프라이트 배열 중 하나만 채운다. 배열이 차 있으면 배열이 이긴다
    // (클립이 없는 팩 대비). 같은 팩의 프레임은 크기·원점이 같다고 본다 — 다르면 굽기가 경고한다.
    //
    // 공격은 **연속 공격 순서대로** 여러 개를 넣는다(팩에 1·2·3타가 있으면 전부). 하나뿐이면 그것을 반복한다.
    [CreateAssetMenu(menuName = "DesktopWindowControl/Art Recipe/Character", fileName = "recipe")]
    public class CharacterRecipe : ScriptableObject
    {
        [System.Serializable]
        public struct AttackSource
        {
            public AnimationClip? clip;
            public Sprite[]       sprites;

            [Tooltip("타격 프레임을 직접 정한다(잘라 낸 뒤의 번호, 0부터). 0이면 사거리가 가장 크게 뻗는 프레임을 찾는다(첫 프레임은 타격이 될 수 없다)")]
            public int hitFrameOverride;

            [Min(0), Tooltip("앞에서 잘라 낼 프레임 수 — 공격 시간은 그대로라 남은 프레임이 그만큼 느려진다")]
            public int trimStart;

            [Min(0), Tooltip("뒤에서 잘라 낼 프레임 수")]
            public int trimEnd;

            [Tooltip("공격 이펙트 원본 — 모션과 이펙트가 따로 있는 팩용. 캐릭터와 같은 크기·원점이어야 한다(같은 칸에 굽는다). 자르기도 같이 받는다")]
            public AnimationClip? effectClip;
            public Sprite[]       effectSprites;

            [Tooltip("타격 이펙트 원본 — 타격 순간 대상 위에서 터진다. 가공하지 않고 그대로 쓴다(크기·원점은 원본 그대로)")]
            public AnimationClip? hitEffectClip;
            public Sprite[]       hitEffectSprites;
        }

        [CenterHeader("목록")]
        [SerializeField, Tooltip("이 그림을 쓰는 CharacterTable TID들 — 굽기가 목록에 등록한다. 0을 넣으면 그림 없는 캐릭터의 대체 그림이 된다")]
        private int[] characterTids = System.Array.Empty<int>();

        [SerializeField, Tooltip("이 그림을 쓰는 RaidBossTable TID들 — 레이드 보스 전용 그림은 위 칸을 비우고 여기만 채운다")]
        private int[] raidBossTids = System.Array.Empty<int>();

        [CenterHeader("원본")]
        [SerializeField] private AnimationClip? runClip;
        [SerializeField] private Sprite[] runSprites = System.Array.Empty<Sprite>();

        [SerializeField, Tooltip("연속 공격 순서대로. 판정 순간에는 언제나 마지막 공격이 닿는다")]
        private AttackSource[] attacks = System.Array.Empty<AttackSource>();

        [SerializeField, Tooltip("대기 자세(달리기 ↔ 공격 사이 숨) + 발 위치와 크롭의 기준(첫 프레임). 비우면 달리기 첫 프레임")]
        private AnimationClip? idleClip;

        [SerializeField, Tooltip("대기 원본을 스프라이트로 — 클립이 동작별로 나뉘지 않은 팩용. 차 있으면 클립보다 이긴다")]
        private Sprite[] idleSprites = System.Array.Empty<Sprite>();

        [SerializeField, Tooltip("원본이 오른쪽을 보면 켠다 — 결과물은 언제나 왼쪽을 본다")]
        private bool sourceFacesRight;

        [CenterHeader("가공")]
        [SerializeField, Tooltip("크기 등급(소·중·대)의 **처음 값** — 결과 SO의 등급이 비어 있을 때만 쓴다(그 뒤는 SO 드롭다운). 비우면 몸 키로 소·중을 고른다(대형은 직접 넣는다). 'CharacterSizeTemplate'")]
        private CharacterSizeTemplate? sizeTemplate;

        [SerializeField, Min(1), Tooltip("정수 배 축소. 1이면 원본 픽셀 그대로")]
        private int downscale = 1;

        [SerializeField, Tooltip("결과 칸 크기 — (0,0)이면 기본(224×96). 공격이 길거나 키가 커서 굽기가 '칸 밖으로 잘렸다'고 알릴 때만 적는다. 발은 언제나 칸 아래 가운데라 **칸을 바꾸면 아래 세 영역의 x도 같이 옮긴다**")]
        private Vector2Int cellSize;

        [SerializeField, Tooltip("몸 영역 — 결과 칸 좌표(왼쪽 아래 0,0 · 발은 칸 가운데 — 기본 x=112). 너비 0이면 대기 첫 프레임의 불투명 테두리. 지팡이 연기·큰 무기처럼 몸이 아닌 것이 테두리를 키우면 적는다 — 크기 템플릿 배율·자동 크롭이 이 영역을 기준으로 한다")]
        private RectInt bodyRect;

        [SerializeField, Tooltip("인벤토리 상반신 크롭 — 결과 칸 좌표(왼쪽 아래 0,0 · 발은 칸 가운데 — 기본 x=112). 정사각형. 너비 0이면 자동")]
        private RectInt portraitRect;

        [SerializeField, Tooltip("위젯 머리 크롭 — 결과 칸 좌표. 정사각형. 너비 0이면 자동")]
        private RectInt headRect;

        public int[]          CharacterTids    => characterTids;
        public int[]          RaidBossTids     => raidBossTids;
        public AnimationClip? RunClip          => runClip;
        public Sprite[]       RunSprites       => runSprites;
        public AttackSource[] Attacks          => attacks;
        public AnimationClip? IdleClip         => idleClip;
        public Sprite[]       IdleSprites      => idleSprites;
        public bool           SourceFacesRight => sourceFacesRight;
        public int            Downscale        => downscale;
        public Vector2Int     CellSize         => cellSize.x > 0 && cellSize.y > 0 ? cellSize : ArtSpec.CharacterCell;
        public RectInt        BodyRect         => bodyRect;
        public RectInt        PortraitRect     => portraitRect;
        public RectInt        HeadRect         => headRect;
        public CharacterSizeTemplate? SizeTemplate => sizeTemplate;

        [ContextMenu("이 레시피 굽기")]
        private void Bake() => ArtBaker.Bake(this);

        [ContextMenu("크기 템플릿 다시 적용 (개인 조정을 덮는다)")]
        private void ReapplySize() => UnityEngine.Debug.Log(ArtBaker.Bake(this, reapplySize: true));
    }
}
