using GameData;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 보스 상자 1개 = 골드 + 보스 전용 재료(확정) + 등급별 아티팩트 중 최대 1개(T-225).
/// 아티팩트는 한 번 굴려 칸마다 정한 ‰ 구간에 떨어지면 그 아티팩트다 — 합은 1%를 넘을 수 없다.
/// </summary>
public class RaidBoxRewardTest
{
    private const int Material = 100087;

    private static RaidBoxReward StoneGate()
        => new(gold: 250, materialTid: Material, materialCount: 1, artifactTids: [40, 41, 23], artifactChancesPermille: [5, 3, 2]);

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
        StoneGate().Open(roll).ShouldBe((250, Material, 1, expectedArtifactTid));
    }

    [Fact]
    public void 아티팩트_확률의_합은_일_퍼센트를_넘길_수_없다()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new RaidBoxReward(250, Material, 1, [40, 41], [6, 5]));
    }

    [Fact]
    public void 아티팩트와_확률의_개수가_다르면_거절한다()
    {
        Should.Throw<ArgumentException>(() => new RaidBoxReward(250, Material, 1, [40, 41], [5]));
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
        (user.Gold - goldBefore, user.GetItemCount(Material)).ShouldBe((1000L, 1));
    }
}
