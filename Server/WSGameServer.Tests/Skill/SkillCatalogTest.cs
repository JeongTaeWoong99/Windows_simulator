using GameData;

namespace WSGameServer;

/// <summary>스킬 표 · 보유자 표를 읽어 보유자별 액티브 스킬과 흡혈 합계를 만든다(T-228). 잘못된 행은 기동 때 막는다.</summary>
public class SkillCatalogTest
{
    private const int Hero = 1001;

    public SkillCatalogTest() => GameTableFixture.EnsureLoaded();

    private static SkillTableRow Active(int tid, int value = 600, SkillTarget target = SkillTarget.All, int cooldown = 12_000)
        => new() { SkillTID = tid, Kind = SkillKind.Active, Effect = SkillEffect.Damage, ValuePermille = value, Target = target, CooldownMs = cooldown };

    private static SkillTableRow LifeSteal(int tid, int value)
        => new() { SkillTID = tid, Kind = SkillKind.Passive, Effect = SkillEffect.LifeSteal, ValuePermille = value, Target = SkillTarget.None };

    private static SkillOwnerTableRow Own(int tid, SkillOwnerType type, int ownerTid, int skillTid)
        => new() { SkillOwnerTID = tid, OwnerType = type, OwnerTID = ownerTid, SkillTID = skillTid };

    [Fact]
    public void 실데이터의_회색곰은_포효를_가진다()
    {
        var catalog = new SkillCatalog();
        catalog.LoadAll();

        (catalog.ActiveSkillsOf(SkillOwnerType.RaidBoss, 2).ShouldHaveSingleItem(), catalog.LifeStealOf(SkillOwnerType.RaidBoss, 2))
            .ShouldBe((new ActiveSkill(1, SkillTarget.All, 600, 12_000), 0));
    }

    [Fact]
    public void 실데이터의_갱도_박쥐_군주는_흡혈_300을_가지고_액티브는_없다()
    {
        var catalog = new SkillCatalog();
        catalog.LoadAll();

        (catalog.LifeStealOf(SkillOwnerType.RaidBoss, 4), catalog.ActiveSkillsOf(SkillOwnerType.RaidBoss, 4).Count).ShouldBe((300, 0));
    }

    [Fact]
    public void 실데이터의_두더지_군주는_맨_뒤를_노리는_땅굴_기습을_가진다()
    {
        var catalog = new SkillCatalog();
        catalog.LoadAll();

        catalog.ActiveSkillsOf(SkillOwnerType.RaidBoss, 5).ShouldHaveSingleItem().ShouldBe(new ActiveSkill(3, SkillTarget.Back, 1_500, 6_000));
    }

    [Fact]
    public void 흡혈은_더하고_액티브는_보유_TID_순서다()
    {
        var catalog = new SkillCatalog();
        catalog.Load([Active(1), Active(2, 300, SkillTarget.Front, 5_000), LifeSteal(3, 100), LifeSteal(4, 250)],
                     [Own(20, SkillOwnerType.Character, Hero, 1), Own(10, SkillOwnerType.Character, Hero, 2),
                      Own(11, SkillOwnerType.Character, Hero, 3), Own(12, SkillOwnerType.Character, Hero, 4)]);

        (string.Join(",", catalog.ActiveSkillsOf(SkillOwnerType.Character, Hero).Select(s => s.SkillTid)),
            catalog.LifeStealOf(SkillOwnerType.Character, Hero), catalog.ActiveSkillsOf(SkillOwnerType.Character, 9999).Count)
            .ShouldBe(("2,1", 350, 0));
    }

    [Fact]
    public void 패시브에_대상이나_쿨타임이_있으면_막는다()
    {
        var bad = LifeSteal(3, 100);
        bad.Target = SkillTarget.All;

        Should.Throw<InvalidOperationException>(() => new SkillCatalog().Load([bad], []));
    }

    [Fact]
    public void 액티브에_대상이나_쿨타임이_없으면_막는다()
    {
        Should.Throw<InvalidOperationException>(() => new SkillCatalog().Load([Active(1, target: SkillTarget.None)], []));
        Should.Throw<InvalidOperationException>(() => new SkillCatalog().Load([Active(1, cooldown: 0)], []));
    }

    [Fact]
    public void 액티브는_피해_패시브는_흡혈만_된다()
    {
        var activeLifeSteal = Active(1);
        activeLifeSteal.Effect = SkillEffect.LifeSteal;

        Should.Throw<InvalidOperationException>(() => new SkillCatalog().Load([activeLifeSteal], []));
    }

    [Theory]
    [InlineData(SkillOwnerType.RaidBoss, 999)]
    [InlineData(SkillOwnerType.Character, 999_999)]
    [InlineData(SkillOwnerType.Star, 99)]
    [InlineData(SkillOwnerType.Equip, 999_999)]
    public void 없는_보유자를_가리키면_막는다(SkillOwnerType type, int ownerTid)
    {
        Should.Throw<InvalidOperationException>(() => new SkillCatalog().Load([Active(1)], [Own(1, type, ownerTid, 1)]));
    }
}
