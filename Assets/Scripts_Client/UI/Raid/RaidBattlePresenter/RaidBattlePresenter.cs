using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using MikaProtocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 전투 화면 — 서버가 이미 끝낸 전투를 처음부터 재생하고, 끝나면 결과 창을 띄운다. 여기서는 아무것도 판정하지 않는다.
//
// ■ 시계 하나
//   화면 시각 't'(ms)를 매 프레임 올리며 무대('RaidBattleStage')를 그 시각으로 그리고, 지나간 타격을 순서대로 반영한다.
//   서버 전투 시각과는 조금 다르다 — 아군 다 같이 ↔ 보스로 번갈아 움직이게 'RaidBattleTimeline'이 다시 매긴 시각이다.
//   배속과 재생 배수('RaidBattleTimeline.Pace')는 't'가 오르는 속도만 바꾼다. 시작 연출 동안은 't'가 음수다.
// ■ 판 전체를 덮는다 — 재생 중에는 닫을 수 없다. 결과 창의 버튼으로 나간다.
public class RaidBattlePresenter : MonoBehaviour
{
    private const float IntroMs       = 1300f; // 시작 연출 — 't'는 여기서부터 0까지 올라온다
    private const float IntroHideMs   = 250f;  // 첫 움직임 직전에 글자를 치운다
    private const float OutroMs       = 700f;  // 마지막 공격이 제자리로 돌아온 뒤, 결과 창까지
    private const float MaxStepMs     = 100f;  // 한 프레임에 이보다 많이 건너뛰지 않는다 — 창을 끌거나 멈췄다 돌아와도 이어서 보인다
    private const int   LastSecondsMs = 10_000;
    private const float HitSoundGap   = 0.06f; // 타격 소리 사이의 최소 간격(초) — 전체 공격 · 빨리 감기에서 같은 소리가 겹쳐 커지지 않게

    private static readonly int[] Speeds = { 1, 2, 3 };

    [CenterHeader("무대")]
    [SerializeField, Tooltip("전투 무대")]
    private RaidBattleStage stage = null!;

    [CenterHeader("위쪽 줄")]
    [SerializeField, Tooltip("남은 시간 — '42.3'")]
    private TMP_Text timeText = null!;

    [SerializeField, Tooltip("보스 이름과 레벨")]
    private TMP_Text bossNameText = null!;

    [SerializeField, Tooltip("보스 체력 — '120 / 230'")]
    private TMP_Text bossHealthText = null!;

    [SerializeField, Tooltip("보스 체력 막대")]
    private RaidHealthBarView bossHealthBar = null!;

    [SerializeField, Tooltip("배속 버튼 3개 — 왼쪽부터 ×1 · ×2 · ×3")]
    private Button[] speedButtons = null!;

    [CenterHeader("파티")]
    [SerializeField, Tooltip("파티 카드 3개 — 왼쪽이 1번")]
    private RaidPartyCardView[] cards = null!;

    [SerializeField, Tooltip("오른쪽 아래 — 가져온 물약과 남은 수")]
    private RaidBattlePotionView potions = null!;

    [CenterHeader("시작 연출 · 결과")]
    [SerializeField, Tooltip("시작할 때 무대를 덮는 어두운 막과 보스 이름")]
    private CanvasGroup intro = null!;

    [SerializeField, Tooltip("시작 연출의 보스 이름")]
    private TMP_Text introNameText = null!;

    [SerializeField, Tooltip("결과 창")]
    private RaidResultPresenter result = null!;

    [CenterHeader("색")]
    [SerializeField, Tooltip("남은 시간 — 보통")]
    private Color timeColor = new Color32(0xF4, 0xE8, 0xCE, 0xFF);

    [SerializeField, Tooltip("남은 시간 — 10초 이하")]
    private Color lastSecondsColor = new Color32(0xFF, 0x9B, 0x90, 0xFF);

    private PlayerDataModel _data  = null!;
    private SoundManager    _sound = null!;

    private S_RaidChallengeResponse  _battle = null!; // 재생 중인 전투
    private CancellationTokenSource? _playCts;

    private int  _speed = 1; // 앱을 켜 둔 동안 유지한다 — 다음 전투도 고른 배속으로
    private int  _shownTenths;
    private bool _isWired;

    private float _nextHitSoundTime;

    public bool IsOpen => gameObject.activeSelf;

    // 재생이 끝나 결과 창이 떠 있다
    public bool IsFinished => result.IsOpen;

    // 결과 창의 [다시 도전] — 요청은 'RaidPartyPanelPresenter'가 보낸다
    public event Action? RetryRequested;

    // 전투를 처음부터 재생한다 (도전 응답을 받은 RaidPartyPanelPresenter)
    public void Play(S_RaidChallengeResponse battle)
    {
        Wire();
        StopPlaying();

        _battle = battle;

        result.Hide();
        gameObject.SetActive(true);

        _playCts = new CancellationTokenSource();
        PlayAsync(new RaidBattleTimeline(battle), _playCts.Token).Forget();
    }

    // 화면을 닫는다 (결과 창 [확인] · RaidCanvasView)
    // ※ 연출 없이 끈다 — 뒤에 레이드 화면이 그대로 있어 흐려지면 둘이 겹쳐 보인다.
    public void Close() => gameObject.SetActive(false);

    // 재생을 멈춘다 (Unity 메시지)
    private void OnDisable()
    {
        StopPlaying();
    }

    // 참조 확보 → 배선 (Play에서 한 번). 평소 꺼져 있어 'Start'를 기다리면 첫 장면에 늦는다.
    private void Wire()
    {
        if (_isWired)
        {
            return;
        }

        _isWired = true;

        this.RequireRef(stage,          nameof(stage));
        this.RequireRef(timeText,       nameof(timeText));
        this.RequireRef(bossNameText,   nameof(bossNameText));
        this.RequireRef(bossHealthText, nameof(bossHealthText));
        this.RequireRef(bossHealthBar,  nameof(bossHealthBar));
        this.RequireRef(potions,        nameof(potions));
        this.RequireRef(intro,          nameof(intro));
        this.RequireRef(introNameText,  nameof(introNameText));
        this.RequireRef(result,         nameof(result));

        _data  = Services.Get<PlayerDataModel>();
        _sound = Services.Get<SoundManager>();

        for (int i = 0; i < speedButtons.Length; i++)
        {
            int speed = Speeds[i];

            speedButtons[i].onClick.AddListener(() => SetSpeed(speed));
        }

        stage.SkillStarted    += () => _sound.PlaySfx(Sounds.RaidSkill);
        result.Closed         += Close;
        result.RetryRequested += () => RetryRequested?.Invoke();

        SetSpeed(_speed);
    }

    private void StopPlaying()
    {
        _playCts?.Cancel();
        _playCts?.Dispose();
        _playCts = null;
    }

    // 고른 배속은 누를 수 없게 둔다 — 버튼의 비활성 색이 곧 '고름' 표시다
    private void SetSpeed(int speed)
    {
        _speed = speed;

        for (int i = 0; i < speedButtons.Length; i++)
        {
            speedButtons[i].interactable = Speeds[i] != speed;
        }
    }

    #region 재생

    private async UniTaskVoid PlayAsync(RaidBattleTimeline timeline, CancellationToken ct)
    {
        stage.Setup(_battle, timeline, _data);
        SetupHud();
        _sound.PlaySfx(Sounds.RaidStart);

        float end     = timeline.EndMs + OutroMs;
        int   nextAct = 0;
        int   nextSip = 0;

        for (float t = -IntroMs; t < end; t += Mathf.Min(MaxStepMs, Time.unscaledDeltaTime * 1000f) * SpeedAt(t, timeline))
        {
            float speed = SpeedAt(t, timeline);

            for (; nextAct < timeline.Acts.Count && timeline.Acts[nextAct].AtMs <= t; nextAct++)
            {
                ApplyHit(timeline.Acts[nextAct], timeline.BossIndex, speed);
            }

            for (; nextSip < timeline.Sips.Count && timeline.Sips[nextSip].AtMs <= t; nextSip++)
            {
                ApplySip(timeline.Sips[nextSip], speed);
            }

            stage.Draw(t, speed);
            DrawTime(timeline.ServerMsAt(t));
            intro.alpha = Mathf.Clamp01((-IntroHideMs - t) / IntroHideMs);

            await UniTask.NextFrame(ct);
        }

        _sound.PlaySfx(_battle.Outcome == ERaidBattleOutcome.Victory ? Sounds.RaidVictory : Sounds.RaidDefeat);
        result.Show(_battle, timeline);
    }

    // 지금 재생 속도 — 시작 연출은 고른 배속만 따른다(보스 이름을 읽을 시간이다)
    private float SpeedAt(float t, RaidBattleTimeline timeline) => t < 0f ? _speed : _speed * timeline.Pace;

    // 타격 하나 — 무대의 숫자 · 흔들림과 위아래 체력 표시
    private void ApplyHit(in RaidAct act, int bossIndex, float speed)
    {
        RaidHitInfo hit = act.Hit;

        stage.OnHit(act, speed);
        PlayHitSound(hit, bossIndex);
        DrawHealth(hit.TargetIndex, hit.TargetHealth, bossIndex);

        if (hit.AttackerHeal > 0)
        {
            DrawHealth(hit.AttackerIndex, act.AttackerHealth, bossIndex);
        }
    }

    // 쓰러뜨린 타격은 쓰러지는 소리까지, 나머지는 때리는 소리만
    private void PlayHitSound(RaidHitInfo hit, int bossIndex)
    {
        if (Time.unscaledTime >= _nextHitSoundTime)
        {
            _nextHitSoundTime = Time.unscaledTime + HitSoundGap;
            _sound.PlaySfx(hit.AttackerIndex == bossIndex ? Sounds.RaidBossHit : Sounds.RaidHit);
        }

        if (hit.TargetHealth <= 0)
        {
            _sound.PlaySfx(hit.TargetIndex == bossIndex ? Sounds.RaidBossDown : Sounds.RaidAllyDown);
        }
    }

    // 물약 하나 — 무대의 회복 이펙트 · 파티 카드 · 남은 물약 (마시는 것은 아군뿐이다)
    private void ApplySip(in RaidSip sip, float speed)
    {
        int index = sip.Use.TargetIndex;

        stage.OnSip(sip, speed);
        DrawHealth(index, sip.Use.TargetHealth, _battle.Party.Count);
        potions.Use(sip.Use.ItemTID);
        _sound.PlaySfx(Sounds.RaidHeal);

        if (index < cards.Length)
        {
            cards[index].PlayHeal();
        }
    }

    // 배우 하나의 남은 체력 — 보스는 위쪽 막대, 아군은 아래 카드
    private void DrawHealth(int index, int health, int bossIndex)
    {
        if (index == bossIndex)
        {
            DrawBossHealth(health, instant: false);
        }
        else if (index < cards.Length)
        {
            cards[index].SetHealth(health, _battle.Party[index].InitialHealth);
        }
    }

    #endregion

    #region 위아래 표시

    private void SetupHud()
    {
        RaidModel     raid = Services.Get<RaidModel>();
        RaidBossInfo? boss = raid.FindBoss(_battle.BossTID);
        string        name = RaidModel.BossName(_battle.BossTID);

        bossNameText.text  = boss != null ? $"{name}  Lv.{boss.Level}" : name;
        introNameText.text = name;
        _shownTenths       = -1;

        DrawBossHealth(_battle.BossInitialHealth, instant: true);
        potions.Bind(raid.BroughtPotions);

        List<RaidParticipantInfo> party = _battle.Party;

        for (int i = 0; i < cards.Length; i++)
        {
            bool used = i < party.Count;

            cards[i].gameObject.SetActive(used);

            if (used)
            {
                long id = party[i].CharacterId;

                cards[i].Bind(ItemIconContent.ForCharacter(_data.GetCharacterTid(id)),
                              $"{Lang.Format("UI.Raid.Order", i + 1)} {_data.GetCharacterName(id)}",
                              party[i].InitialHealth);
            }
        }
    }

    private void DrawBossHealth(int health, bool instant)
    {
        bossHealthText.text = $"{health:N0} / {_battle.BossInitialHealth:N0}";
        bossHealthBar.Set((float)health / Mathf.Max(1, _battle.BossInitialHealth), instant);
    }

    // 남은 시간 — 0.1초 자리가 바뀔 때만 글자를 만든다.
    //   serverMs : 서버 전투 시각 — 승패를 가른 60초는 이 시각으로 센 것이다
    private void DrawTime(float serverMs)
    {
        int leftMs = RaidModel.BattleTimeLimit - Mathf.RoundToInt(serverMs);
        int tenths = Mathf.CeilToInt(leftMs / 100f);

        if (tenths == _shownTenths)
        {
            return;
        }

        _shownTenths   = tenths;
        timeText.text  = $"{tenths / 10f:0.0}";
        timeText.color = leftMs <= LastSecondsMs ? lastSecondsColor : timeColor;
    }

    #endregion
}
