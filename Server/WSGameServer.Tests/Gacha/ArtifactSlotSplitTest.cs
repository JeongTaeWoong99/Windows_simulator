using GameData;

namespace WSGameServer;

/// <summary>
/// 상자의 아티팩트 칸(T-221) — 풀 안 아티팩트 행 가중치의 합이 칸 크기이고, 칸 안에서는 등급 가중치로 나눈다.
/// 틀리면 물약 아티팩트를 넣는 순간 테마 상자의 아티팩트 확률(0.8%)이 바뀐다.
/// </summary>
public class ArtifactSlotSplitTest
{
    private static GachaEntry Artifact(int pool, int tid, int weight) => new(pool, GachaRewardType.Artifact, tid, 1, weight);

    [Fact]
    public void 칸_크기는_그대로이고_등급_가중치_비율로_나뉜다()
    {
        // Special 8 : 희귀 2 → 1000을 800 : 200
        var split = GachaPoolCatalog.SplitArtifactSlots([Artifact(12, 25, 1000), Artifact(12, 47, 0)],
                                                        tid => tid == 25 ? 8 : 2);

        split.Select(e => (e.RewardTID, e.Weight)).ShouldBe([(25, 800), (47, 200)]);
    }

    [Fact]
    public void 나누어떨어지지_않아도_합은_칸_크기와_같다()
    {
        var split = GachaPoolCatalog.SplitArtifactSlots([Artifact(15, 34, 1_600_281), Artifact(15, 48, 0)],
                                                        tid => tid == 34 ? 8 : 1);

        split.Sum(e => e.Weight).ShouldBe(1_600_281);
        split.Single(e => e.RewardTID == 48).Weight.ShouldBe(177_809);
    }

    [Fact]
    public void 풀마다_따로_나누고_등급이_같으면_원래_비율을_지킨다()
    {
        var split = GachaPoolCatalog.SplitArtifactSlots([Artifact(25, 1, 84), Artifact(25, 2, 84), Artifact(9, 24, 500)],
                                                        _ => 8);

        split.Select(e => (e.GachaId, e.RewardTID, e.Weight)).ShouldBe([(25, 1, 84), (25, 2, 84), (9, 24, 500)]);
    }

    [Fact]
    public void 실데이터_테마_상자의_아티팩트_칸은_전용과_물약_아티팩트를_등급대로_나눈다()
    {
        GameTableFixture.EnsureLoaded();
        var catalog = new GachaPoolCatalog();
        catalog.LoadAll();

        catalog.TryGet(12, out var mountain).ShouldBeTrue();
        var artifacts = mountain.Items.Where(e => e.RewardType == GachaRewardType.Artifact).ToList();
        artifacts.Sum(e => e.Weight).ShouldBe(2_819_991);
        artifacts.Single(e => e.RewardTID == 47).Weight.ShouldBe(563_998);
    }
}
