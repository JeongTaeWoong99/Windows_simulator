using GameData;

namespace WSGameServer;

/// <summary>
/// 숙소 트리 노드(T-224) — 캐릭터 경험치 가산 · 물약 주머니(레벨별 누적값). 경험치 노드는 인챈트 경험치 칸과 같은 괄호에 더해지고,
/// 물약 주머니는 레벨당 효과 × 레벨이 아니라 <c>LevelValues</c>의 계단을 따른다. 계단 길이가 레벨 수와 다르면 기동이 멈춰야 한다.
/// </summary>
public class UserLodgeTraitTest
{
    private static readonly DateTime Base = TestUserBuilder.Base;

    private const int  AllRounderTid  = 1001;
    private const long CharacterId    = 500;
    private const int  ExpNode        = 401;
    private const int  PotionNode     = 403;

    public UserLodgeTraitTest() => GameTableFixture.EnsureLoaded();

    /// <summary>발굴 Lv1 판정당 경험치 3, 곡선 Lv2 10 · Lv3 12인 유저. 특성 표는 엑셀 그대로다.</summary>
    private static User UserWith(params (int Tid, int Level)[] traits)
    {
        var b = new TestUserBuilder().WithExcavationDrops();
        b.Levels.Load(new[]
        {
            new IndustryLevelTableRow
            {
                IndustryLevelTID = 201, IndustryType = IndustryType.Excavation, Level = 1,
                Name = "개울", RequiredScore = 30_000, ExpPerJudge = 3,
            },
        });
        b.Growth.Load(new[]
        {
            new CharacterLevelTableRow { CharacterLevelTID = 1, RequiredExp = 0,  SpeedAddPermille = 0 },
            new CharacterLevelTableRow { CharacterLevelTID = 2, RequiredExp = 10, SpeedAddPermille = 0 },
            new CharacterLevelTableRow { CharacterLevelTID = 3, RequiredExp = 12, SpeedAddPermille = 0 },
        });

        var user = b.Build();
        user.LoadTraits(traits.Select(t => new UserTraitRow { user_trait_tid = t.Tid, level = t.Level }).ToList());
        user.LoadCharacters(new[]
        {
            new CharacterRow { character_id = CharacterId, character_tid = AllRounderTid, level = 1, exp = 0 },
        });
        user.WorkStation.Load(new[] { new WorkStationSlot(0, IndustryType.Excavation, CharacterId, Base) });
        return user;
    }

    [Fact]
    public void 경험치_노드만큼_판정_경험치가_늘고_소수는_버린다()
    {
        // 판정 5회 × 3 = 15 · 경험치 노드 Lv5 = +100‰ → 15 × 1.1 = 16.5 → 16 → Lv2(10) 남은 6. 노드가 없으면 남은 5다.
        var user = UserWith((ExpNode, 5));

        user.SettleWorkStation(Base.AddSeconds(150));

        user.TryGetCharacter(CharacterId, out var character).ShouldBeTrue();
        (character.Level, character.Exp).ShouldBe((2, 6));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(8, 4)]
    [InlineData(9, 5)]
    public void 물약_주머니는_레벨별_누적값을_따른다(int level, int bonus)
    {
        // 엑셀 LevelValues = 1,1,2,2,3,3,4,4,5 — Lv0은 기본 레벨이라 가산이 없다.
        var user = level == 0 ? UserWith() : UserWith((PotionNode, level));

        user.RaidPotionCapBonus.ShouldBe(bonus);
    }

    [Fact]
    public void 레벨별_값의_개수가_레벨_수와_다르면_적재가_멈춘다()
    {
        var catalog = new UserTraitCatalog();
        var bad = new UserTraitTableRow
        {
            UserTraitTID = 999, Name = "계단", TraitPoint = 1, EffectType = UserTraitEffect.RaidPotionCapAdd,
            BaseLevel = 0, MaxLevel = 3, BuildingTID = TestBuildings.Office, LevelValues = new[] { 1, 2 },
        };

        Should.Throw<InvalidOperationException>(() => catalog.Load(
            new[] { bad }, new[] { TestBuildings.Building(TestBuildings.Office, 3) }, TestBuildings.FreeLevels(TestBuildings.Office, 3)));
    }
}
