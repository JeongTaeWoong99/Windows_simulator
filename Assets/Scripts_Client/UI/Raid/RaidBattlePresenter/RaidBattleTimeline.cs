using System;
using System.Collections.Generic;
using MikaProtocol;
using UnityEngine;

// 공격 한 번 — 서버 기록 한 줄에 화면에서 보일 시각을 붙인 것
public readonly struct RaidAct
{
    public readonly RaidHitInfo Hit;
    public readonly float       AtMs;  // 화면에서 맞는 시각. 서버 시각('Hit.ElapsedMs')과 다르다
    public readonly int         Swing; // 때린 쪽의 몇 번째 공격인가 (0부터)

    // 흡혈한 뒤 때린 쪽의 체력. 흡혈이 없으면('Hit.AttackerHeal' 0) 뜻이 없다 — 서버는 회복량만 준다
    public readonly int AttackerHealth;

    public RaidAct(RaidHitInfo hit, float atMs, int swing, int attackerHealth)
    {
        Hit            = hit;
        AtMs           = atMs;
        Swing          = swing;
        AttackerHealth = attackerHealth;
    }
}

// 물약 한 모금 — 서버 기록에 화면에서 보일 시각을 붙인 것 (#189)
public readonly struct RaidSip
{
    public readonly RaidPotionUseInfo Use;
    public readonly float             AtMs;

    public RaidSip(RaidPotionUseInfo use, float atMs)
    {
        Use  = use;
        AtMs = atMs;
    }
}

// 턴 하나 — 'Acts'의 First ~ Last번. 아군 턴은 다 같이 나가 때리고, 보스 턴은 공격 한 번이다(전체 공격이면 맞은 수만큼 줄이 있다).
public readonly struct RaidTurn
{
    public readonly int   First;
    public readonly int   Last;
    public readonly float StartMs;   // 나서기 시작하는 시각
    public readonly float LastHitMs; // 마지막 타격 — 나갔던 배우가 모두 여기서부터 함께 돌아온다

    public RaidTurn(int first, int last, float startMs, float lastHitMs)
    {
        First     = first;
        Last      = last;
        StartMs   = startMs;
        LastHitMs = lastHitMs;
    }
}

// 서버가 준 전투 기록을 재생하기 좋게 정리한 것 — 무엇을 언제 보여 줄지 · 언제 쓰러지는지 · 얼마를 때렸는지. (순수 계산 · 화면을 모른다)
//
// 싸우는 번호는 서버와 같다 — 0부터 편성 순서, 마지막이 보스다.
//
// ■ 화면 시각을 새로 매긴다 — 아군 다 같이 ↔ 보스 (2026-12-13 사용자)
//   서버 전투는 저마다의 공격 주기로 동시에 때려 시각이 겹친다. 그대로 재생하면 아군과 보스의 동작이 뒤섞여 읽히지 않는다.
//   그래서 서버가 준 **순서와 피해는 그대로** 두고 시각만 다시 매긴다.
//   보스의 두 공격 사이에 온 아군 공격이 '내 턴' 하나다 — 다 같이 달려 나가 잇달아 때리고 함께 돌아온다. 모두 제자리에 선 뒤 보스가 나선다.
// ■ 남은 시간은 한 속도로 흐른다
//   한 바퀴(내 턴 + 보스 턴)의 길이가 보스의 공격 주기(3.2초)와 비슷해, 화면 시각이 서버 시각과 거의 나란히 간다.
//   남는 차이는 전투 전체에 고르게 편다('ServerMsAt') — 타격마다 맞추면 시계가 빨라졌다 느려졌다 한다.
//   공격이 잦은 보스(갱도 박쥐 군주 0.8초)는 턴이 네 배로 늘어 60초 전투가 두 배 넘게 길어진다 — 그만큼 재생을 빨리 돌린다('Pace').
public sealed class RaidBattleTimeline
{
    #region 공격의 시간 (ms)

    public const float MaxWindupMs = 460f; // 타격 전 동작의 최대 길이
    public const float HoldMs      = 160f; // 턴의 마지막 타격 뒤 그 자리에 머무는 시간
    public const float ReturnMs    = 260f; // 제자리로 돌아가는 시간

    private const float LeadMs    = 700f;                // 나서서 첫 타격까지 — 달려 나가기 + 'MaxWindupMs'
    private const float TailMs    = HoldMs + ReturnMs;   // 때리고 제자리에 서기까지
    private const float TurnGapMs = 140f;                // 턴이 바뀔 때 모두 제자리에 서 있는 시간
    private const float StaggerMs = 170f;                // 내 턴 — 앞사람의 타격과 다음 사람의 타격 사이
    private const float SipMs     = 240f;                // 맞고 물약을 마시기까지 — 피해 숫자를 먼저 읽는다. 'TailMs'보다 짧아 다음 턴 전에 끝난다
    private const float MaxPace   = 2.2f;                // 이보다 빨리 돌리면 동작을 알아볼 수 없다
    private const float ComboMs   = 520f;                // 내 턴 — 한 사람이 잇달아 때리는 간격. 'MaxWindupMs'보다 길어야 동작이 잘리지 않는다

    #endregion

    private readonly RaidAct[]      _acts;
    private readonly List<RaidTurn> _turns = new List<RaidTurn>();
    private readonly List<RaidSip>  _sips  = new List<RaidSip>();
    private readonly int[]          _dealt;   // 때린 쪽마다 준 피해 합
    private readonly float[]        _deathMs; // 쓰러지는 화면 시각. 살아남았으면 무한대
    private readonly int            _durationMs;
    private readonly float          _decidedMs; // 승패가 갈리는 화면 시각 — 남은 시간이 여기서 멈춘다

    public RaidBattleTimeline(S_RaidChallengeResponse battle)
    {
        BossIndex   = battle.Party.Count;
        Count       = BossIndex + 1;
        _durationMs = battle.DurationMs;
        _acts       = new RaidAct[battle.Hits.Count];
        _dealt      = new int[Count];
        _deathMs    = new float[Count];

        for (int i = 0; i < Count; i++)
        {
            _deathMs[i] = float.PositiveInfinity;
        }

        var   swings  = new int[Count];
        var   health  = new int[Count];   // 배우마다 지금 체력 — 흡혈한 뒤의 체력을 셈한다
        var   maximum = new int[Count];
        var   lastOwn = new float[Count]; // 배우마다 앞선 타격 시각
        float startMs = 0f;               // 이번 턴이 시작하는 시각

        for (int i = 0; i < Count; i++)
        {
            maximum[i] = i == BossIndex ? battle.BossInitialHealth : battle.Party[i].InitialHealth;
            health[i]  = maximum[i];
        }

        for (int first = 0; first < _acts.Length;)
        {
            int   last = LastOfTurn(battle.Hits, first);
            float atMs = startMs + LeadMs;

            Array.Fill(lastOwn, float.NegativeInfinity);

            for (int i = first; i <= last; i++)
            {
                RaidHitInfo hit     = battle.Hits[i];
                bool        isSplit = i > first && IsSameSwing(battle.Hits[i - 1], hit); // 앞줄과 한 번에 때린 것 — 같은 시각 · 같은 동작

                if (i > first && !isSplit)
                {
                    atMs = Mathf.Max(atMs + StaggerMs, lastOwn[hit.AttackerIndex] + ComboMs);
                }

                if (!isSplit)
                {
                    swings[hit.AttackerIndex]++;
                }

                health[hit.TargetIndex]   = hit.TargetHealth;
                health[hit.AttackerIndex] = Mathf.Min(maximum[hit.AttackerIndex], health[hit.AttackerIndex] + hit.AttackerHeal);

                _acts[i]                    = new RaidAct(hit, atMs, swings[hit.AttackerIndex] - 1, health[hit.AttackerIndex]);
                _dealt[hit.AttackerIndex]  += hit.Damage;
                lastOwn[hit.AttackerIndex]  = atMs;

                if (hit.TargetHealth <= 0)
                {
                    _deathMs[hit.TargetIndex] = atMs;
                }

                // 물약은 이 타격을 맞고 마신 것이다 — 서버 기록도 시간순이라 앞에서부터 하나씩 짝을 맞춘다
                if (_sips.Count < battle.PotionUses.Count && IsSipAfter(hit, battle.PotionUses[_sips.Count]))
                {
                    RaidPotionUseInfo use = battle.PotionUses[_sips.Count];

                    health[use.TargetIndex] = use.TargetHealth;
                    _sips.Add(new RaidSip(use, atMs + SipMs));
                }
            }

            _turns.Add(new RaidTurn(first, last, startMs, atMs));

            EndMs   = atMs + TailMs;
            startMs = EndMs + TurnGapMs;
            first   = last + 1;
        }

        // 시간 초과는 마지막 타격 뒤에도 60초까지 흐른다
        bool timedOut = battle.Outcome == ERaidBattleOutcome.TimeLimitReached;

        _decidedMs = timedOut || _turns.Count == 0 ? EndMs : _turns[_turns.Count - 1].LastHitMs;

        Pace = Mathf.Clamp(EndMs / Mathf.Max(1f, _durationMs), 1f, MaxPace);
    }

    // 보여 줄 순서대로 — 서버가 준 순서 그대로다
    public IReadOnlyList<RaidAct> Acts => _acts;

    // 마신 물약 — 화면 시각 순
    public IReadOnlyList<RaidSip> Sips => _sips;

    // 재생을 빨리 돌리는 배수 — 화면이 서버 전투보다 긴 만큼이다. 공격 주기가 3.2초쯤인 보스는 1에 가깝다
    public float Pace { get; }

    // 보스의 번호 — 편성 인원 수와 같다
    public int BossIndex { get; }

    // 싸우는 수 (편성 + 보스)
    public int Count { get; }

    // 마지막 턴이 끝나 모두 제자리로 돌아온 화면 시각
    public float EndMs { get; }

    public int DamageDealtBy(int index) => _dealt[index];

    public float DeathMsOf(int index) => _deathMs[index];

    // 화면 시각 't'의 턴. 모두 제자리에 서 있으면 false — 아군과 보스의 턴이 겹치는 일은 없다
    public bool TryFindTurn(float t, out RaidTurn turn)
    {
        foreach (RaidTurn candidate in _turns)
        {
            if (t < candidate.LastHitMs + TailMs)
            {
                turn = candidate;

                return t >= candidate.StartMs;
            }
        }

        turn = default;

        return false;
    }

    // 화면 시각 → 서버 전투 시각. 남은 시간 표시가 쓴다 — 처음부터 끝까지 한 속도로 흘러, 승패가 갈리는 순간 결과 창의 기록("9.6초 만에")과 맞는다.
    public float ServerMsAt(float t) => Mathf.InverseLerp(0f, _decidedMs, t) * _durationMs;

    // 'first'에서 시작한 턴의 마지막 줄. 아군은 보스가 때리기 전까지, 보스는 공격 한 번(전체 공격이면 맞은 수만큼)이다
    private int LastOfTurn(List<RaidHitInfo> hits, int first)
    {
        bool isBoss = hits[first].AttackerIndex == BossIndex;
        int  last   = first;

        while (last + 1 < hits.Count && (isBoss ? IsSameSwing(hits[last], hits[last + 1]) : hits[last + 1].AttackerIndex != BossIndex))
        {
            last++;
        }

        return last;
    }

    // 'use'가 'hit'을 맞고 마신 물약인가 — 같은 시각에 여럿이 맞으므로 남은 체력까지 맞춰 본다
    private static bool IsSipAfter(RaidHitInfo hit, RaidPotionUseInfo use)
        => use.ElapsedMs == hit.ElapsedMs && use.TargetIndex == hit.TargetIndex && use.TargetHealth - use.Heal == hit.TargetHealth;

    // 두 줄이 한 번의 공격인가 — 전체 공격은 맞은 캐릭터마다 한 줄씩 같은 시각으로 온다(#136 · PR #177)
    // ※ 보스의 스킬과 평타가 같은 시각에 겹칠 수 있다(서버는 스킬을 먼저 적는다) — 스킬 번호까지 같아야 한 번이다
    private static bool IsSameSwing(RaidHitInfo a, RaidHitInfo b)
        => a.AttackerIndex == b.AttackerIndex && a.ElapsedMs == b.ElapsedMs && a.SkillTID == b.SkillTID;
}
