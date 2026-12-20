using GameData;

namespace WSGameServer;

/// <summary>레이드 보상과 성장 데이터가 서로 참조하는 실제 시트를 검증한다.</summary>
public class RaidSheetTest
{
    public RaidSheetTest() => GameTableFixture.EnsureLoaded();

    [Fact]
    public void 보스의_해금과_전용_보상은_존재하고_상자별로_구분된다()
    {
        var bosses = GameTable.RaidBossTable.All;
        bosses.ShouldNotBeEmpty();
        bosses.Select(r => r.RewardBoxItemTID).ToHashSet().Count.ShouldBe(bosses.Count);

        foreach (var boss in bosses)
        {
            GameTable.UnlockTable.Contains(boss.UnlockTID).ShouldBeTrue();
            var box = GameTable.ItemTable[boss.RewardBoxItemTID];
            (box.ItemType, GameTable.GachaInfoTable[box.OpenGachaId].CostCurrency)
                .ShouldBe((ItemType.Box, CurrencyType.None));
            boss.RewardArtifactTIDs.Length.ShouldBe(boss.ArtifactChancePermilles.Length);
            boss.RewardArtifactTIDs.ShouldAllBe(tid => GameTable.ArtifactTable.Contains(tid));
            boss.ArtifactChancePermilles.Sum().ShouldBeInRange(0, RaidBoxReward.MaxArtifactChancePermille);
        }
    }

    [Theory]
    [InlineData(100075, null)]     // 돌문 수호자 — 추가 아이템 없음
    [InlineData(100077, 100092)]   // 회색곰 우두머리
    [InlineData(100078, 100092)]   // 백년 소나무 정령
    [InlineData(100093, 100092)]   // 갱도 박쥐 군주
    [InlineData(100095, 100092)]   // 황금 탐욕의 두더지 군주
    public void 큰_회복_물약은_회색곰부터_보스_상자에서_5퍼센트로_나온다(int boxTid, int? expectedBonusTid)
    {
        // 5% = 50‰ — 추가 아이템 굴림 49는 당첨, 50은 꽝이다(T-252).
        var raids = new RaidCatalog();
        raids.LoadAll();
        raids.TryGetBoxReward(boxTid, out var reward).ShouldBeTrue();

        (reward.Open(999, 49, 0).BonusItemTid, reward.Open(999, 50, 0).BonusItemTid).ShouldBe((expectedBonusTid, (int?)null));
    }

    [Fact]
    public void 큰_회복_물약은_상점에서_팔지_않는다()
    {
        GameTable.ShopTable.All.ShouldNotContain(row => row.ItemTID == 100092);
    }

    [Fact]
    public void 보스_재료는_보스마다_다르고_그_보스_상자에서만_2에서_4개_나온다()
    {
        var bosses = GameTable.RaidBossTable.All;
        bosses.Select(r => r.RewardMaterialTID).ToHashSet().Count.ShouldBe(bosses.Count);

        foreach (var boss in bosses)
        {
            (GameTable.ItemTable[boss.RewardMaterialTID].ItemType,
             string.Join(",", boss.RewardMaterialCounts), string.Join(",", boss.MaterialCountWeights))
                .ShouldBe((ItemType.Misc, "2,3,4", "450,450,100"), $"보스 {boss.RaidBossTID}");
            GameTable.GachaItemTable.All.ShouldNotContain(r => r.ItemTID == boss.RewardMaterialTID);
        }
    }

    [Fact]
    public void 보스_아티팩트는_보스마다_일반부터_한_등급씩_있다()
    {
        // Lv1 돌문 수호자 · Lv20 회색곰 우두머리 = 일반·고급·희귀 · Lv30 백년 소나무 정령 · Lv40 갱도 박쥐 군주 · Lv50 두더지 군주 = + 영웅 (T-225 · T-229 · T-231)
        string RaritiesOf(int bossTid) => string.Join(",",
            GameTable.RaidBossTable[bossTid].RewardArtifactTIDs.Select(tid => GameTable.ArtifactTable[tid].GlobalRarity));

        (RaritiesOf(1), RaritiesOf(2), RaritiesOf(3), RaritiesOf(4), RaritiesOf(5))
            .ShouldBe(("Common,Uncommon,Rare", "Common,Uncommon,Rare", "Common,Uncommon,Rare,Epic", "Common,Uncommon,Rare,Epic",
                       "Common,Uncommon,Rare,Epic"));
    }

    [Fact]
    public void 모든_캐릭터는_양수의_기본_공격력과_체력이_있다()
    {
        var baseStats = GameTable.RaidStatTable.All.Where(r => r.Source == RaidStatSource.Character)
            .ToDictionary(r => (r.SourceTID, r.StatType), r => r.Value);

        foreach (var character in GameTable.CharacterTable.All)
        {
            baseStats[(character.CharacterTID, RaidStatType.Attack)].ShouldBeGreaterThan(0);
            baseStats[(character.CharacterTID, RaidStatType.Health)].ShouldBeGreaterThan(0);
            character.AttackIntervalMs.ShouldBeGreaterThan(0);
        }
    }

    [Fact]
    public void Lv10_이상_장비의_레이드_스탯은_같은_자리_Lv1_값에_레벨_배율을_곱하고_끝수를_버린다()
    {
        // 장비레벨 2장 — Lv10 ×1.1 … Lv100 ×2.0. 같은 자리 = 종류 · 산업 · 등급 (T-246 · #207)
        var stats = GameTable.RaidStatTable.All.Where(r => r.Source == RaidStatSource.Equip)
            .ToLookup(r => r.SourceTID, r => (r.StatType, r.Value));
        var lv1 = GameTable.EquipTable.All.Where(e => e.ItemLevel == 1)
            .ToDictionary(e => (e.EquipKind, e.Industry, e.GlobalRarity), e => e.EquipTID);

        foreach (var equip in GameTable.EquipTable.All.Where(e => e.ItemLevel >= 10))
        {
            var baseTid  = lv1[(equip.EquipKind, equip.Industry, equip.GlobalRarity)];
            var expected = stats[baseTid].Select(s => (s.StatType, s.Value * (100 + equip.ItemLevel) / 100)).OrderBy(s => s.StatType);

            stats[equip.EquipTID].OrderBy(s => s.StatType).ShouldBe(expected, $"장비 {equip.EquipTID}");
        }
    }

    [Fact]
    public void 모든_장비는_레이드_스탯이_하나_이상_있다()
    {
        var withStat = GameTable.RaidStatTable.All.Where(r => r.Source == RaidStatSource.Equip).Select(r => r.SourceTID).ToHashSet();

        GameTable.EquipTable.All.Where(e => !withStat.Contains(e.EquipTID)).Select(e => e.EquipTID).ShouldBeEmpty();
    }

    [Fact]
    public void 전투_스탯의_출처는_해당_테이블에서_찾을_수_있다()
    {
        var stats = GameTable.RaidStatTable.All;
        stats.Select(r => (r.Source, r.SourceTID, r.StatType)).ToHashSet().Count.ShouldBe(stats.Count);

        foreach (var row in stats)
        {
            bool exists = row.Source switch
            {
                RaidStatSource.Character => GameTable.CharacterTable.Contains(row.SourceTID),
                RaidStatSource.Level => GameTable.CharacterLevelTable.Contains(row.SourceTID),
                RaidStatSource.Star => GameTable.CharacterStarTable.Contains(row.SourceTID),
                RaidStatSource.Equip => GameTable.EquipTable.Contains(row.SourceTID),
                _ => false,
            };
            exists.ShouldBeTrue($"전투 스탯 TID {row.RaidStatTID}");
        }
    }

    [Fact]
    public void 승리_우편은_만료되지_않고_고정_첨부가_없다()
    {
        var mail = GameTable.MailTemplateTable[8];

        (mail.PeriodDays, mail.Gold, mail.ItemTIDs.Length, mail.ItemCounts.Length,
            mail.CharacterTIDs.Length, mail.EquipTIDs.Length).ShouldBe((0, 0L, 0, 0, 0, 0));
    }
}
