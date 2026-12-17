using Microsoft.Data.Sqlite;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 숙소 「레이드 체력·공격력」 노드(T-224)가 편성의 체력 · 공격력 배율 합에 더해지는지 — 전투 시간으로 확인한다.
/// 틀리면 노드를 찍어도 레이드가 그대로이거나, 고정값(장비)에까지 배율이 붙는다.
/// </summary>
public class RaidLodgeTraitTest
{
    private const int Lodge    = 4;
    private const int StatNode = 402;

    private static (User User, TestUserBuilder Builder, SqliteFixture Db) Login(int statNodeLevel)
    {
        var db = new SqliteFixture();
        db.CreateSchema();
        // 테스트 유저 Uid는 1이다. 숙소 Lv10 = 포인트 10 → 노드 Lv10을 찍을 수 있다.
        Execute(db.Connection, $"INSERT INTO t_user_building (user_id, building_tid, level) VALUES (1, {Lodge}, 10)");
        if (statNodeLevel > 0)
        {
            Execute(db.Connection, $"INSERT INTO t_user_trait (user_id, user_trait_tid, level) VALUES (1, {StatNode}, {statNodeLevel})");
        }

        GameTableFixture.EnsureLoaded();
        var raids = new RaidCatalog();
        raids.LoadAll();
        var logic = new FakeLogicExecutor { RunImmediately = true };
        var queue = new SqliteDBQueue(db, logic);
        var builder = new TestUserBuilder { Raids = raids, QueueOverride = queue, ExecutorOverride = logic };
        var user = builder.Build();
        queue.Post(new LoginRepository(user));
        return (user, builder, db);
    }

    private static S_RaidChallengeResponse Challenge(User user, TestUserBuilder builder)
    {
        var starter = builder.Channel.SentOf<S_CharacterListResponse>().Last().Characters!.ShouldHaveSingleItem();
        var now = GameClock.Instance.UtcNow;
        user.SaveRaidParty([starter.CharacterId], now);
        user.ChallengeRaid(1, Guid.Parse("0c8a8a64-2f8e-4b8d-9a0e-6d9f8f1a2b3c"), now);
        return builder.Channel.SentOf<S_RaidChallengeResponse>().ShouldHaveSingleItem();
    }

    [Fact]
    public void 노드가_없으면_시작_캐릭터는_8번_맞고_보스에_1600을_넣는다()
    {
        // 돌문 수호자 공격력 140 · 3.2초 → 체력 1000은 8번째(25.6초)에 쓰러진다.
        // 그때까지 공격력 100으로 16타(같은 시각엔 편성이 먼저) = 1600 → 보스 체력 5000 − 1600 = 3400
        var (user, builder, db) = Login(statNodeLevel: 0);
        using var _ = db;

        var result = Challenge(user, builder);

        (result.Outcome, result.DurationMs, result.BossRemainingHealth)
            .ShouldBe((ERaidBattleOutcome.PartyDefeated, 25_600, 3_400));
    }

    [Fact]
    public void 노드_Lv10이면_체력과_공격력이_20퍼센트_올라_더_버티고_더_넣는다()
    {
        // 체력 1000 × 1.2 = 1200 → 9번째(28.8초)에 쓰러진다. 공격력 100 × 1.2 = 120으로 18타 = 2160 → 5000 − 2160 = 2840
        var (user, builder, db) = Login(statNodeLevel: 10);
        using var _ = db;

        var result = Challenge(user, builder);

        (result.Outcome, result.DurationMs, result.BossRemainingHealth)
            .ShouldBe((ERaidBattleOutcome.PartyDefeated, 28_800, 2_840));
    }

    private static void Execute(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
