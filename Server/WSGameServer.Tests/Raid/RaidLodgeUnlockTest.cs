using Microsoft.Data.Sqlite;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 레이드 해금(2001)은 숙소 Lv1 이상이면 서버가 연다(T-222). 레이드에 들어온다고 저절로 열리면 안 되고,
/// 숙소를 지은 순간 티켓 3장과 함께 열려야 한다. 이미 연 유저는 숙소가 없어도 되돌리지 않는다.
/// </summary>
public class RaidLodgeUnlockTest
{
    private const int RaidUnlock = 2001;

    private static (User User, TestUserBuilder Builder, SqliteFixture Db) Login(Action<SqliteFixture>? seed = null)
    {
        var db = new SqliteFixture();
        db.CreateSchema();
        seed?.Invoke(db);
        GameTableFixture.EnsureLoaded();
        var raids = new RaidCatalog();
        raids.LoadAll();
        var logic = new FakeLogicExecutor { RunImmediately = true };
        var queue = new SqliteDBQueue(db, logic);
        var builder = new TestUserBuilder { Raids = raids, QueueOverride = queue, ExecutorOverride = logic };
        var user = builder.Build();
        queue.Post(new LoginRepository(user));
        builder.Channel.Sent.Clear();
        return (user, builder, db);
    }

    private static S_RaidStatusResponse Status(User user, TestUserBuilder builder)
    {
        user.SendRaidStatus(GameClock.Instance.UtcNow);
        return builder.Channel.SentOf<S_RaidStatusResponse>().Last();
    }

    [Fact]
    public void 숙소가_없으면_레이드가_열리지_않는다()
    {
        var (user, builder, db) = Login();
        using var _ = db;

        var status = Status(user, builder);

        (user.IsUnlocked(RaidUnlock), status.Unlocked, status.Bosses!.Count).ShouldBe((false, false, 0));
    }

    [Fact]
    public void 숙소를_지으면_레이드가_열리고_티켓_세_장을_받는다()
    {
        var (user, builder, db) = Login();
        using var _ = db;

        RaidTestUsers.BuildLodge(user);

        var unlocked = builder.Channel.SentOf<S_UnlockResponse>().ShouldHaveSingleItem();
        var status = Status(user, builder);
        (unlocked.UnlockTID, status.Unlocked, status.TicketCount).ShouldBe((RaidUnlock, true, 3));
    }

    [Fact]
    public void 이미_레이드를_연_유저는_숙소가_없어도_그대로다()
    {
        // 테스트 유저 Uid는 1이다(TestUserBuilder 기본값).
        var (user, builder, db) = Login(seed: fixture => Execute(fixture.Connection,
            $"INSERT INTO t_user_unlock (user_id, unlock_tid) VALUES (1, {RaidUnlock})"));
        using var _ = db;

        var status = Status(user, builder);

        (user.GetBuildingLevel(RaidTestUsers.Lodge), status.Unlocked).ShouldBe((0, true));
    }

    private static void Execute(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
