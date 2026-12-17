using GameData;

namespace WSGameServer;

/// <summary>
/// 실제 건물 비용 시트(T-248 · #203 3 · 4번). 레벨대마다 그 채취 단계 자원을 쓰고, 고등급 자원을 조금 섞고,
/// 10레벨마다 레이드 보스 재료를 요구한다. 깨지면 쓸 곳 없는 자원 · 보스 재료가 다시 생긴다.
/// </summary>
public class BuildingSheetTest
{
    public BuildingSheetTest() => GameTableFixture.EnsureLoaded();

    // 자원 TID = 산업 × 10000 + 단계 × 10 + 등급(1 일반 ~ 6 신화)
    private static bool IsResource(int itemTid) => itemTid is >= 10001 and < 60000;
    private static int StageOf(int itemTid) => itemTid % 10000 / 10;
    private static int RarityOf(int itemTid) => itemTid % 10;

    /// <summary>건물 레벨 → 채취 단계(0 = Lv1 단계 … 5 = Lv100 단계).</summary>
    private static int StageOfLevel(int level) => Math.Min(level / 20, 5);

    private static IEnumerable<(BuildingLevelTableRow Row, int ItemTid, int Count)> Costs(BuildingLevelTableRow row)
        => row.ItemTIDs.Zip(row.ItemCounts, (tid, count) => (row, tid, count));

    [Fact]
    public void 일반_자원은_건물_레벨대의_채취_단계_것이다()
    {
        foreach (var row in GameTable.BuildingLevelTable.All.Where(r => r.Level >= 2))
        {
            Costs(row).Where(c => IsResource(c.ItemTid) && RarityOf(c.ItemTid) == 1)
                .ShouldAllBe(c => StageOf(c.ItemTid) == StageOfLevel(row.Level), $"건물 {row.BuildingTID} Lv{row.Level}");
        }
    }

    [Fact]
    public void 레벨대마다_같은_단계의_고급부터_신화까지_자원을_조금씩_섞는다()
    {
        foreach (var building in GameTable.BuildingTable.All)
        {
            var rows = GameTable.BuildingLevelTable.All.Where(r => r.BuildingTID == building.BuildingTID && r.Level >= 2).ToList();
            foreach (var band in rows.GroupBy(r => StageOfLevel(r.Level)))
            {
                var high = band.SelectMany(Costs).Where(c => IsResource(c.ItemTid) && RarityOf(c.ItemTid) >= 2).ToList();
                high.ShouldAllBe(c => StageOf(c.ItemTid) == band.Key);
                high.Select(c => RarityOf(c.ItemTid)).Distinct().OrderBy(r => r).ToArray().ShouldBe(new[] { 2, 3, 4, 5, 6 }, $"건물 {building.BuildingTID} 단계 {band.Key}");
            }
        }
    }

    [Fact]
    public void 십_레벨마다_그_레벨_이하_가장_높은_보스_재료를_10개부터_관문마다_10개씩_50개까지_요구한다()
    {
        var bosses = GameTable.RaidBossTable.All.OrderBy(b => b.Level).ToList();
        var materials = bosses.Select(b => b.RewardMaterialTID).ToHashSet();

        foreach (var row in GameTable.BuildingLevelTable.All)
        {
            var bossCosts = Costs(row).Where(c => materials.Contains(c.ItemTid)).Select(c => $"{c.ItemTid}x{c.Count}").ToList();
            if (row.Level % 10 != 0)
            {
                bossCosts.ShouldBeEmpty($"건물 {row.BuildingTID} Lv{row.Level}");
                continue;
            }

            // 보스가 처음 걸리는 관문에서 10개 · 관문마다 10개씩 늘어 50개에서 멈춘다
            var boss      = bosses.Last(b => b.Level <= row.Level);
            var firstGate = Math.Max(10, (boss.Level + 9) / 10 * 10);
            var count     = Math.Min(10 * ((row.Level - firstGate) / 10 + 1), 50);
            string.Join(",", bossCosts).ShouldBe($"{boss.RewardMaterialTID}x{count}", $"건물 {row.BuildingTID} Lv{row.Level}");
        }
    }
}
