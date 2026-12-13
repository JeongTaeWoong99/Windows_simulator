using GameData;

namespace WSGameServer;

public readonly record struct RaidFighterStats(int Attack, int MaxHealth, int AttackIntervalMs);

/// <summary>DamagePermille은 보스 공격력에 곱하는 천분율이다.</summary>
public readonly record struct RaidBossSkill(int SkillTid, RaidSkillTarget Target, int DamagePermille, int CooldownMs);

/// <summary>주머니의 물약 한 종류. HealPermille은 마신 캐릭터 최대 체력에 곱하는 천분율이다(T-221).</summary>
public readonly record struct RaidPotion(int ItemTid, int HealPermille, int Count);

/// <summary>편성 전체가 같이 쓰는 물약 주머니와 자동 사용 기준(최대 체력 대비 천분율).</summary>
public sealed record RaidPotionPlan(IReadOnlyList<RaidPotion> Potions, int ThresholdPermille);

/// <summary>물약 사용 기록 — 같은 시각의 타격 바로 뒤에 일어난다.</summary>
public readonly record struct RaidPotionUse(int ElapsedMs, int TargetIndex, int ItemTid, int Heal, int TargetHealth);

public enum RaidBattleOutcome
{
    Victory,
    PartyDefeated,
    TimeLimitReached,
}

/// <summary>참가자 번호는 0부터 시작하는 편성 순서이며, 보스 번호는 파티 인원수와 같다. SkillTid 0은 평타다.</summary>
public readonly record struct RaidBattleHit(int ElapsedMs, int AttackerIndex, int TargetIndex, int Damage, int TargetHealth,
                                            int SkillTid = 0);

public sealed record RaidBattleResult(
    RaidBattleOutcome Outcome,
    int DurationMs,
    IReadOnlyList<int> RemainingPartyHealth,
    int RemainingBossHealth,
    IReadOnlyList<RaidBattleHit> Hits,
    IReadOnlyList<RaidPotionUse> PotionUses,
    IReadOnlyDictionary<int, int> UsedPotions);

public static class RaidBattleSimulator
{
    private const int TimeLimitMs = 60_000;
    private const int MaxPartySize = 3;
    private const int Permille = 1000;

    // 행동 번호: 0..파티-1 = 참가자, 파티 = 보스 평타, 파티+1+j = 보스 스킬 j.
    // 같은 시각이면 편성 순서 → 보스 스킬(목록 순) → 보스 평타 순이다.
    public static RaidBattleResult Simulate(IReadOnlyList<RaidFighterStats> party, RaidFighterStats boss,
                                            IReadOnlyList<RaidBossSkill>? skills = null, int skillFirstUseMs = 0,
                                            RaidPotionPlan? potions = null)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (party.Count is < 1 or > MaxPartySize)
        {
            throw new ArgumentOutOfRangeException(nameof(party), "레이드 파티는 1~3명이어야 합니다.");
        }

        skills ??= [];
        ValidateSkills(skills, skillFirstUseMs);

        int bossIndex = party.Count;
        RaidFighterStats[] fighters = [.. party, boss];
        int[] health = new int[fighters.Length];
        var hits = new List<RaidBattleHit>();
        var potionUses = new List<RaidPotionUse>();
        var usedPotions = new Dictionary<int, int>();
        // 큰 회복부터 쓴다 — 남은 개수는 여기서만 줄인다.
        var pouch = (potions?.Potions ?? []).Where(p => p.Count > 0).OrderByDescending(p => p.HealPermille).ToList();
        var turns = new PriorityQueue<int, (long ElapsedMs, int Rank)>();
        for (int index = 0; index < fighters.Length; index++)
        {
            ValidateFighter(fighters[index], index == bossIndex ? nameof(boss) : nameof(party));
            health[index] = fighters[index].MaxHealth;
        }

        for (int index = 0; index < bossIndex; index++)
        {
            turns.Enqueue(index, (fighters[index].AttackIntervalMs, index));
        }

        turns.Enqueue(bossIndex, (boss.AttackIntervalMs, BasicRank()));
        for (int skill = 0; skill < skills.Count; skill++)
        {
            turns.Enqueue(SkillActor(skill), (skillFirstUseMs, bossIndex + skill));
        }

        while (turns.TryDequeue(out int actor, out var turn) && turn.ElapsedMs <= TimeLimitMs)
        {
            int elapsedMs = (int)turn.ElapsedMs;
            if (actor < bossIndex)
            {
                if (health[actor] == 0)
                {
                    continue;
                }

                if (Strike(elapsedMs, actor, bossIndex, fighters[actor].Attack, 0))
                {
                    return Finish(RaidBattleOutcome.Victory, elapsedMs);
                }

                turns.Enqueue(actor, (turn.ElapsedMs + fighters[actor].AttackIntervalMs, actor));
                continue;
            }

            if (actor == bossIndex)
            {
                Strike(elapsedMs, bossIndex, FirstAlive(), boss.Attack, 0);
                turns.Enqueue(actor, (turn.ElapsedMs + boss.AttackIntervalMs, BasicRank()));
            }
            else
            {
                int skillIndex = actor - bossIndex - 1;
                UseSkill(elapsedMs, skills[skillIndex]);
                turns.Enqueue(actor, (turn.ElapsedMs + skills[skillIndex].CooldownMs, bossIndex + skillIndex));
            }

            if (FirstAlive() < 0)
            {
                return Finish(RaidBattleOutcome.PartyDefeated, elapsedMs);
            }
        }

        return Finish(RaidBattleOutcome.TimeLimitReached, TimeLimitMs);

        int BasicRank() => bossIndex + skills.Count;

        int SkillActor(int skill) => bossIndex + 1 + skill;

        // 대상이 쓰러졌으면 true를 돌려준다.
        bool Strike(int elapsedMs, int attacker, int target, int attack, int skillTid)
        {
            int damage = Math.Min(attack, health[target]);
            health[target] -= damage;
            hits.Add(new RaidBattleHit(elapsedMs, attacker, target, damage, health[target], skillTid));
            if (target < bossIndex && health[target] > 0)
            {
                TryDrink(elapsedMs, target);
            }

            return health[target] == 0;
        }

        // 맞은 직후 체력이 기준 이하면 1개를 마신다. 쓰러진 캐릭터는 마시지 못한다.
        void TryDrink(int elapsedMs, int target)
        {
            int max = fighters[target].MaxHealth;
            if (pouch.Count == 0 || (long)health[target] * Permille > (long)max * potions!.ThresholdPermille)
            {
                return;
            }

            var potion = pouch[0];
            int heal = (int)Math.Min(max - health[target], Math.Max(1, (long)max * potion.HealPermille / Permille));
            health[target] += heal;
            potionUses.Add(new RaidPotionUse(elapsedMs, target, potion.ItemTid, heal, health[target]));
            usedPotions[potion.ItemTid] = usedPotions.GetValueOrDefault(potion.ItemTid) + 1;
            if (potion.Count == 1)
            {
                pouch.RemoveAt(0);
                return;
            }

            pouch[0] = potion with { Count = potion.Count - 1 };
        }

        void UseSkill(int elapsedMs, RaidBossSkill skill)
        {
            // 배율을 곱한 피해가 0이 되면 1로 올린다 — 스킬이 아무 일도 하지 않는 로그를 남기지 않는다.
            int attack = (int)Math.Max(1, (long)boss.Attack * skill.DamagePermille / Permille);
            if (skill.Target == RaidSkillTarget.All)
            {
                for (int target = 0; target < bossIndex; target++)
                {
                    if (health[target] > 0)
                    {
                        Strike(elapsedMs, bossIndex, target, attack, skill.SkillTid);
                    }
                }

                return;
            }

            int single = skill.Target == RaidSkillTarget.Back ? LastAlive() : FirstAlive();
            Strike(elapsedMs, bossIndex, single, attack, skill.SkillTid);
        }

        int FirstAlive() => Array.FindIndex(health, 0, bossIndex, hp => hp > 0);

        int LastAlive() => Array.FindLastIndex(health, bossIndex - 1, bossIndex, hp => hp > 0);

        RaidBattleResult Finish(RaidBattleOutcome outcome, int durationMs)
        {
            return new RaidBattleResult(outcome, durationMs, Array.AsReadOnly(health[..bossIndex]),
                                        health[bossIndex], hits.AsReadOnly(),
                                        potionUses.AsReadOnly(), usedPotions);
        }
    }

    private static void ValidateFighter(RaidFighterStats stats, string parameterName)
    {
        if (stats.Attack <= 0 || stats.MaxHealth <= 0 || stats.AttackIntervalMs <= 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, "공격력, 최대 체력, 공격 주기는 양수여야 합니다.");
        }
    }

    private static void ValidateSkills(IReadOnlyList<RaidBossSkill> skills, int firstUseMs)
    {
        if (firstUseMs is < 0 or > TimeLimitMs)
        {
            throw new ArgumentOutOfRangeException(nameof(firstUseMs), "스킬 첫 사용 시각은 0~60초여야 합니다.");
        }

        foreach (var skill in skills)
        {
            if (skill.DamagePermille <= 0 || skill.CooldownMs <= 0 ||
                skill.Target is not (RaidSkillTarget.All or RaidSkillTarget.Front or RaidSkillTarget.Back))
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"보스 스킬 값이 잘못됐습니다. SkillTid={skill.SkillTid}");
            }
        }
    }
}
