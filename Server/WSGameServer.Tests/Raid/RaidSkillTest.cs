using GameData;

namespace WSGameServer;

/// <summary>스킬(액티브 · 흡혈)의 대상 · 시각 · 겹침 순서를 고정한다. 보스와 캐릭터가 같은 규칙을 쓴다(T-228). 틀리면 서버 판정과 클라 재생이 어긋난다.</summary>
public class RaidSkillTest
{
    // 보스 평타는 제한 시간 밖(66초)이라 로그에 스킬만 남는다.
    private static readonly RaidFighter IdleBoss = new(10, 1_000, 66_000);

    [Fact]
    public void 전체_스킬은_살아_있는_편성_전원을_편성_순서대로_때린다()
    {
        var skill = new ActiveSkill(7, SkillTarget.All, 550, 5_000);

        var result = RaidBattleSimulator.Simulate([new(1, 100, 66_000), new(1, 100, 66_000)], IdleBoss with { Skills = [skill] }, 1_000);

        // 공격력 10 × 550‰ = 5.5 → 5
        result.Hits.Take(2).ShouldBe(new RaidBattleHit[]
        {
            new(1_000, 2, 0, 5, 95, 7),
            new(1_000, 2, 1, 5, 95, 7),
        });
    }

    [Fact]
    public void 스킬은_첫_사용_시각에_쓰고_그_뒤_쿨타임마다_쓴다()
    {
        var skill = new ActiveSkill(7, SkillTarget.Front, 100, 20_000);

        var result = RaidBattleSimulator.Simulate([new(1, 100, 66_000)], IdleBoss with { Skills = [skill] }, 370);

        // 370 → 20,370 → 40,370 (60,370은 제한 시간 밖)
        result.Hits.Select(hit => hit.ElapsedMs).ShouldBe([370, 20_370, 40_370]);
    }

    [Fact]
    public void 맨_뒤_스킬은_마지막_생존자를_때리고_쓰러지면_그_앞을_때린다()
    {
        var skill = new ActiveSkill(9, SkillTarget.Back, 1_000, 1_000);

        var result = RaidBattleSimulator.Simulate([new(1, 50, 66_000), new(1, 10, 66_000)], IdleBoss with { Skills = [skill] }, 0);

        // 0초에 맨 뒤(1번) 체력 10을 10으로 쓰러뜨리고, 1초에는 남은 0번을 때린다.
        result.Hits.Take(2).ShouldBe(new RaidBattleHit[]
        {
            new(0, 2, 1, 10, 0, 9),
            new(1_000, 2, 0, 10, 40, 9),
        });
    }

    [Fact]
    public void 같은_시각이면_편성_순서_다음_스킬_다음_평타다()
    {
        var skill = new ActiveSkill(7, SkillTarget.Front, 500, 30_000);

        var result = RaidBattleSimulator.Simulate([new(1, 100, 1_000)], new RaidFighter(10, 1_000, 1_000) { Skills = [skill] }, 1_000);

        result.Hits.Take(3).ShouldBe(new RaidBattleHit[]
        {
            new(1_000, 0, 1, 1, 999),
            new(1_000, 1, 0, 5, 95, 7),
            new(1_000, 1, 0, 10, 85),
        });
    }

    [Fact]
    public void 뒷줄이_먼저_쓰러져도_평타는_맨_앞_생존자를_때린다()
    {
        var skill = new ActiveSkill(9, SkillTarget.Back, 1_000, 60_000);

        var result = RaidBattleSimulator.Simulate([new(1, 50, 66_000), new(1, 5, 66_000)], new RaidFighter(10, 1_000, 1_000) { Skills = [skill] }, 0);

        result.Hits[1].ShouldBe(new RaidBattleHit(1_000, 2, 0, 10, 40));
    }

    [Fact]
    public void 전체_스킬로_전원이_쓰러지면_그_시각에_패배한다()
    {
        var skill = new ActiveSkill(7, SkillTarget.All, 1_000, 60_000);

        var result = RaidBattleSimulator.Simulate([new(1, 10, 66_000), new(1, 10, 66_000)], IdleBoss with { Skills = [skill] }, 500);

        (result.Outcome, result.DurationMs, result.Hits.Count).ShouldBe((RaidBattleOutcome.PartyDefeated, 500, 2));
    }

    [Fact]
    public void 배율을_곱한_피해가_0이면_1로_때린다()
    {
        var skill = new ActiveSkill(7, SkillTarget.Front, 1, 60_000);

        var result = RaidBattleSimulator.Simulate([new(1, 100, 66_000)], IdleBoss with { Skills = [skill] }, 0);

        // 10 × 1‰ = 0.01 → 1
        result.Hits[0].Damage.ShouldBe(1);
    }

    // ─────────────────────── 캐릭터 스킬 (보스와 같은 규칙) ───────────────────────

    [Fact]
    public void 캐릭터_스킬은_상대인_보스를_첫_사용_시각에_때리고_쿨타임마다_쓴다()
    {
        var hero = new RaidFighter(1, 100, 66_000) { Skills = [new ActiveSkill(5, SkillTarget.Front, 2_000, 20_000)] };

        var result = RaidBattleSimulator.Simulate([hero], IdleBoss, 370);

        // 공격력 1 × 2,000‰ = 2 · 370 → 20,370 → 40,370
        result.Hits.ShouldBe(new RaidBattleHit[]
        {
            new(370, 0, 1, 2, 998, 5),
            new(20_370, 0, 1, 2, 996, 5),
            new(40_370, 0, 1, 2, 994, 5),
        });
    }

    [Fact]
    public void 같은_시각이면_캐릭터_스킬_캐릭터_평타_보스_스킬_보스_평타_순이다()
    {
        var hero = new RaidFighter(1, 100, 1_000) { Skills = [new ActiveSkill(5, SkillTarget.All, 1_000, 30_000)] };
        var boss = new RaidFighter(10, 1_000, 1_000) { Skills = [new ActiveSkill(7, SkillTarget.Front, 500, 30_000)] };

        var result = RaidBattleSimulator.Simulate([hero], boss, 1_000);

        result.Hits.Take(4).ShouldBe(new RaidBattleHit[]
        {
            new(1_000, 0, 1, 1, 999, 5),
            new(1_000, 0, 1, 1, 998),
            new(1_000, 1, 0, 5, 95, 7),
            new(1_000, 1, 0, 10, 85),
        });
    }

    // ─────────────────────── 흡혈 ───────────────────────

    [Fact]
    public void 보스의_흡혈은_평타로_깎은_체력에_비율을_곱해_회복한다()
    {
        var boss = new RaidFighter(10, 1_000, 1_000) { LifeStealPermille = 500 };

        var result = RaidBattleSimulator.Simulate([new(100, 100, 1_000)], boss);

        // 1초: 캐릭터가 먼저 100을 깎고(900) 보스가 10을 때려 5를 되찾는다(905).
        result.Hits.Take(2).ShouldBe(new RaidBattleHit[]
        {
            new(1_000, 0, 1, 100, 900),
            new(1_000, 1, 0, 10, 90, 0, 5),
        });
    }

    [Fact]
    public void 흡혈은_넘친_피해를_빼고_실제로_깎은_체력만큼만_회복한다()
    {
        var boss = new RaidFighter(10, 1_000, 1_000) { LifeStealPermille = 1_000 };

        var result = RaidBattleSimulator.Simulate([new(100, 4, 1_000)], boss);

        result.Hits[1].ShouldBe(new RaidBattleHit(1_000, 1, 0, 4, 0, 0, 4));
    }

    [Fact]
    public void 흡혈해도_최대_체력을_넘지_않는다()
    {
        var boss = new RaidFighter(10, 1_000, 1_000) { LifeStealPermille = 1_000 };

        var result = RaidBattleSimulator.Simulate([new(1, 100, 66_000)], boss);

        result.Hits[0].AttackerHeal.ShouldBe(0);
    }

    [Fact]
    public void 캐릭터도_흡혈로_회복한다()
    {
        var hero = new RaidFighter(10, 100, 1_000) { LifeStealPermille = 500 };

        var result = RaidBattleSimulator.Simulate([hero], new RaidFighter(20, 1_000, 500));

        // 0.5초에 맞아 80 → 1초에 10을 깎고 5를 되찾아 85
        result.Hits[1].ShouldBe(new RaidBattleHit(1_000, 0, 1, 10, 990, 0, 5));
    }

    [Fact]
    public void 스킬_피해는_흡혈하지_않는다()
    {
        var boss = IdleBoss with { LifeStealPermille = 1_000, Skills = [new ActiveSkill(7, SkillTarget.Front, 1_000, 60_000)] };

        var result = RaidBattleSimulator.Simulate([new(100, 100, 100)], boss, 500);

        result.Hits.Single(hit => hit.SkillTid == 7).AttackerHeal.ShouldBe(0);
    }
}
