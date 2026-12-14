namespace WSGameServer;

/// <summary>재접속해도 부스트의 오늘 횟수 · 켜진 노드 · 끝나는 시각이 그대로 돌아와야 한다(T-240). 틀리면 재접속으로 횟수가 되살아난다.</summary>
public class ActiveBoostDbTest : IDisposable
{
    private const long UserId = 7;

    private readonly SqliteFixture _db = new();

    public ActiveBoostDbTest()
    {
        GameTableFixture.EnsureLoaded();
        _db.CreateSchema();
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task 저장한_부스트를_다시_읽으면_같은_상태다()
    {
        var db = new DbConnection(_db.Connection);
        (await ActiveBoostDb.LoadAsync(db, UserId)).ShouldBeNull();

        var state = new ActiveBoostState(2, new DateOnly(2026, 12, 15), 506,
                                         new DateTimeOffset(2026, 12, 15, 3, 30, 15, 250, TimeSpan.Zero));
        await ActiveBoostDb.SaveAsync(db, UserId, state);

        (await ActiveBoostDb.LoadAsync(db, UserId)).ShouldBe(state);
    }
}
