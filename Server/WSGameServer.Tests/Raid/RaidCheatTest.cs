using MikaProtocol;

namespace WSGameServer;

/// <summary>레이드 전투 미리보기 치트가 지정한 스킬로 계산만 하고 티켓·보상은 건드리지 않는지 검증한다.</summary>
public class RaidCheatTest
{
    [Fact]
    public void 미리보기는_스킬을_붙여_계산하고_티켓과_우편은_그대로다()
    {
        using var db = new SqliteFixture();
        db.CreateSchema();
        GameTableFixture.EnsureLoaded();
        var raids = new RaidCatalog();
        raids.LoadAll();
        var logic = new FakeLogicExecutor { RunImmediately = true };
        var queue = new SqliteDBQueue(db, logic);
        var builder = new TestUserBuilder { Raids = raids, QueueOverride = queue, ExecutorOverride = logic };
        var user = builder.Build();
        queue.Post(new LoginRepository(user));
        RaidTestUsers.BuildLodge(user);
        user.AdminLevel = 1;
        var starter = builder.Channel.SentOf<S_CharacterListResponse>().Last().Characters!.ShouldHaveSingleItem();
        var now = GameClock.Instance.UtcNow;
        user.SaveRaidParty([starter.CharacterId], now);

        // 돌문 수호자(1)에 포효(1)를 붙인다.
        user.ExecuteCheat(new C_CheatRequest { Command = ECheatCommand.SimulateRaid, Arg1 = 1, Arg2 = 1 }, now);

        var response = builder.Channel.SentOf<S_CheatResponse>().ShouldHaveSingleItem();
        response.Result.ShouldBe(EResultCode.Ok);
        response.Message.ShouldContain("스킬타격=");
        response.Message.ShouldNotContain("스킬타격=0");
        user.SendRaidStatus(now);
        builder.Channel.SentOf<S_RaidStatusResponse>().ShouldHaveSingleItem().TicketCount.ShouldBe(3);
        builder.Channel.SentOf<S_MailArrivedResponse>().ShouldBeEmpty();
    }
}
