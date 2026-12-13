using GameData;
using MikaProtocol;

namespace WSGameServer;

/// <summary>캐릭터가 보유자 표로 가진 스킬 · 흡혈이 실제 레이드 도전 결과와 로그에 실린다(T-228).</summary>
public class RaidCharacterSkillTest
{
    [Fact]
    public void 캐릭터가_가진_액티브_스킬과_흡혈이_도전_로그에_실린다()
    {
        using var db = new SqliteFixture();
        db.CreateSchema();
        GameTableFixture.EnsureLoaded();
        var skills = new SkillCatalog();
        skills.Load(
        [
            new SkillTableRow { SkillTID = 1, Kind = SkillKind.Active, Effect = SkillEffect.Damage, ValuePermille = 600, Target = SkillTarget.All, CooldownMs = 12_000 },
            new SkillTableRow { SkillTID = 900, Kind = SkillKind.Passive, Effect = SkillEffect.LifeSteal, ValuePermille = 500, Target = SkillTarget.None },
        ],
        [
            new SkillOwnerTableRow { SkillOwnerTID = 1, OwnerType = SkillOwnerType.Character, OwnerTID = 1001, SkillTID = 1 },
            new SkillOwnerTableRow { SkillOwnerTID = 2, OwnerType = SkillOwnerType.Character, OwnerTID = 1001, SkillTID = 900 },
        ]);
        var raids = new RaidCatalog(skills);
        raids.LoadAll();
        var logic = new FakeLogicExecutor { RunImmediately = true };
        var queue = new SqliteDBQueue(db, logic);
        var builder = new TestUserBuilder { Raids = raids, QueueOverride = queue, ExecutorOverride = logic };
        var user = builder.Build();
        queue.Post(new LoginRepository(user));
        RaidTestUsers.BuildLodge(user);
        var now = GameClock.Instance.UtcNow;
        user.AdminLevel = 1;
        user.ExecuteCheat(new C_CheatRequest { Command = ECheatCommand.GiveCharacter, Arg1 = 1001, Arg2 = 2 }, now);
        var party = builder.Channel.SentOf<S_CharacterListResponse>().Last().Characters!.Select(c => c.CharacterId).ToList();
        user.SendRaidStatus(now);
        user.SaveRaidParty(party, now);

        user.ChallengeRaid(1, Guid.NewGuid(), now);

        var hits = builder.Channel.SentOf<S_RaidChallengeResponse>().ShouldHaveSingleItem().Hits!;
        int bossIndex = party.Count;
        (hits.Any(h => h.AttackerIndex < bossIndex && h.SkillTID == 1),
            hits.Any(h => h.AttackerIndex < bossIndex && h.SkillTID == 0 && h.AttackerHeal > 0),
            hits.Where(h => h.SkillTID == 1).All(h => h.AttackerHeal == 0))
            .ShouldBe((true, true, true));
    }
}
