namespace WSGameServer;

/// <summary>레이드 물약 자동 사용(T-221) — 맞은 직후 · 기준 이하 · 대부터 · 한 번에 1개 · 쓰러지는 한 방은 못 막는다.</summary>
public class RaidPotionSimulatorTest
{
    private static readonly RaidPotion Small = new(100090, 150, 0);
    private static readonly RaidPotion Large = new(100092, 500, 0);

    [Fact]
    public void 기준_이하로_떨어지면_같은_시각에_큰_물약부터_마신다()
    {
        // 체력 100 · 보스 한 방 85 → 15(15%) ≤ 20% → 큰 물약 50 회복.
        var plan = new RaidPotionPlan([Small with { Count = 1 }, Large with { Count = 1 }], 200);
        var result = RaidBattleSimulator.Simulate([new(1, 100, 10_000)], new(85, 1_000, 1_000), potions: plan);

        result.PotionUses[0].ShouldBe(new RaidPotionUse(1_000, 0, 100092, 50, 65));
    }

    [Fact]
    public void 기준보다_높으면_마시지_않는다()
    {
        var plan = new RaidPotionPlan([Large with { Count = 1 }], 200);
        var result = RaidBattleSimulator.Simulate([new(1, 100, 10_000)], new(79, 1_000, 60_000), potions: plan);

        result.PotionUses.ShouldBeEmpty();
    }

    [Fact]
    public void 기준은_비율_이하를_포함한다()
    {
        var plan = new RaidPotionPlan([Small with { Count = 1 }], 200);
        var result = RaidBattleSimulator.Simulate([new(1, 100, 10_000)], new(80, 1_000, 60_000), potions: plan);

        result.PotionUses.ShouldHaveSingleItem().TargetHealth.ShouldBe(35);
    }

    [Fact]
    public void 회복은_최대_체력을_넘지_않는다()
    {
        // 기준 1000‰ — 1만 깎여도 마신다. 99 + 50 → 100까지만.
        var plan = new RaidPotionPlan([Large with { Count = 1 }], 1000);
        var result = RaidBattleSimulator.Simulate([new(1, 100, 10_000)], new(1, 1_000, 60_000), potions: plan);

        result.PotionUses.ShouldHaveSingleItem().ShouldBe(new RaidPotionUse(60_000, 0, 100092, 1, 100));
    }

    [Fact]
    public void 쓰러지는_한_방은_물약으로_막지_못한다()
    {
        var plan = new RaidPotionPlan([Large with { Count = 3 }], 200);
        var result = RaidBattleSimulator.Simulate([new(1, 100, 10_000)], new(100, 1_000, 1_000), potions: plan);

        (result.Outcome, result.PotionUses.Count).ShouldBe((RaidBattleOutcome.PartyDefeated, 0));
    }

    [Fact]
    public void 주머니는_편성_전체가_같이_쓰고_다_쓰면_더_마시지_않는다()
    {
        // 보스 전체 공격 스킬 85 — 두 명이 같은 시각에 맞고 편성 순서대로 마신다. 물약은 1개뿐.
        var plan = new RaidPotionPlan([Small with { Count = 1 }], 200);
        var skill = new ActiveSkill(1, GameData.SkillTarget.All, 1000, 60_000);
        var result = RaidBattleSimulator.Simulate([new(1, 100, 10_000), new(1, 100, 10_000)],
                                                  new RaidFighter(85, 1_000, 60_000) { Skills = [skill] }, 1_000, plan);

        result.PotionUses.ShouldHaveSingleItem().TargetIndex.ShouldBe(0);
        result.UsedPotions.ShouldBe(new Dictionary<int, int> { [100090] = 1 });
    }

    [Fact]
    public void 물약이_없으면_기존_판정과_같다()
    {
        var withPlan = RaidBattleSimulator.Simulate([new(10, 100, 1_600)], new(8, 230, 3_200),
                                                    potions: new RaidPotionPlan([], 200));

        (withPlan.Outcome, withPlan.DurationMs, withPlan.RemainingPartyHealth[0], withPlan.PotionUses.Count)
            .ShouldBe((RaidBattleOutcome.Victory, 36_800, 12, 0));
    }
}
