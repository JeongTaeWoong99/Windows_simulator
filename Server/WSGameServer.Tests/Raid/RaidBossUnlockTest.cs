using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 후속 레이드 보스는 조건(계정 레벨 · 선행 해금)을 채우면 서버가 자동으로 연다(T-223).
/// 레이드 목록은 해금한 보스만 보내므로, 자동으로 열지 않으면 클라는 그 보스를 볼 수도 열 수도 없다.
/// </summary>
public class RaidBossUnlockTest
{
    private const int GreyBearUnlock   = 2002;
    private const int GreyBearBoss     = 2;
    private const int PineSpiritUnlock = 2003;
    private const int PineSpiritBoss   = 3;
    private const int BatLordUnlock    = 2004;
    private const int BatLordBoss      = 4;
    private const int MoleLordUnlock   = 2005;
    private const int MoleLordBoss     = 5;

    // AccountLevelTable Lv2~20 RequiredExp 합 = 12,296 → 정확히 Lv20 · 남은 경험치 0
    private const long ExpToLevel20 = 12_296;

    // AccountLevelTable Lv2~30 RequiredExp 합 = 78,600 → 정확히 Lv30 · 남은 경험치 0
    private const long ExpToLevel30 = 78_600;

    // AccountLevelTable Lv2~40 RequiredExp 합 = 489,360 → 정확히 Lv40 · 남은 경험치 0
    private const long ExpToLevel40 = 489_360;

    // AccountLevelTable Lv2~50 RequiredExp 합 = 3,032,880 → 정확히 Lv50 · 남은 경험치 0
    private const long ExpToLevel50 = 3_032_880;

    private static (User User, TestUserBuilder Builder, IDisposable Db) LoggedIn()
    {
        var db = new SqliteFixture();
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
        builder.Channel.Sent.Clear();
        return (user, builder, db);
    }

    private static List<int> BossesInStatus(User user, TestUserBuilder builder)
    {
        user.SendRaidStatus(GameClock.Instance.UtcNow);
        return builder.Channel.SentOf<S_RaidStatusResponse>().Last().Bosses!.Select(b => b.BossTID).ToList();
    }

    [Fact]
    public void 계정_Lv30에_닿으면_백년_소나무_정령이_열리고_목록에_뜬다()
    {
        var (user, builder, db) = LoggedIn();
        using var _ = db;

        user.GainAccountExp(ExpToLevel30, notify: true);

        // Lv1 → 30을 한 번에 넘으면 Lv20 회색곰과 Lv30 소나무 정령이 함께 열린다.
        var unlocked = builder.Channel.SentOf<S_UnlockResponse>().Select(r => r.UnlockTID).Order();
        (user.AccountLevel, string.Join(",", unlocked), string.Join(",", BossesInStatus(user, builder)))
            .ShouldBe((30, $"{GreyBearUnlock},{PineSpiritUnlock}", $"1,{GreyBearBoss},{PineSpiritBoss}"));
    }

    [Fact]
    public void 계정_Lv40에_닿으면_갱도_박쥐_군주까지_열린다()
    {
        var (user, builder, db) = LoggedIn();
        using var _ = db;

        user.GainAccountExp(ExpToLevel40 - 1, notify: true);
        bool openedAt39 = user.IsUnlocked(BatLordUnlock);
        user.GainAccountExp(1, notify: true);

        (openedAt39, user.AccountLevel, string.Join(",", BossesInStatus(user, builder)))
            .ShouldBe((false, 40, $"1,{GreyBearBoss},{PineSpiritBoss},{BatLordBoss}"));
    }

    [Fact]
    public void 계정_Lv50에_닿으면_황금_탐욕의_두더지_군주까지_열린다()
    {
        var (user, builder, db) = LoggedIn();
        using var _ = db;

        user.GainAccountExp(ExpToLevel50 - 1, notify: true);
        bool openedAt49 = user.IsUnlocked(MoleLordUnlock);
        user.GainAccountExp(1, notify: true);

        (openedAt49, user.AccountLevel, string.Join(",", BossesInStatus(user, builder)))
            .ShouldBe((false, 50, $"1,{GreyBearBoss},{PineSpiritBoss},{BatLordBoss},{MoleLordBoss}"));
    }

    [Fact]
    public void 계정_Lv29에서는_열리지_않는다()
    {
        var (user, builder, db) = LoggedIn();
        using var _ = db;

        user.GainAccountExp(ExpToLevel30 - 1, notify: true);

        (user.AccountLevel, user.IsUnlocked(PineSpiritUnlock), string.Join(",", BossesInStatus(user, builder)))
            .ShouldBe((29, false, $"1,{GreyBearBoss}"));
    }

    [Fact]
    public void 계정_Lv20에_닿으면_회색곰_우두머리만_열린다()
    {
        var (user, builder, db) = LoggedIn();
        using var _ = db;

        user.GainAccountExp(ExpToLevel20, notify: true);

        var unlocked = builder.Channel.SentOf<S_UnlockResponse>().ShouldHaveSingleItem();
        (user.AccountLevel, unlocked.UnlockTID, string.Join(",", BossesInStatus(user, builder)))
            .ShouldBe((20, GreyBearUnlock, $"1,{GreyBearBoss}"));
    }
}
