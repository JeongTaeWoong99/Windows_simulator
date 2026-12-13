using GameData;

namespace WSGameServer;

/// <summary>
/// 전투원 하나 — 보스와 캐릭터가 같은 모양이다(T-228). 보스가 가질 수 있는 것은 캐릭터도 가질 수 있다.
/// </summary>
public sealed record RaidFighter(int Attack, int MaxHealth, int AttackIntervalMs)
{
    /// <summary>쿨타임마다 쓰는 스킬. 목록 순서가 같은 시각의 순서다.</summary>
    public IReadOnlyList<ActiveSkill> Skills { get; init; } = [];

    /// <summary>평타로 깎은 체력 × 이 값(‰)만큼 회복한다.</summary>
    public int LifeStealPermille { get; init; }
}

public enum RaidBattleOutcome
{
    Victory,
    PartyDefeated,
    TimeLimitReached,
}

/// <summary>참가자 번호는 0부터 시작하는 편성 순서이며, 보스 번호는 파티 인원수와 같다. SkillTid 0은 평타다. AttackerHeal은 때린 쪽이 흡혈로 회복한 양이다.</summary>
public readonly record struct RaidBattleHit(int ElapsedMs, int AttackerIndex, int TargetIndex, int Damage, int TargetHealth,
                                            int SkillTid = 0, int AttackerHeal = 0);

public sealed record RaidBattleResult(
    RaidBattleOutcome Outcome,
    int DurationMs,
    IReadOnlyList<int> RemainingPartyHealth,
    int RemainingBossHealth,
    IReadOnlyList<RaidBattleHit> Hits);

public static class RaidBattleSimulator
{
    private const int TimeLimitMs = 60_000;
    private const int MaxPartySize = 3;
    private const int Permille = 1000;

    // 행동 번호 = 전투원 × 칸 수 + 칸. 칸 0..스킬 수-1 = 스킬, 마지막 칸 = 평타.
    // 행동 번호가 곧 같은 시각의 순서다 — 편성 순서 → 보스, 같은 전투원 안에서는 스킬(목록 순) → 평타.
    public static RaidBattleResult Simulate(IReadOnlyList<RaidFighter> party, RaidFighter boss, int skillFirstUseMs = 0)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (party.Count is < 1 or > MaxPartySize)
        {
            throw new ArgumentOutOfRangeException(nameof(party), "레이드 파티는 1~3명이어야 합니다.");
        }

        if (skillFirstUseMs is < 0 or > TimeLimitMs)
        {
            throw new ArgumentOutOfRangeException(nameof(skillFirstUseMs), "스킬 첫 사용 시각은 0~60초여야 합니다.");
        }

        int bossIndex = party.Count;
        RaidFighter[] fighters = [.. party, boss];
        int[] health = new int[fighters.Length];
        for (int index = 0; index < fighters.Length; index++)
        {
            Validate(fighters[index], index == bossIndex ? nameof(boss) : nameof(party));
            health[index] = fighters[index].MaxHealth;
        }

        int slots = fighters.Max(fighter => fighter.Skills.Count) + 1;
        int basicSlot = slots - 1;
        var hits = new List<RaidBattleHit>();
        var turns = new PriorityQueue<int, (long ElapsedMs, int Rank)>();
        for (int index = 0; index < fighters.Length; index++)
        {
            for (int skill = 0; skill < fighters[index].Skills.Count; skill++)
            {
                Schedule(index * slots + skill, skillFirstUseMs);
            }

            Schedule(index * slots + basicSlot, fighters[index].AttackIntervalMs);
        }

        while (turns.TryDequeue(out int action, out var turn) && turn.ElapsedMs <= TimeLimitMs)
        {
            int actor = action / slots;
            int slot = action % slots;
            if (health[actor] == 0)
            {
                continue;
            }

            int elapsedMs = (int)turn.ElapsedMs;
            var fighter = fighters[actor];
            if (slot == basicSlot)
            {
                Strike(elapsedMs, actor, FirstAliveOpponent(actor), fighter.Attack, 0, fighter.LifeStealPermille);
                Schedule(action, turn.ElapsedMs + fighter.AttackIntervalMs);
            }
            else
            {
                UseSkill(elapsedMs, actor, fighter.Skills[slot]);
                Schedule(action, turn.ElapsedMs + fighter.Skills[slot].CooldownMs);
            }

            if (health[bossIndex] == 0)
            {
                return Finish(RaidBattleOutcome.Victory, elapsedMs);
            }

            if (FirstAlive(0, bossIndex) < 0)
            {
                return Finish(RaidBattleOutcome.PartyDefeated, elapsedMs);
            }
        }

        return Finish(RaidBattleOutcome.TimeLimitReached, TimeLimitMs);

        void Schedule(int action, long elapsedMs) => turns.Enqueue(action, (elapsedMs, action));

        // 흡혈은 넘친 피해를 뺀 실제 깎은 체력에만 붙고, 최대 체력을 넘지 않는다.
        void Strike(int elapsedMs, int attacker, int target, int attack, int skillTid, int lifeStealPermille)
        {
            int damage = Math.Min(attack, health[target]);
            health[target] -= damage;
            int heal = Math.Min((int)((long)damage * lifeStealPermille / Permille), fighters[attacker].MaxHealth - health[attacker]);
            health[attacker] += heal;
            hits.Add(new RaidBattleHit(elapsedMs, attacker, target, damage, health[target], skillTid, heal));
        }

        void UseSkill(int elapsedMs, int actor, ActiveSkill skill)
        {
            // 배율을 곱한 피해가 0이 되면 1로 올린다 — 스킬이 아무 일도 하지 않는 로그를 남기지 않는다.
            int attack = (int)Math.Max(1, (long)fighters[actor].Attack * skill.DamagePermille / Permille);
            var (from, to) = OpponentRange(actor);
            if (skill.Target == SkillTarget.All)
            {
                for (int target = from; target < to; target++)
                {
                    if (health[target] > 0)
                    {
                        Strike(elapsedMs, actor, target, attack, skill.SkillTid, 0);
                    }
                }

                return;
            }

            int single = skill.Target == SkillTarget.Back ? LastAlive(from, to) : FirstAlive(from, to);
            Strike(elapsedMs, actor, single, attack, skill.SkillTid, 0);
        }

        (int From, int To) OpponentRange(int actor) => actor < bossIndex ? (bossIndex, bossIndex + 1) : (0, bossIndex);

        int FirstAliveOpponent(int actor)
        {
            var (from, to) = OpponentRange(actor);
            return FirstAlive(from, to);
        }

        int FirstAlive(int from, int to) => Array.FindIndex(health, from, to - from, hp => hp > 0);

        int LastAlive(int from, int to) => Array.FindLastIndex(health, to - 1, to - from, hp => hp > 0);

        RaidBattleResult Finish(RaidBattleOutcome outcome, int durationMs)
        {
            return new RaidBattleResult(outcome, durationMs, Array.AsReadOnly(health[..bossIndex]),
                                        health[bossIndex], hits.AsReadOnly());
        }
    }

    private static void Validate(RaidFighter fighter, string parameterName)
    {
        if (fighter.Attack <= 0 || fighter.MaxHealth <= 0 || fighter.AttackIntervalMs <= 0 || fighter.LifeStealPermille < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, "공격력, 최대 체력, 공격 주기는 양수, 흡혈은 0 이상이어야 합니다.");
        }

        foreach (var skill in fighter.Skills)
        {
            if (skill.DamagePermille <= 0 || skill.CooldownMs <= 0 ||
                skill.Target is not (SkillTarget.All or SkillTarget.Front or SkillTarget.Back))
            {
                throw new ArgumentOutOfRangeException(parameterName, $"스킬 값이 잘못됐습니다. SkillTid={skill.SkillTid}");
            }
        }
    }
}
