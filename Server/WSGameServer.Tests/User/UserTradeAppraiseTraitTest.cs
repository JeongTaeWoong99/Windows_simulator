using GameData;

namespace WSGameServer;

/// <summary>
/// 상회 · 감정소 트리 노드(T-249 · #201) — 판매가 + · 등록비 할인 · 감정 비용 할인 · 유물 발견.
/// 틀리면 노드를 찍어도 골드 · 비용 · 확률이 그대로이거나, 아티팩트 효과와 겹쳐 상한을 넘는다.
/// </summary>
public class UserTradeAppraiseTraitTest
{
    private const int SellPriceNode    = 602;
    private const int ListingFeeNode   = 603;
    private const int AppraiseCostNode = 701;
    private const int RelicChanceNode  = 702;

    public UserTradeAppraiseTraitTest() => GameTableFixture.EnsureLoaded();

    private static User UserWith(params (int Tid, int Level)[] traits)
    {
        var user = new TestUserBuilder().Build();
        user.LoadTraits(traits.Select(t => new UserTraitRow { user_trait_tid = t.Tid, level = t.Level }).ToList());
        return user;
    }

    [Theory]
    [InlineData(0, 1000)]
    [InlineData(1, 1010)]
    [InlineData(10, 1100)]
    public void 판매가_노드는_레벨당_즉시_판매_골드를_1퍼센트_올린다(int level, long gold)
    {
        var user = level == 0 ? UserWith() : UserWith((SellPriceNode, level));

        user.ApplySellBoost(1000).ShouldBe(gold);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 90)]
    [InlineData(5, 50)]
    public void 등록비_할인_노드는_레벨당_등록비를_천분의_1씩_줄인다(int level, long fee)
    {
        // 기본 등록비 10‰ — 총액 10,000이면 100골드.
        var user = level == 0 ? UserWith() : UserWith((ListingFeeNode, level));

        user.AuctionListingFee(10_000).ShouldBe(fee);
    }

    [Fact]
    public void 등록비는_할인해도_최소_1골드다()
    {
        var user = UserWith((ListingFeeNode, 5));

        user.AuctionListingFee(10).ShouldBe(1);
    }

    [Theory]
    [InlineData(0, 1000)]
    [InlineData(1, 980)]
    [InlineData(10, 800)]
    public void 감정_비용_할인_노드는_레벨당_감정_비용을_2퍼센트_줄인다(int level, long cost)
    {
        var user = level == 0 ? UserWith() : UserWith((AppraiseCostNode, level));

        user.GetAppraiseCost(1000).ShouldBe(cost);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 50)]
    [InlineData(10, 500)]
    public void 유물_발견_노드는_레벨당_유물_확률_가산을_50천분율_더한다(int level, int add)
    {
        var user = level == 0 ? UserWith() : UserWith((RelicChanceNode, level));

        user.RelicChanceAddPermille.ShouldBe(add);
    }
}
