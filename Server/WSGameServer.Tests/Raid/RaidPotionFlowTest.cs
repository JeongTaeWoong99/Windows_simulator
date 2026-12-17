using Microsoft.Data.Sqlite;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 레이드 물약(T-221) — 도전에 실은 물약 검사 · 마신 만큼만 승패와 무관하게 빠짐 · 재전송에도 한 번 · 기준 가산.
/// 틀리면 물약이 공짜가 되거나, 안 마신 물약까지 사라진다.
/// </summary>
public class RaidPotionFlowTest
{
    private const int Small = 100090;
    private const int Large = 100092;
    private static readonly Guid RequestId = Guid.Parse("7d3c1c3e-55a1-4c3b-9f7e-2b6f0b1d9a10");

    private static (User User, TestUserBuilder Builder, SqliteFixture Db) Login(params (int Tid, int Level)[] traits)
    {
        var db = new SqliteFixture();
        db.CreateSchema();
        // 테스트 유저 Uid는 1이다. 숙소 Lv30 — 노드 레벨은 DB에 바로 넣는다.
        Execute(db.Connection, "INSERT INTO t_user_building (user_id, building_tid, level) VALUES (1, 4, 30)");
        foreach (var (tid, level) in traits)
        {
            Execute(db.Connection, $"INSERT INTO t_user_trait (user_id, user_trait_tid, level) VALUES (1, {tid}, {level})");
        }

        GameTableFixture.EnsureLoaded();
        var raids = new RaidCatalog();
        raids.LoadAll();
        var logic = new FakeLogicExecutor { RunImmediately = true };
        var queue = new SqliteDBQueue(db, logic);
        var builder = new TestUserBuilder { Raids = raids, QueueOverride = queue, ExecutorOverride = logic };
        builder.ItemUses.LoadAll();
        var user = builder.Build();
        queue.Post(new LoginRepository(user));
        var starter = builder.Channel.SentOf<S_CharacterListResponse>().Last().Characters!.ShouldHaveSingleItem();
        user.SaveRaidParty([starter.CharacterId], GameClock.Instance.UtcNow);
        return (user, builder, db);
    }

    private static S_RaidChallengeResponse Challenge(User user, TestUserBuilder builder, params (int Tid, int Count)[] potions)
    {
        user.ChallengeRaid(1, RequestId, GameClock.Instance.UtcNow,
                           potions.Select(p => new RaidPotionInfo { ItemTID = p.Tid, Count = p.Count }).ToList());
        return builder.Channel.SentOf<S_RaidChallengeResponse>().Last();
    }

    [Fact]
    public void 마신_물약만_져도_빠지고_재전송에는_다시_빠지지_않는다()
    {
        // 시작 캐릭터 체력 1000 · 보스 공격 140 → 6번째에 160(≤20%) → 작은 물약 +150 = 310 → 7번째 170 → 또 마신다.
        // 물약을 다 쓴 뒤 10번째(32초)에 쓰러진다.
        var (user, builder, db) = Login();
        using var _ = db;
        user.AddItem(Small, 3);

        var first = Challenge(user, builder, (Small, 2));
        var replay = Challenge(user, builder, (Small, 2));

        (first.Result, first.Outcome, first.DurationMs).ShouldBe((EResultCode.Ok, ERaidBattleOutcome.PartyDefeated, 32_000));
        first.PotionUses.Select(u => (u.ElapsedMs, u.ItemTID, u.Heal, u.TargetHealth))
            .ShouldBe([(19_200, Small, 150, 310), (22_400, Small, 150, 320)]);
        replay.PotionUses.Count.ShouldBe(2);
        user.GetItemCount(Small).ShouldBe(1);
        CountInDb(db, Small).ShouldBe(1);
    }

    [Fact]
    public void 이기면_마시지_않은_물약은_그대로_남는다()
    {
        // 시작 캐릭터 셋 — 선두가 6번째에 16 → 큰 물약 +50 = 66, 27.2초에 이기기 전에 더 내려가지 않는다.
        var (user, builder, db) = Login();
        using var _ = db;
        var now = GameClock.Instance.UtcNow;
        user.AdminLevel = 1;
        user.ExecuteCheat(new C_CheatRequest { Command = ECheatCommand.GiveCharacter, Arg1 = 1001, Arg2 = 2 }, now);
        user.SaveRaidParty(builder.Channel.SentOf<S_CharacterListResponse>().Last().Characters!.Select(c => c.CharacterId).ToList(), now);
        user.AddItem(Large, 3);

        var result = Challenge(user, builder, (Large, 3));

        (result.Outcome, result.PotionUses.Count, user.GetItemCount(Large)).ShouldBe((ERaidBattleOutcome.Victory, 1, 2));
    }

    [Theory]
    [InlineData(100090, 4, EResultCode.RaidPotionOverCap)]
    [InlineData(100042, 1, EResultCode.InvalidRaidPotion)]
    [InlineData(100090, 0, EResultCode.InvalidRaidPotion)]
    public void 상한을_넘거나_레이드_물약이_아니면_도전하지_않는다(int itemTid, int count, EResultCode expected)
    {
        var (user, builder, db) = Login();
        using var _ = db;
        user.AddItem(itemTid, 5);

        var result = Challenge(user, builder, (itemTid, count));

        (result.Result, user.GetItemCount(itemTid)).ShouldBe((expected, 5));
        builder.Channel.SentOf<S_RaidStatusResponse>().ShouldBeEmpty();
    }

    [Fact]
    public void 보유보다_많이_실으면_도전하지_않는다()
    {
        var (user, builder, db) = Login();
        using var _ = db;
        user.AddItem(Small, 1);

        Challenge(user, builder, (Small, 2)).Result.ShouldBe(EResultCode.NotEnoughItem);
    }

    [Fact]
    public void 숙소_물약_주머니가_상한을_올린다()
    {
        // 402 Lv10 → 403 Lv9 = +5 → 상한 8
        var (user, builder, db) = Login((402, 10), (403, 9));
        using var _ = db;
        user.AddItem(Small, 8);

        (user.RaidPotionCap, Challenge(user, builder, (Small, 8)).Result).ShouldBe((8, EResultCode.Ok));
    }

    [Fact]
    public void 사용_기준은_기본_20퍼센트에_숙소와_도감_아티팩트를_더해_50퍼센트까지()
    {
        var (user, _, db) = Login((402, 10), (403, 9), (404, 10));
        using var _ = db;
        user.RaidPotionThresholdPermille.ShouldBe(400);

        user.LoadArtifacts([new UserArtifactRow { artifact_tid = 47 }, new UserArtifactRow { artifact_tid = 48 },
                            new UserArtifactRow { artifact_tid = 49 }], []);

        user.RaidPotionThresholdPermille.ShouldBe(500);
    }

    [Fact]
    public void 물약은_인벤토리에서_직접_쓸_수_없다()
    {
        var (user, builder, db) = Login();
        using var _ = db;
        user.AddItem(Small, 1);

        user.TryUseConsumable(Small, 1, 0, null, GameClock.Instance.UtcNow).ShouldBeTrue();

        (builder.Channel.SentOf<S_ItemUseResponse>().Last().Result, user.GetItemCount(Small))
            .ShouldBe((EResultCode.RaidOnlyItem, 1));
    }

    private static long CountInDb(SqliteFixture db, int itemTid)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = $"SELECT COALESCE(SUM(count), 0) FROM t_user_inventory WHERE user_id = 1 AND item_id = {itemTid}";
        return (long)cmd.ExecuteScalar()!;
    }

    private static void Execute(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
