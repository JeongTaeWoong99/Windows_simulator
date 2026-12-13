using GameData;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 캐릭터 아티팩트(T-233) — 테마 상자에서 캐릭터가 나오면 <c>CharacterArtifactTable</c>대로 아티팩트를 함께 준다.
/// 무작위 매핑 캐릭터는 1%, 전설 이상은 ★4 개체를 가졌을 때만 100%. 뽑기권(상점 구매)에서는 주지 않는다.
/// 틀리면 확률 아티팩트가 공짜로 쏟아지거나(뽑기권 · ★ 조건 누락), 아예 나오지 않는다.
/// </summary>
public class CharacterArtifactTest
{
    private const int ThemeBoxTid  = 100081;   // 개척자의 상자 → 풀 9
    private const int ThemeBoxPool = 9;
    private const int TicketTid    = 100071;   // 캐릭터 뽑기권 A → 풀 32
    private const int TicketPool   = 32;

    private const int HornRat         = 1003;   // 뿔쥐 — 무작위 매핑 · 1%
    private const int HornRatArtifact = 59;
    private const int Swordmaster     = 1030;   // 질풍 검호(신화) — ★4 보유 시 100%
    private const int SwordmasterArtifact = 69;
    private const int Unmapped        = 1001;   // 매핑 없음

    private const int MaxStarCondense = 76;     // ★4에 닿는 누적 응축(8+14+22+32)
    private const int Star3Condense   = 44;

    public CharacterArtifactTest() => GameTableFixture.EnsureLoaded();

    private static GachaService ServiceWith(int roll, int poolId, int characterTid)
    {
        var catalog = new GachaPoolCatalog();
        catalog.Load(new[] { new GachaEntry(poolId, GachaRewardType.Character, characterTid, 1, 100) });
        return new GachaService(catalog, rollPermille: () => roll);
    }

    private static (User User, TestUserBuilder B) UserWith(int itemTid, params CharacterRow[] owned)
    {
        var b    = new TestUserBuilder();
        var user = b.Build();
        if (owned.Length > 0)
        {
            user.LoadCharacters(owned);
        }

        user.GainItem(itemTid, 1);
        b.Channel.Sent.Clear();
        return (user, b);
    }

    private static CharacterRow Owned(long id, int tid, int condense)
        => new() { character_id = id, character_tid = tid, level = 1, exp = 0, condense_count = condense };

    private static List<GachaRewardInfo> Rewards(TestUserBuilder b)
    {
        var res = b.Channel.SentOf<S_ItemUseResponse>().ShouldHaveSingleItem();
        res.Result.ShouldBe(EResultCode.Ok);
        return res.Rewards!;
    }

    private static IEnumerable<int> ArtifactsIn(List<GachaRewardInfo> rewards)
        => rewards.Where(r => r.RewardType == EGachaRewardType.Artifact).Select(r => r.ArtifactTid);

    [Theory]
    [InlineData(0, true)]
    [InlineData(9, true)]     // 10‰ 구간의 끝
    [InlineData(10, false)]
    [InlineData(999, false)]
    public void 무작위_매핑_캐릭터는_천분율_10_안에서만_아티팩트가_함께_온다(int roll, bool expected)
    {
        var (user, b) = UserWith(ThemeBoxTid);

        ServiceWith(roll, ThemeBoxPool, HornRat).OpenBox(user, ThemeBoxTid, 1, TestUserBuilder.Base);

        var artifacts = ArtifactsIn(Rewards(b)).ToList();
        if (expected)
        {
            artifacts.ShouldBe(new[] { HornRatArtifact });
            user.GetArtifactCount(HornRatArtifact).ShouldBe(1);
        }
        else
        {
            artifacts.ShouldBeEmpty();
        }
    }

    [Fact]
    public void 상위_캐릭터는_같은_캐릭터_별4를_가졌으면_반드시_함께_온다()
    {
        var (user, b) = UserWith(ThemeBoxTid, Owned(1, Swordmaster, MaxStarCondense));

        ServiceWith(999, ThemeBoxPool, Swordmaster).OpenBox(user, ThemeBoxTid, 1, TestUserBuilder.Base);

        ArtifactsIn(Rewards(b)).ShouldBe(new[] { SwordmasterArtifact });
    }

    [Fact]
    public void 상위_캐릭터는_별4가_없으면_오지_않는다()
    {
        var (user, b) = UserWith(ThemeBoxTid, Owned(1, Swordmaster, Star3Condense));

        ServiceWith(0, ThemeBoxPool, Swordmaster).OpenBox(user, ThemeBoxTid, 1, TestUserBuilder.Base);

        ArtifactsIn(Rewards(b)).ShouldBeEmpty();
    }

    [Fact]
    public void 뽑기권에서_나온_캐릭터는_아티팩트가_없다()
    {
        var (user, b) = UserWith(TicketTid, Owned(1, Swordmaster, MaxStarCondense));

        ServiceWith(0, TicketPool, Swordmaster).OpenBox(user, TicketTid, 1, TestUserBuilder.Base);

        ArtifactsIn(Rewards(b)).ShouldBeEmpty();
    }

    [Fact]
    public void 매핑이_없는_캐릭터는_아티팩트가_없다()
    {
        var (user, b) = UserWith(ThemeBoxTid);

        ServiceWith(0, ThemeBoxPool, Unmapped).OpenBox(user, ThemeBoxTid, 1, TestUserBuilder.Base);

        ArtifactsIn(Rewards(b)).ShouldBeEmpty();
    }

    [Fact]
    public void 데이터_무작위_8명은_1퍼센트이고_전설_이상은_모두_별4_100퍼센트다()
    {
        var rows = GameTable.CharacterArtifactTable.All.ToList();
        var top  = GameTable.CharacterTable.All
            .Where(c => c.GlobalRarity is GlobalRarity.Legendary or GlobalRarity.Mythic)
            .Select(c => c.CharacterTID)
            .ToHashSet();

        rows.Where(r => !top.Contains(r.CharacterArtifactTID))
            .ShouldAllBe(r => r.ChancePermille == 10 && r.MaxStarChancePermille == 0);
        rows.Count(r => !top.Contains(r.CharacterArtifactTID)).ShouldBe(8);   // 41명의 20%

        rows.Where(r => top.Contains(r.CharacterArtifactTID)).Select(r => r.CharacterArtifactTID).ToHashSet().ShouldBe(top);
        rows.Where(r => top.Contains(r.CharacterArtifactTID))
            .ShouldAllBe(r => r.ChancePermille == 0 && r.MaxStarChancePermille == 1000);

        // 한 아티팩트는 한 캐릭터에만 묶인다.
        rows.Select(r => r.ArtifactTID).Distinct().Count().ShouldBe(rows.Count);
    }
}
