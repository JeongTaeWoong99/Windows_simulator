using MikaProtocol;

namespace WSGameServer;

/// <summary>실제 SQLite에 레이드 도전과 우편 수령이 연결되고, 재전송해도 보상은 한 번 지급되는지 검증한다.</summary>
public class RaidFlowTest
{
    [Fact]
    public void 첫_레이드_재전송에도_티켓_한_장과_보상_우편_한_통만_처리한다()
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

        var starter = builder.Channel.SentOf<S_CharacterListResponse>().Last().Characters!.ShouldHaveSingleItem();
        var now = GameClock.Instance.UtcNow;
        // 돌문 수호자는 시작 캐릭터 혼자로는 못 이긴다 — 같은 캐릭터 둘을 더 받아 셋이 도전한다.
        user.AdminLevel = 1;
        user.ExecuteCheat(new C_CheatRequest { Command = ECheatCommand.GiveCharacter, Arg1 = 1001, Arg2 = 2 }, now);
        var party = builder.Channel.SentOf<S_CharacterListResponse>().Last().Characters!.Select(c => c.CharacterId).ToList();
        party.Count.ShouldBe(3);
        user.SendRaidStatus(now);
        var opened = builder.Channel.SentOf<S_RaidStatusResponse>().ShouldHaveSingleItem();
        (opened.Unlocked, opened.TicketCount).ShouldBe((true, 3));
        user.SaveRaidParty(party, now);
        builder.Channel.SentOf<S_RaidSavePartyResponse>().ShouldHaveSingleItem().Result.ShouldBe(EResultCode.Ok);

        var requestId = Guid.Parse("6f0b2b85-a816-4f39-ba3b-164293136051");
        user.ChallengeRaid(1, requestId, now);
        user.ChallengeRaid(1, requestId, now);

        var responses = builder.Channel.SentOf<S_RaidChallengeResponse>();
        responses.Count.ShouldBe(2);
        foreach (var response in responses)
        {
            (response.Result, response.RequestId, response.Outcome, response.DurationMs, response.TicketCount, response.RewardBoxItemTID)
                .ShouldBe((EResultCode.Ok, requestId, ERaidBattleOutcome.Victory, 27_200, 2, 100_075));
        }

        var raidMail = builder.Channel.SentOf<S_MailArrivedResponse>().ShouldHaveSingleItem().Mails!.ShouldHaveSingleItem();
        (raidMail.TemplateTid, raidMail.Items!.ShouldHaveSingleItem().ItemId)
            .ShouldBe((MailCatalog.RaidRewardTemplateTid, 100_075));
        user.TryClaimMail(raidMail.MailId, now);
        new GachaService(new GachaPoolCatalog(), raids).OpenBox(user, 100_075, 1, now);

        var claim = builder.Channel.SentOf<S_MailClaimResponse>().ShouldHaveSingleItem();
        (claim.Result, claim.RemainingCount).ShouldBe((EResultCode.Ok, 0));
        var box = builder.Channel.SentOf<S_ItemUseResponse>().ShouldHaveSingleItem();
        (box.Result, user.Gold, user.GetItemCount(100_075)).ShouldBe((EResultCode.Ok, 1000L, 0));
    }

    [Fact]
    public async Task 레이드권을_쓰면_세_장을_넘겨_티켓이_쌓이고_DB에도_남는다()
    {
        using var db = new SqliteFixture();
        db.CreateSchema();
        GameTableFixture.EnsureLoaded();
        var raids = new RaidCatalog();
        raids.LoadAll();
        var logic = new FakeLogicExecutor { RunImmediately = true };
        var queue = new SqliteDBQueue(db, logic);
        var builder = new TestUserBuilder { Raids = raids, QueueOverride = queue, ExecutorOverride = logic };
        builder.ItemUses.LoadAll();
        var user = builder.Build();
        queue.Post(new LoginRepository(user));
        RaidTestUsers.BuildLodge(user);
        user.AddItem(RaidTicketItem, 2);

        var now = GameClock.Instance.UtcNow;
        user.TryUseConsumable(RaidTicketItem, 2, 0, null, now).ShouldBeTrue();

        // 첫 해금 3장 + 레이드권 2장 = 5장
        var used = builder.Channel.SentOf<S_ItemUseResponse>().ShouldHaveSingleItem();
        var status = builder.Channel.SentOf<S_RaidStatusResponse>().Last();
        var stored = (await RaidDb.LoadAsync(new DbConnection(db.Connection), user.Uid)).ShouldNotBeNull();
        (used.Result, used.UsedCount, user.GetItemCount(RaidTicketItem), status.TicketCount, stored.Tickets.Count)
            .ShouldBe((EResultCode.Ok, 2, 0, 5, 5));
    }

    private const int RaidTicketItem = 100_076;
}
