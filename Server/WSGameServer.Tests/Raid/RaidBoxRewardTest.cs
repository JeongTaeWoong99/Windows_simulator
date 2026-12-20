using GameData;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 보스 상자 1개 = 골드 + 보스 전용 재료(확정 · 수량은 가중치로 굴림 — T-253) + 등급별 아티팩트 중 최대 1개(T-225).
/// 아티팩트는 한 번 굴려 칸마다 정한 ‰ 구간에 떨어지면 그 아티팩트다 — 합은 1%를 넘을 수 없다.
/// </summary>
public class RaidBoxRewardTest
{
    private const int Material = 100087;
    private const int Potion = 100092;

    private static RaidBoxReward StoneGate()
        => new(gold: 250, materialTid: Material, materialCounts: [2, 3, 4], materialCountWeights: [450, 450, 100],
               artifactTids: [40, 41, 23], artifactChancesPermille: [5, 3, 2]);

    [Theory]
    [InlineData(0, 40)]
    [InlineData(4, 40)]
    [InlineData(5, 41)]
    [InlineData(7, 41)]
    [InlineData(8, 23)]
    [InlineData(9, 23)]
    [InlineData(10, null)]
    [InlineData(999, null)]
    public void 골드와_재료는_항상_들어_있고_아티팩트는_굴린_구간의_것_하나만_나온다(int roll, int? expectedArtifactTid)
    {
        StoneGate().Open(roll, 999, 0).ShouldBe((250, Material, 2, expectedArtifactTid, null));
    }

    [Theory]
    [InlineData(0, Potion)]
    [InlineData(49, Potion)]
    [InlineData(50, null)]
    [InlineData(999, null)]
    public void 추가_아이템은_아티팩트와_따로_굴려_구간_안이면_하나_들어온다(int bonusRoll, int? expectedBonusTid)
    {
        // 추가 아이템 50‰ = 5% — 굴린 값 0~49가 당첨이다. 아티팩트 굴림(999 = 꽝)과 상관없다.
        var box = new RaidBoxReward(250, Material, [1], [1000], [40], [5], bonusItemTid: Potion, bonusItemChancePermille: 50);

        box.Open(999, bonusRoll, 0).BonusItemTid.ShouldBe(expectedBonusTid);
    }

    [Fact]
    public void 추가_아이템이_없는_상자는_추가_아이템을_주지_않는다()
    {
        StoneGate().Open(999, 0, 0).BonusItemTid.ShouldBeNull();
    }

    [Fact]
    public void 추가_아이템_확률이_있는데_아이템이_없으면_거절한다()
    {
        Should.Throw<ArgumentException>(() => new RaidBoxReward(250, Material, [1], [1000], [], [], bonusItemTid: 0, bonusItemChancePermille: 50));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(449, 2)]
    [InlineData(450, 3)]
    [InlineData(899, 3)]
    [InlineData(900, 4)]
    [InlineData(999, 4)]
    public void 재료_수량은_따로_굴려_가중치_구간의_수량이_나온다(int materialRoll, int expectedCount)
    {
        // 2개 45% · 3개 45% · 4개 10% (T-253)
        StoneGate().Open(999, 999, materialRoll).MaterialCount.ShouldBe(expectedCount);
    }

    [Fact]
    public void 재료_수량_가중치의_합이_천이_아니면_거절한다()
    {
        Should.Throw<ArgumentException>(() => new RaidBoxReward(250, Material, [2, 3], [450, 450], [], []));
    }

    [Fact]
    public void 재료_수량과_가중치의_개수가_다르면_거절한다()
    {
        Should.Throw<ArgumentException>(() => new RaidBoxReward(250, Material, [2, 3, 4], [500, 500], [], []));
    }

    [Fact]
    public void 아티팩트_확률의_합은_일_퍼센트를_넘길_수_없다()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new RaidBoxReward(250, Material, [1], [1000], [40, 41], [6, 5]));
    }

    [Fact]
    public void 아티팩트와_확률의_개수가_다르면_거절한다()
    {
        Should.Throw<ArgumentException>(() => new RaidBoxReward(250, Material, [1], [1000], [40, 41], [5]));
    }

    [Fact]
    public void 돌문_수호자_상자를_열면_골드와_전용_재료가_들어온다()
    {
        GameTableFixture.EnsureLoaded();
        var raids = new RaidCatalog();
        raids.LoadAll();
        var service = new GachaService(null, raids);
        var builder = new TestUserBuilder();
        var user = builder.Build();
        user.GainItem(100075, 1);
        var goldBefore = user.Gold;

        service.OpenBox(user, 100075, 1, TestUserBuilder.Base);

        builder.Channel.SentOf<S_ItemUseResponse>().ShouldHaveSingleItem().Result.ShouldBe(EResultCode.Ok);
        (user.Gold - goldBefore).ShouldBe(1000L);
        user.GetItemCount(Material).ShouldBeInRange(2, 4);
    }
}
