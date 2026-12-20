using GameData;
using MikaUtils;

namespace WSGameServer;

public sealed class RaidCatalog : Singleton<RaidCatalog>
{
    private const int MinimumAttackIntervalMs = 100;
    private const int SkillFirstUseStepMs = 10;
    private const int BattleTimeLimitMs = 60_000;

    private Dictionary<int, RaidBossTableRow> _bosses = new();
    private Dictionary<int, RaidBoxReward> _boxRewards = new();
    private Dictionary<(RaidStatSource Source, int SourceTid, RaidStatType StatType), int> _stats = new();
    private readonly SkillCatalog _skills;
    private readonly bool _ownsSkills;

    public RaidCatalog() : this(null)
    {
    }

    /// <summary>스킬 카탈로그를 생략하면 새로 만들어 <see cref="LoadAll"/> 때 함께 적재한다. 넘기면 적재는 넘긴 쪽 몫이다.</summary>
    public RaidCatalog(SkillCatalog? skills)
    {
        _ownsSkills = skills is null;
        _skills = skills ?? new SkillCatalog();
    }

    public SkillCatalog Skills => _skills;

    public IReadOnlyCollection<RaidBossTableRow> Bosses => _bosses.Values;

    // 첫 보스만 자동 해금한다. 후속 보스가 생기면 자신의 해금 조건을 사용한다.
    public RaidBossTableRow? StartingBoss { get; private set; }

    public void LoadAll()
    {
        var bosses = GameTable.RaidBossTable.All.ToDictionary(row => row.RaidBossTID);
        var boxRewards = new Dictionary<int, RaidBoxReward>();
        foreach (var boss in bosses.Values)
        {
            if (boss.AttackIntervalMs < MinimumAttackIntervalMs)
            {
                throw new InvalidOperationException($"레이드 보스의 공격 주기가 너무 짧습니다. RaidBossTID={boss.RaidBossTID}");
            }

            boxRewards.Add(boss.RewardBoxItemTID, new RaidBoxReward(boss.RewardGold, boss.RewardMaterialTID,
                                                                    boss.RewardMaterialCounts, boss.MaterialCountWeights,
                                                                    boss.RewardArtifactTIDs,
                                                                    boss.ArtifactChancePermilles, boss.RewardBonusItemTID,
                                                                    boss.BonusItemChancePermille));
        }

        ValidateSkillFirstUseRange(Constants.RaidSkillFirstUseMinMs, Constants.RaidSkillFirstUseMaxMs);
        if (_ownsSkills)
        {
            _skills.LoadAll();
        }

        var stats = GameTable.RaidStatTable.All.ToDictionary(row => (row.Source, row.SourceTID, row.StatType),
                                                            row => row.Value);
        foreach (var character in GameTable.CharacterTable.All)
        {
            if (character.AttackIntervalMs < MinimumAttackIntervalMs ||
                stats.GetValueOrDefault((RaidStatSource.Character, character.CharacterTID, RaidStatType.Attack)) <= 0 ||
                stats.GetValueOrDefault((RaidStatSource.Character, character.CharacterTID, RaidStatType.Health)) <= 0)
            {
                throw new InvalidOperationException($"캐릭터의 레이드 기본 스탯 또는 공격 주기가 잘못됐습니다. CharacterTID={character.CharacterTID}");
            }
        }

        _bosses = bosses;
        _boxRewards = boxRewards;
        _stats = stats;
        StartingBoss = bosses.Values.OrderBy(row => row.Level).ThenBy(row => row.RaidBossTID).FirstOrDefault();
    }

    public bool TryGetBoss(int tid, out RaidBossTableRow boss) => _bosses.TryGetValue(tid, out boss!);

    /// <summary>보스 전투원 — 표의 고정 수치 + 보유자 표의 스킬(T-228).</summary>
    public RaidFighter BossFighter(RaidBossTableRow boss) => new(boss.Attack, boss.Health, boss.AttackIntervalMs)
    {
        Skills = _skills.ActiveSkillsOf(SkillOwnerType.RaidBoss, boss.RaidBossTID),
        LifeStealPermille = _skills.LifeStealOf(SkillOwnerType.RaidBoss, boss.RaidBossTID),
    };

    /// <summary>전투마다 하나를 뽑아 그 전투의 모든 스킬이 같이 쓴다.</summary>
    public int RollSkillFirstUseMs(Random? random = null)
        => RollSkillFirstUseMs(Constants.RaidSkillFirstUseMinMs, Constants.RaidSkillFirstUseMaxMs, random);

    public static int RollSkillFirstUseMs(long minMs, long maxMs, Random? random = null)
    {
        int steps = (int)((maxMs - minMs) / SkillFirstUseStepMs);
        return (int)minMs + (random ?? Random.Shared).Next(steps + 1) * SkillFirstUseStepMs;
    }

    public static void ValidateSkillFirstUseRange(long minMs, long maxMs)
    {
        if (minMs < 0 || maxMs > BattleTimeLimitMs || minMs > maxMs ||
            minMs % SkillFirstUseStepMs != 0 || maxMs % SkillFirstUseStepMs != 0)
        {
            throw new InvalidOperationException($"레이드 스킬 첫 사용 범위가 잘못됐습니다. Min={minMs} Max={maxMs} (0~60000ms · 10ms 단위)");
        }
    }

    public bool TryGetBoxReward(int itemTid, out RaidBoxReward reward) => _boxRewards.TryGetValue(itemTid, out reward!);

    public int StatOf(RaidStatSource source, int sourceTid, RaidStatType stat)
        => _stats.GetValueOrDefault((source, sourceTid, stat));
}
