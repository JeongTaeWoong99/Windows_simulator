namespace WSGameServer;

/// <summary>보스 스킬 첫 사용 시각 뽑기의 범위와 단위를 고정한다. 틀리면 기획의 최소~최대 범위를 벗어난다.</summary>
public class RaidSkillFirstUseTest
{
    [Fact]
    public void 최소와_최대_사이에서_10ms_단위로만_뽑는다()
    {
        var random = new Random(1234);
        var rolled = Enumerable.Range(0, 2_000).Select(_ => RaidCatalog.RollSkillFirstUseMs(200, 260, random)).ToHashSet();

        // 200 · 210 · 220 · 230 · 240 · 250 · 260 — 7가지가 모두 나오고 그 밖은 없다.
        rolled.Order().ShouldBe([200, 210, 220, 230, 240, 250, 260]);
    }

    [Fact]
    public void 최소와_최대가_같으면_그_값만_나온다()
    {
        RaidCatalog.RollSkillFirstUseMs(1_000, 1_000, new Random(7)).ShouldBe(1_000);
    }

    [Theory]
    [InlineData(-10, 100)]
    [InlineData(0, 105)]
    [InlineData(300, 200)]
    [InlineData(0, 60_010)]
    public void 범위가_잘못되면_기동할_때_거부한다(long min, long max)
    {
        Should.Throw<InvalidOperationException>(() => RaidCatalog.ValidateSkillFirstUseRange(min, max));
    }
}
