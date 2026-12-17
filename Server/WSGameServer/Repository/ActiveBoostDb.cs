using System.Globalization;

namespace WSGameServer;

/// <summary>관리소 액티브 부스트 저장(T-241). 행이 없으면 켠 적 없는 유저다.</summary>
public static class ActiveBoostDb
{
    private const string DateFormat = "yyyy-MM-dd";

    public static async Task<ActiveBoostState?> LoadAsync(DbConnection connection, long userId)
    {
        var row = await connection.QueryFirstOrDefaultAsync<ActiveBoostRow>(
            @"SELECT used_count, used_date, active_trait_tid, active_until
              FROM t_user_active_boost WHERE user_id = @userId;",
            new { userId });

        if (row is null)
        {
            return null;
        }

        return new ActiveBoostState(
            row.used_count,
            DateOnly.ParseExact(row.used_date, DateFormat, CultureInfo.InvariantCulture),
            row.active_trait_tid,
            DateTimeOffset.Parse(row.active_until, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal));
    }

    public static Task SaveAsync(DbConnection connection, long userId, ActiveBoostState state)
    {
        return connection.ExecuteAsync(
            @"INSERT INTO t_user_active_boost (user_id, used_count, used_date, active_trait_tid, active_until)
              VALUES (@userId, @usedCount, @usedDate, @activeTid, @activeUntil)
              ON CONFLICT(user_id) DO UPDATE SET
                 used_count = excluded.used_count, used_date = excluded.used_date,
                 active_trait_tid = excluded.active_trait_tid, active_until = excluded.active_until;",
            new
            {
                userId,
                usedCount   = state.UsedCount,
                usedDate    = state.UsedDate.ToString(DateFormat, CultureInfo.InvariantCulture),
                activeTid   = state.ActiveTraitTid,
                activeUntil = state.ActiveUntil.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            });
    }

    private sealed record ActiveBoostRow
    {
        public int    used_count       { get; init; }
        public string used_date        { get; init; } = "";
        public int    active_trait_tid { get; init; }
        public string active_until     { get; init; } = "";
    }
}

/// <summary>부스트 상태 한 줄을 덮어쓴다.</summary>
public sealed class SaveActiveBoostRepository : IRepository
{
    private readonly ActiveBoostState _state;

    public SaveActiveBoostRepository(User user, ActiveBoostState state)
    {
        User   = user;
        _state = state;
    }

    public long Key => User.DbKey;

    public User User { get; }

    public ActiveBoostState State => _state;

    public Task ExecuteAsync(DbConnection connection) => ActiveBoostDb.SaveAsync(connection, User.Uid, _state);

    public void Apply()
    {
    }
}
