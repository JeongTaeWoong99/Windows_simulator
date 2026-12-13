using GameData;

namespace WSGameServer;

/// <summary>보스 스킬의 대상 · 시각 · 겹침 순서를 고정한다. 틀리면 서버 판정과 클라 재생이 어긋난다.</summary>
public class RaidBossSkillTest
{
    // 보스 평타는 제한 시간 밖(66초)이라 로그에 스킬만 남는다.
    private static readonly RaidFighterStats IdleBoss = new(10, 1_000, 66_000);

    [Fact]
    public void 전체_스킬은_살아_있는_편성_전원을_편성_순서대로_때린다()
    {
        var skill = new RaidBossSkill(7, RaidSkillTarget.All, 550, 5_000);

        var result = RaidBattleSimulator.Simulate([new(1, 100, 66_000), new(1, 100, 66_000)], IdleBoss, [skill], 1_000);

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
        var skill = new RaidBossSkill(7, RaidSkillTarget.Front, 100, 20_000);

        var result = RaidBattleSimulator.Simulate([new(1, 100, 66_000)], IdleBoss, [skill], 370);

        // 370 → 20,370 → 40,370 (60,370은 제한 시간 밖)
        result.Hits.Select(hit => hit.ElapsedMs).ShouldBe([370, 20_370, 40_370]);
    }

    [Fact]
    public void 맨_뒤_스킬은_마지막_생존자를_때리고_쓰러지면_그_앞을_때린다()
    {
        var skill = new RaidBossSkill(9, RaidSkillTarget.Back, 1_000, 1_000);

        var result = RaidBattleSimulator.Simulate([new(1, 50, 66_000), new(1, 10, 66_000)], IdleBoss, [skill], 0);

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
        var skill = new RaidBossSkill(7, RaidSkillTarget.Front, 500, 30_000);

        var result = RaidBattleSimulator.Simulate([new(1, 100, 1_000)], new(10, 1_000, 1_000), [skill], 1_000);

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
        var skill = new RaidBossSkill(9, RaidSkillTarget.Back, 1_000, 60_000);

        var result = RaidBattleSimulator.Simulate([new(1, 50, 66_000), new(1, 5, 66_000)], new(10, 1_000, 1_000), [skill], 0);

        result.Hits[1].ShouldBe(new RaidBattleHit(1_000, 2, 0, 10, 40));
    }

    [Fact]
    public void 전체_스킬로_전원이_쓰러지면_그_시각에_패배한다()
    {
        var skill = new RaidBossSkill(7, RaidSkillTarget.All, 1_000, 60_000);

        var result = RaidBattleSimulator.Simulate([new(1, 10, 66_000), new(1, 10, 66_000)], IdleBoss, [skill], 500);

        (result.Outcome, result.DurationMs, result.Hits.Count).ShouldBe((RaidBattleOutcome.PartyDefeated, 500, 2));
    }

    [Fact]
    public void 배율을_곱한_피해가_0이면_1로_때린다()
    {
        var skill = new RaidBossSkill(7, RaidSkillTarget.Front, 1, 60_000);

        var result = RaidBattleSimulator.Simulate([new(1, 100, 66_000)], IdleBoss, [skill], 0);

        // 10 × 1‰ = 0.01 → 1
        result.Hits[0].Damage.ShouldBe(1);
    }
}
