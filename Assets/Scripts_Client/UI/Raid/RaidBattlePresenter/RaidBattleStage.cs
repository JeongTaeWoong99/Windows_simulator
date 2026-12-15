using System;
using System.Collections.Generic;
using GameData;
using MikaProtocol;
using UnityEngine;

// 전투 무대 — 화면 시각 't'(ms)를 받아 배우 전부의 자리와 자세를 그린다. 시계는 'RaidBattlePresenter'가 돌린다.
//
// ■ 자리와 자세는 't'만으로 정해진다
//   "지금 상태에서 조금 움직인다"가 아니라 "t에는 여기 이 자세"로 계산한다 — 배속을 바꾸거나 프레임이 튀어도 타격 순간이 어긋나지 않는다.
//   한 번만 일어나는 것(피해 숫자 · 체력 줄기)만 타격이 지날 때 'OnHit'으로 받는다.
//
// ■ 무대 좌표
//   바닥은 앞뒤 깊이(z: 0 = 벽 쪽, 1 = 화면 앞)가 있다. 앞에 설수록 아래에 · 크게 · 가운데에서 멀게 그린다('Project').
//   무대는 1914 × 912로 고정하고 화면 높이에 맞춰 통째로 줄이거나 늘린다 — 창 크기가 바뀌어도 배우 사이가 그대로다.
//
// ■ 턴 하나: 달려 나감 → 공격 동작(타격 장면이 타격 시각에 맞는다) → 잠깐 멈춤 → 제자리로
//   아군은 다 같이 나가 저마다 한 번 이상 때리고 함께 돌아온다. 언제 누가 때리는지는 'RaidBattleTimeline'이 정한다.
//   땅굴 기습(두더지 군주)만 다르다 — 달리지 않고 땅속으로 들어갔다가 맞는 사람 앞에서 솟아오르고, 돌아올 때도 땅속으로 간다.
//   원거리 공격은 없다 — 그런 구분이 데이터에 아직 없어 모두 다가가서 때린다.
public class RaidBattleStage : MonoBehaviour
{
    #region 무대 규격

    private const float WorldWidth  = 1914f;
    private const float WorldHeight = 912f;

    private const float FloorBack  = 510f;         // z = 0인 바닥선 (위에서부터)
    private const float FloorDepth = 342f;         // z 0 → 1 사이의 세로 길이
    private const float CenterX    = WorldWidth / 2f;

    // 편성 자리 — 1번이 맨 앞(보스 쪽), 2·3번은 뒤에서 위아래로 벌려 선다. (x, z)
    private static readonly Vector2[] PartyHomes = { new Vector2(760f, 0.5f), new Vector2(500f, 0.16f), new Vector2(500f, 0.86f) };

    private static readonly Vector2 BossHome = new Vector2(1380f, 0.5f);

    private const float PartySideDepth = 0.35f; // 2·3번이 가운데 줄에서 벌어진 깊이 ('PartyHomes')
    private const float PartySideStep  = 95f;   // 때릴 때 2·3번이 1번보다 보스 쪽으로 더 들어가는 거리

    private const float DefaultCellHeight = 96f; // 캐릭터 그림 한 칸의 기본 높이('Art 규칙.md') — 이보다 키운 만큼 이름을 올린다

    #endregion

    #region 동작의 시간 (ms) — 나가고 돌아오는 시간은 'RaidBattleTimeline'

    private const float FrameMs      = 45f;  // 공격 동작 한 장. 타격 전이 'MaxWindupMs'보다 길면 빨리 돌린다
    private const float IdleFrameMs  = 180f;
    private const float RunFrameMs   = 70f;
    private const float FlinchMs     = 220f;
    private const float HitFxMs      = 300f;
    private const float HealFxMs     = 750f;  // 물약 회복 이펙트
    private const float ShakeMs      = 380f;
    private const float FallMs       = 320f; // 아군이 쓰러지는 시간
    private const float BossFallMs   = 900f; // 보스가 무너지는 시간
    private const float NumberMs     = 850f;
    private const float SkillNameMs  = 1400f; // 스킬 이름 — 맞기 전에 떠서 읽을 틈을 준다
    private const float SinkRate     = 0.4f;  // 땅굴 기습 — 다가가는 시간의 이만큼은 들어가고, 이만큼은 솟는다. 나머지는 땅속이다
    private const float MaxHealSpeed = 1.5f;  // 물약은 가끔만 마신다 — 빨리 감아도 이 배속까지만 빨라져 놓치지 않는다
    private const float FollowRate   = 0.35f; // 아군이 잇달아 나서는 간격 — 타격 사이 간격의 이만큼. 0이면 똑같이 나서 로봇 같고, 1이면 한 명씩 따로 나선다

    private const int BurrowSkillTid = 3; // 땅굴 기습('SkillTable') — 연출 구분이 데이터에 없어 번호로 본다

    #endregion

    [CenterHeader("참조")]
    [SerializeField, Tooltip("무대 전체 — 1914 × 912, 피벗 가운데")]
    private RectTransform world = null!;

    [SerializeField, Tooltip("배우가 서는 층")]
    private Transform actorRoot = null!;

    [SerializeField, Tooltip("피해 숫자가 뜨는 층 — 배우보다 앞")]
    private Transform numberRoot = null!;

    [SerializeField, Tooltip("쉬는 피해 숫자를 모아 두는 꺼진 오브젝트")]
    private Transform poolRoot = null!;

    [SerializeField, Tooltip("배우 프리팹 (RaidActorView)")]
    private RaidActorView actorPrefab = null!;

    [SerializeField, Tooltip("피해 숫자 프리팹 (RaidDamageNumberView)")]
    private RaidDamageNumberView numberPrefab = null!;

    [CenterHeader("크기")]
    [SerializeField, Min(0.5f), Tooltip("아군 그림 한 점의 배율 (z = 0.5 근처 기준)")]
    private float partyPixelScale = 3.6f;

    [SerializeField, Min(0.5f), Tooltip("보스 그림 한 점의 배율")]
    private float bossPixelScale = 5f;

    [SerializeField, Min(0.5f), Tooltip("맞은 자리 이펙트 한 점의 배율")]
    private float hitFxPixelScale = 4f;

    [SerializeField, Tooltip("때릴 때 보스와의 거리 (무대 단위)")]
    private float partyReach = 270f;

    [SerializeField, Tooltip("보스가 때릴 때 상대와의 거리 (무대 단위)")]
    private float bossReach = 250f;

    [CenterHeader("색")]
    [SerializeField, Tooltip("보스가 받은 피해")]
    private Color bossDamageColor = Color.white;

    [SerializeField, Tooltip("아군이 받은 피해")]
    private Color partyDamageColor = new Color32(0xFF, 0x9B, 0x90, 0xFF);

    [SerializeField, Tooltip("흡혈 · 물약으로 회복한 양")]
    private Color healColor = new Color32(0x9B, 0xE8, 0x7A, 0xFF);

    [SerializeField, Tooltip("보스의 스킬 이름")]
    private Color skillNameColor = new Color32(0xFF, 0xD3, 0x5C, 0xFF);

    // 배우 하나의 재생 값 — 번호는 전투 기록과 같다(마지막이 보스)
    private struct Actor
    {
        public RaidActorView    View;
        public CharacterVisual? Visual;
        public Sprite[]         HitFrames; // 이 배우가 '맞을 때' 터지는 그림
        public Vector2          Home;      // (x, z)
        public float            MaxHealth;
        public float            LastHitMs; // 마지막으로 맞은 화면 시각
        public float            LastSipMs; // 마지막으로 물약을 마신 화면 시각
        public float            Depth;     // 이번 프레임의 화면 세로 자리 — 앞뒤 순서를 정한다
    }

    private readonly List<RaidDamageNumberView> _numbers = new List<RaidDamageNumberView>(); // 떠 있는 숫자

    private Actor[] _actors = Array.Empty<Actor>();
    private int[]   _order  = Array.Empty<int>(); // 뒤에서 앞으로 그리는 순서

    private RaidBattleTimeline                  _timeline = null!;
    private UIRowList<RaidActorView>?           _views;
    private PrefabPool<RaidDamageNumberView>    _numberPool = null!;

    private Sprite[] _healFrames = Array.Empty<Sprite>();

    private float _shakeFromMs = float.NegativeInfinity;
    private int   _namedAct; // 스킬 이름을 여기까지 살폈다 — 한 번의 스킬이 이름을 한 번만 띄운다

    // 보스가 스킬을 쓰려고 움직이기 시작했다 — 소리는 'RaidBattlePresenter'가 튼다
    public event Action? SkillStarted;

    // 전투 하나를 무대에 올린다 (RaidBattlePresenter.Play)
    public void Setup(S_RaidChallengeResponse battle, RaidBattleTimeline timeline, PlayerDataModel data)
    {
        Wire();
        ClearNumbers();

        _timeline    = timeline;
        _shakeFromMs = float.NegativeInfinity;
        _namedAct    = 0;
        _actors      = new Actor[timeline.Count];
        _order       = new int[timeline.Count];
        _healFrames  = FxSprites.RaidHealFrames;

        VisualCatalog? catalog = VisualCatalog.Current;

        // 맞는 쪽의 재질이 그림을 정한다 — 사람은 살, 보스는 돌
        Sprite[] partyHit = catalog != null ? catalog.GetHitFx(EIndustryType.Hunting) : Array.Empty<Sprite>();
        Sprite[] bossHit  = catalog != null ? catalog.GetHitFx(EIndustryType.Mining)  : Array.Empty<Sprite>();

        for (int i = 0; i < battle.Party.Count; i++)
        {
            RaidParticipantInfo member = battle.Party[i];
            CharacterVisual?    visual = catalog != null ? catalog.GetCharacter(data.GetCharacterTid(member.CharacterId)) : null;

            AddActor(i, visual, partyHit, PartyHomes[i % PartyHomes.Length], member.InitialHealth,
                     data.GetCharacterName(member.CharacterId), facesRight: true, partyPixelScale, Color.white);
        }

        CharacterVisual? bossVisual = VisualCatalog.RaidBossBodyOf(battle.BossTID, out bool isStandIn);

        AddActor(timeline.BossIndex, bossVisual, bossHit, BossHome, battle.BossInitialHealth,
                 RaidModel.BossName(battle.BossTID), facesRight: false, bossPixelScale,
                 isStandIn ? VisualCatalog.StandInTint : Color.white);

        _views!.HideFrom(timeline.Count);
    }

    // 필수 참조 검증 · 풀 준비 (Setup에서 한 번)
    private void Wire()
    {
        if (_views != null)
        {
            return;
        }

        this.RequireRef(world,        nameof(world));
        this.RequireRef(actorRoot,    nameof(actorRoot));
        this.RequireRef(numberRoot,   nameof(numberRoot));
        this.RequireRef(poolRoot,     nameof(poolRoot));
        this.RequireRef(actorPrefab,  nameof(actorPrefab));
        this.RequireRef(numberPrefab, nameof(numberPrefab));

        _views      = new UIRowList<RaidActorView>(actorPrefab, actorRoot);
        _numberPool = new PrefabPool<RaidDamageNumberView>(numberPrefab, poolRoot);
        _numberPool.Prewarm(6);
    }

    // 풀 정리 (Unity 메시지)
    private void OnDestroy()
    {
        if (_views != null)
        {
            _numberPool.Dispose();
        }
    }

    private void AddActor(int index, CharacterVisual? visual, Sprite[] hitFrames, Vector2 home, int maxHealth, string displayName, bool facesRight, float pixelScale, Color bodyTint)
    {
        RaidActorView view  = _views!.Get(index);
        float         scale = pixelScale * (visual != null ? visual.CharacterScale : 1f);

        // 아군 그림에는 빈 자리만 큰 칸도 있어(그림자 마법사) 칸 높이로 어림하지 않는다 — 보스만 올린다
        float headPixels = facesRight ? 0f : HeadPixelsOf(visual);

        view.Bind(displayName, facesRight, scale, BodyPixelsOf(visual), headPixels, bodyTint);

        _order[index]  = index;
        _actors[index] = new Actor
        {
            View      = view,
            Visual    = visual,
            HitFrames = hitFrames,
            Home      = home,
            MaxHealth = Mathf.Max(1, maxHealth),
            LastHitMs = float.NegativeInfinity,
            LastSipMs = float.NegativeInfinity,
        };
    }

    // 몸이 실제로 차지하는 크기(아트 픽셀, 배율을 곱하기 전). 그림의 투명한 자리는 실행 중에 잴 수 없어 크기 등급으로 어림한다 —
    // 등급은 배율까지 곱한 화면 크기 기준이라('Art 규칙.md') 배율로 나눠 돌려준다.
    private static Vector2 BodyPixelsOf(CharacterVisual? visual)
    {
        if (visual == null)
        {
            return new Vector2(30f, 52f);
        }

        Vector2 onScreen = visual.SizeClass switch
        {
            ECharacterSize.Small => new Vector2(40f, 30f),
            ECharacterSize.Large => new Vector2(66f, 68f),
            _                    => new Vector2(34f, 52f),
        };

        return onScreen / Mathf.Max(0.01f, visual.CharacterScale);
    }

    // 크기 등급의 몸 높이 위로 더 솟은 높이(아트 픽셀). 칸 높이를 기본(96)보다 키워 그린 보스만 해당한다 — 늘린 만큼이 곧 머리 위로 솟은 자리다.
    private static float HeadPixelsOf(CharacterVisual? visual)
    {
        Sprite? idle = visual != null ? visual.IdleFrame : null;

        return idle != null ? Mathf.Max(0f, idle.rect.height - DefaultCellHeight) : 0f;
    }

    #region 타격 순간

    // 타격 하나가 지나갔다 — 체력 · 피해 숫자 · 흔들림 (RaidBattlePresenter가 시각 순서대로 부른다)
    public void OnHit(in RaidAct act, float speed)
    {
        RaidHitInfo hit = act.Hit;

        ref Actor target = ref _actors[hit.TargetIndex];
        bool      onBoss = hit.TargetIndex == _timeline.BossIndex;

        target.LastHitMs = act.AtMs;
        target.View.SetHealth(hit.TargetHealth / target.MaxHealth);

        if (!onBoss)
        {
            _shakeFromMs = act.AtMs;
        }

        // 겹쳐 뜨면 못 읽는다 — 때린 사람마다 조금씩 비켜 띄운다
        float   side     = (hit.AttackerIndex - 1) * 46f;
        Vector2 position = target.View.Rect.anchoredPosition + new Vector2(onBoss ? side : 0f, target.View.CenterHeight + 30f);

        Float($"{hit.Damage:N0}", onBoss ? bossDamageColor : partyDamageColor, position, NumberMs, speed);

        // 흡혈 — 때린 쪽이 그 자리에서 회복한다
        if (hit.AttackerHeal > 0)
        {
            Heal(hit.AttackerIndex, act.AttackerHealth, $"+{hit.AttackerHeal:N0}", speed);
        }
    }

    // 물약 한 모금이 지나갔다 (RaidBattlePresenter가 시각 순서대로 부른다)
    public void OnSip(in RaidSip sip, float speed)
    {
        _actors[sip.Use.TargetIndex].LastSipMs = sip.AtMs;
        Heal(sip.Use.TargetIndex, sip.Use.TargetHealth, Lang.Format("UI.Raid.PotionHeal", $"{sip.Use.Heal:N0}"), Mathf.Min(MaxHealSpeed, speed));
    }

    // 회복 — 체력 막대를 채우고 머리 위에 숫자를 띄운다. 피해 숫자(몸 가운데)와 겹치지 않게 더 위에서 시작한다
    private void Heal(int index, int health, string content, float speed)
    {
        ref Actor actor = ref _actors[index];

        actor.View.SetHealth(health / actor.MaxHealth);
        Float(content, healColor, actor.View.Rect.anchoredPosition + new Vector2(0f, actor.View.CenterHeight * 2f + 20f), NumberMs, speed);
    }

    // 보스가 스킬을 쓰려고 움직이기 시작했다 — 머리 위에 이름을 띄운다 (Draw)
    // ※ 전체 공격은 맞은 수만큼 줄이 있지만 시각이 같다 — 앞줄과 같은 시각이면 이름은 이미 떴다
    private void ShowSkillNames(float t, float speed)
    {
        for (; _namedAct < _timeline.Acts.Count && _timeline.Acts[_namedAct].AtMs - RaidBattleTimeline.MaxWindupMs <= t; _namedAct++)
        {
            RaidAct act = _timeline.Acts[_namedAct];

            bool isNamed = _namedAct > 0 && Mathf.Approximately(_timeline.Acts[_namedAct - 1].AtMs, act.AtMs);

            if (isNamed || act.Hit.SkillTID == 0 || !GameTable.SkillTable.TryGet(act.Hit.SkillTID, out SkillTableRow skill))
            {
                continue;
            }

            RaidActorView boss = _actors[act.Hit.AttackerIndex].View;

            Float(Loc.Get(skill.NameLocKey), skillNameColor, boss.Rect.anchoredPosition + new Vector2(0f, boss.CenterHeight * 2f + 40f), SkillNameMs, speed);
            SkillStarted?.Invoke();
        }
    }

    // 떠오르는 글자 하나. 배속이면 그만큼 빨리 사라진다
    private void Float(string content, Color color, Vector2 position, float ms, float speed)
    {
        RaidDamageNumberView view = _numberPool.Get(numberRoot);

        _numbers.Add(view);
        view.Play(content, color, position, ms / 1000f / Mathf.Max(1f, speed), ReleaseNumber);
    }

    private void ReleaseNumber(RaidDamageNumberView number)
    {
        _numbers.Remove(number);
        _numberPool.Release(number);
    }

    // 앞 전투가 중간에 끊겨 떠 있던 숫자를 거둔다 (Setup)
    private void ClearNumbers()
    {
        foreach (RaidDamageNumberView number in _numbers)
        {
            _numberPool.Release(number);
        }

        _numbers.Clear();
    }

    #endregion

    #region 그리기

    // 화면 시각 't'의 무대 (RaidBattlePresenter가 매 프레임 호출)
    public void Draw(float t, float speed)
    {
        FitWorld(t);

        RaidTurn? turn = _timeline.TryFindTurn(t, out RaidTurn found) ? found : null;

        for (int i = 0; i < _actors.Length; i++)
        {
            DrawActor(i, t, speed, turn);
        }

        SortByDepth();
        ShowSkillNames(t, speed);
    }

    // 무대를 화면 높이에 맞추고, 보스에게 맞은 직후면 흔든다
    private void FitWorld(float t)
    {
        var   area  = (RectTransform)transform;
        float scale = area.rect.height / WorldHeight;

        world.localScale = new Vector3(scale, scale, 1f);

        float since = t - _shakeFromMs;
        float rest  = since >= 0f && since < ShakeMs ? 1f - since / ShakeMs : 0f;

        world.anchoredPosition = rest > 0f
            ? new Vector2(Mathf.Sin(since * 0.09f) * 10f, Mathf.Cos(since * 0.12f) * 6f) * rest
            : Vector2.zero;
    }

    // 배우 하나를 그린다.
    //   turn : 지금 턴. 모두 제자리에 서 있으면 null
    private void DrawActor(int index, float t, float speed, in RaidTurn? turn)
    {
        ref Actor actor  = ref _actors[index];
        bool      isBoss = index == _timeline.BossIndex;
        Vector2   at     = actor.Home;
        Sprite?   sprite = LoopFrame(actor.Visual?.IdleFrames, t + index * 70f, IdleFrameMs);
        Sprite?   effect = null;
        float     sunk   = 0f;

        if (turn.HasValue && actor.Visual != null && actor.Visual.Attacks.Length > 0
            && TryFindSwing(turn.Value, index, actor.Visual, t, out RaidAct opening, out RaidAct act))
        {
            CharacterVisual.AttackMotion motion = MotionOf(actor.Visual, act);

            Vector2 reachAt = isBoss ? ReachOfBoss(turn.Value) : ReachOfParty(actor.Home);

            // 나서는 때는 거의 같고, 도착하는 때는 저마다 — 공격 동작이 절반쯤 왔을 때까지 다가간다. 다 멈춘 뒤 휘두르면 굼떠 보인다
            float departMs = turn.Value.StartMs + (opening.AtMs - _timeline.Acts[turn.Value.First].AtMs) * FollowRate;
            float arriveMs = opening.AtMs - Windup(MotionOf(actor.Visual, opening)) * 0.5f;

            float approach     = (t - departMs) / (arriveMs - departMs);
            float sinceTurnHit = t - turn.Value.LastHitMs;

            if (opening.Hit.SkillTID == BurrowSkillTid)
            {
                (at, sunk) = BurrowInTurn(actor.Home, reachAt, approach, sinceTurnHit);
            }
            else
            {
                at = PositionInTurn(actor.Home, reachAt, approach, sinceTurnHit);
            }

            if (t >= departMs)
            {
                PickSwingFrame(actor.Visual, motion, t - act.AtMs, Windup(motion), t, ref sprite, ref effect);
            }
        }

        float flinch = Mathf.Clamp01(1f - (t - actor.LastHitMs) / FlinchMs);

        actor.View.SetPose(sprite, sunk > 0f ? null : effect, t >= actor.LastHitMs ? flinch * flinch : 0f);
        actor.View.SetSunk(sunk);
        actor.View.SetHitFx(OnceFrame(actor.HitFrames, t - actor.LastHitMs, HitFxMs), hitFxPixelScale);

        // 빨리 감는 만큼 길게 잡아 실제로 보이는 시간을 지킨다
        float healMs = HealFxMs * Mathf.Max(1f, speed / MaxHealSpeed);

        actor.View.SetHealFx(OnceFrame(_healFrames, t - actor.LastSipMs, healMs), partyPixelScale);

        Fall(actor.View, isBoss, t - _timeline.DeathMsOf(index));
        Project(ref actor, at);

        // 같은 줄에 서면 아군이 앞이다 — 보스가 커서 가운데 사람을 가린다(2026-12-14 사용자)
        if (isBoss)
        {
            actor.Depth -= 1f;
        }
    }

    // 이번 턴에 이 배우가 하는 공격을 찾는다. 이번 턴에 때리지 않으면 false
    //   opening : 첫 공격 — 나서는 때를 정한다
    //   current : 지금 휘두르는 공격 — 다음 공격의 동작이 시작되기 전까지는 앞의 것이다
    private bool TryFindSwing(in RaidTurn turn, int index, CharacterVisual visual, float t, out RaidAct opening, out RaidAct current)
    {
        bool found = false;

        opening = default;
        current = default;

        for (int i = turn.First; i <= turn.Last; i++)
        {
            RaidAct act = _timeline.Acts[i];

            if (act.Hit.AttackerIndex != index)
            {
                continue;
            }

            if (!found)
            {
                opening = act;
                current = act;
                found   = true;
            }
            else if (t >= act.AtMs - Windup(MotionOf(visual, act)))
            {
                current = act;
            }
        }

        return found;
    }

    // 공격이 여럿인 캐릭터는 차례로 돌려 쓴다
    private static CharacterVisual.AttackMotion MotionOf(CharacterVisual visual, in RaidAct act) => visual.Attacks[act.Swing % visual.Attacks.Length];

    // 때리러 갔다 오는 동안의 자리
    //   approach     : 다가간 정도 (0 = 제자리, 1 = 보스 앞)
    //   sinceTurnHit : 이 턴의 마지막 타격에서 지난 시간 — 먼저 때린 배우도 기다렸다가 함께 돌아온다
    private static Vector2 PositionInTurn(Vector2 home, Vector2 reachAt, float approach, float sinceTurnHit)
    {
        if (sinceTurnHit > RaidBattleTimeline.HoldMs)
        {
            return Vector2.Lerp(reachAt, home, Smooth((sinceTurnHit - RaidBattleTimeline.HoldMs) / RaidBattleTimeline.ReturnMs));
        }

        return Vector2.Lerp(home, reachAt, Smooth(approach));
    }

    // 땅굴로 때리러 갔다 오는 동안의 자리와 땅속에 잠긴 정도. 자리는 다 잠긴 동안 한 번에 옮긴다
    private static (Vector2 At, float Sunk) BurrowInTurn(Vector2 home, Vector2 reachAt, float approach, float sinceTurnHit)
    {
        bool  isReturning = sinceTurnHit > RaidBattleTimeline.HoldMs;
        float progress    = Mathf.Clamp01(isReturning ? (sinceTurnHit - RaidBattleTimeline.HoldMs) / RaidBattleTimeline.ReturnMs : approach);
        float sunk        = Smooth(Mathf.Min(progress, 1f - progress) / SinkRate);

        return (progress < 0.5f == isReturning ? reachAt : home, sunk);
    }

    // 달려 나감 → 공격 동작. 돌아오는 동안은 대기 자세 그대로다
    private static void PickSwingFrame(CharacterVisual visual, CharacterVisual.AttackMotion motion, float sinceHit, float windup, float t, ref Sprite? sprite, ref Sprite? effect)
    {
        if (motion.frames.Length == 0)
        {
            return;
        }

        if (sinceHit < -windup)
        {
            sprite = LoopFrame(visual.RunFrames, t, RunFrameMs) ?? sprite;

            return;
        }

        // 타격 전은 'windup'에 나눠 담고(타격 장면이 딱 타격 시각에 온다), 타격 뒤는 한 장씩
        int frame = sinceHit < 0f
            ? Mathf.FloorToInt((sinceHit + windup) / Mathf.Max(1f, windup) * motion.hitFrame)
            : motion.hitFrame + Mathf.FloorToInt(sinceHit / FrameMs);

        if (frame >= motion.frames.Length)
        {
            return;
        }

        sprite = motion.frames[frame];

        if (motion.effectFrames != null && motion.effectFrames.Length > 0)
        {
            effect = motion.effectFrames[frame * motion.effectFrames.Length / motion.frames.Length];
        }
    }

    // 타격 장면까지 걸리는 시간
    private static float Windup(CharacterVisual.AttackMotion motion) => Mathf.Min(motion.hitFrame * FrameMs, RaidBattleTimeline.MaxWindupMs);

    // 보스가 때릴 자리 — 맞는 사람 앞. 여럿을 한 번에 때리면 맨 앞사람 앞, 위아래로는 맞는 사람들의 가운데에 선다
    private Vector2 ReachOfBoss(in RaidTurn turn)
    {
        float front = float.NegativeInfinity;
        float depth = 0f;

        for (int i = turn.First; i <= turn.Last; i++)
        {
            Vector2 target = _actors[_timeline.Acts[i].Hit.TargetIndex].Home;

            front  = Mathf.Max(front, target.x);
            depth += target.y;
        }

        return new Vector2(front + bossReach, depth / (turn.Last - turn.First + 1));
    }

    // 보스 앞 — 셋이 함께 서므로 부채꼴로 벌린다. 서던 앞뒤 자리를 그대로 지키고, 위아래 두 명은 보스 옆으로 더 파고든다
    private Vector2 ReachOfParty(Vector2 home)
    {
        float side = Mathf.Abs(home.y - BossHome.y) / PartySideDepth; // 가운데 줄 0 → 바깥 줄 1

        return new Vector2(BossHome.x - partyReach + PartySideStep * side, home.y);
    }

    // 쓰러짐 — 아군은 뒤로 눕고 흐려진다, 보스는 무너지며 사라진다
    private static void Fall(RaidActorView view, bool isBoss, float sinceDeath)
    {
        if (sinceDeath < 0f)
        {
            view.SetFallen(0f, 1f);

            return;
        }

        float progress = Smooth(sinceDeath / (isBoss ? BossFallMs : FallMs));

        if (isBoss)
        {
            view.SetFallen(progress * 14f, Mathf.Min(0.99f, 1f - progress));
        }
        else
        {
            view.SetFallen(progress * 82f, Mathf.Lerp(0.99f, 0.4f, progress));
        }
    }

    // 무대 좌표(x, z) → 화면. 앞에 설수록 아래 · 크게 · 가운데에서 멀게
    private static void Project(ref Actor actor, Vector2 at)
    {
        float spread = 0.82f + 0.18f * at.y;
        float x      = CenterX + (at.x - CenterX) * spread;
        float y      = FloorBack + FloorDepth * at.y;

        actor.Depth = y;
        actor.View.Place(new Vector2(Mathf.Round(x), -Mathf.Round(y)), 0.72f + 0.4f * at.y);
    }

    // 뒤에 선 배우부터 그린다 — 순서가 바뀐 것만 옮긴다(배우가 넷뿐이라 삽입 정렬이면 된다)
    private void SortByDepth()
    {
        for (int i = 1; i < _order.Length; i++)
        {
            for (int k = i; k > 0 && _actors[_order[k]].Depth < _actors[_order[k - 1]].Depth; k--)
            {
                (_order[k], _order[k - 1]) = (_order[k - 1], _order[k]);
            }
        }

        for (int i = 0; i < _order.Length; i++)
        {
            Transform view = _actors[_order[i]].View.transform;

            if (view.GetSiblingIndex() != i)
            {
                view.SetSiblingIndex(i);
            }
        }
    }

    // 되풀이하는 그림의 지금 장
    private static Sprite? LoopFrame(Sprite[]? frames, float t, float frameMs)
    {
        if (frames == null || frames.Length == 0)
        {
            return null;
        }

        int index = Mathf.FloorToInt(t / frameMs) % frames.Length;

        return frames[index < 0 ? index + frames.Length : index];
    }

    // 한 번 터지는 그림의 지금 장. 끝났거나 시작 전이면 null
    private static Sprite? OnceFrame(Sprite[] frames, float since, float durationMs)
        => frames.Length == 0 || since < 0f || since >= durationMs
            ? null
            : frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(since / durationMs * frames.Length))];

    private static float Smooth(float value)
    {
        float v = Mathf.Clamp01(value);

        return v * v * (3f - 2f * v);
    }

    #endregion
}
