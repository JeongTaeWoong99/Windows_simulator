using GameData;
using MikaProtocol;

namespace WSGameServer;

public class AccountRepository : IRepository
{
    private const int FirstWorkSlotIndex = 0;
    private const int SecondWorkSlotIndex = 1;

    private long _userId;
    private bool _isNewbie;

    private AccountResultRow? _resultRow;

    public AccountRepository(User user)
    {
        User = user;
    }

    public long Key => User.DbKey;

    public User User { get; init; }

    public async Task ExecuteAsync(DbConnection connection)
    {
        var row = await connection.QueryFirstOrDefaultAsync<AccountQueryRow>(
            "SELECT user_id FROM t_user WHERE provider_id = @pid",
        new {pid = User.Pid});

        // 2) 없으면 자동 가입
        if (row is null)
        {
            await CreateAccountAsync(connection);
            _isNewbie = true;
        }
        else
        {
            _userId = row.user_id; // 있으면 _userId에 넣어주기
        }
        
        // 3) AccountResultRow 채워주기
        _resultRow = await connection.QueryFirstOrDefaultAsync<AccountResultRow>(
            "SELECT user_id, nickname, admin_level, is_deleted, is_banned FROM t_user WHERE user_id = @userId",
            new {userId = _userId});
    }

    private Task CreateAccountAsync(DbConnection connection)
    {
        // 최초 로그인 적재 전에 계정 · 시작 캐릭터 2명의 배치 · 시작 자원을 한 번에 저장한다 (#165 · #171).
        return connection.InTransactionAsync(async tx =>
        {
            var userId = await tx.ExecuteScalarAsync<long>(
                "INSERT INTO t_user (provider_id, nickname) VALUES (@pid, @nickname) RETURNING user_id",
                new { pid = User.Pid, nickname = User.NickName });

            await AssignStarterAsync(tx, userId, WSGameServer.User.DefaultCharacterTid, FirstWorkSlotIndex, IndustryType.Farming);
            await AssignStarterAsync(tx, userId, (int)Constants.SecondCharacterTid, SecondWorkSlotIndex, IndustryType.Mining);
            await GrantStarterResourcesAsync(tx, userId);

            _userId = userId;
        });
    }

    // 시작 캐릭터를 캐릭터 목록 칸(= 작업슬롯 번호)에 넣고 그 작업슬롯에 배치한다.
    private static async Task AssignStarterAsync(DbConnection tx, long userId, int characterTid, int slotIndex, IndustryType industry)
    {
        var characterId = await GrantCharacterRepository.InsertCharacterAsync(tx, userId, characterTid, EContainer.Inventory, slotIndex);

        await tx.ExecuteAsync(
            @"INSERT INTO t_user_workstation_slot (user_id, slot_index, industry, industry_level, character_id)
              VALUES (@userId, @slotIndex, @industry, @industryLevel, @characterId)",
            new
            {
                userId,
                slotIndex,
                industry = (int)industry,
                industryLevel = WorkStationSlot.DefaultIndustryLevel,
                characterId,
            });
    }

    // 산업마다 첫 자원(그 산업 ItemType의 가장 작은 TID)을 인벤토리 앞 칸부터 넣는다.
    private static async Task GrantStarterResourcesAsync(DbConnection tx, long userId)
    {
        var slot = 0;
        foreach (var itemTid in StarterResourceTids())
        {
            await tx.ExecuteAsync(
                @"INSERT INTO t_user_inventory (user_id, container, slot, item_id, count)
                  VALUES (@userId, @container, @slot, @itemTid, @count)",
                new { userId, container = (int)EContainer.Inventory, slot, itemTid, count = Constants.StarterResourceCount });
            slot++;
        }
    }

    private static IEnumerable<int> StarterResourceTids()
    {
        return Enum.GetValues<IndustryType>()
            .Where(industry => industry is > IndustryType.None and < IndustryType.Max)
            .Select(industry => GameTable.ItemTable.All
                .Where(row => (byte)row.ItemType == (byte)industry)
                .Min(row => row.ItemTID));
    }

    public void Apply()
    {
        if (_resultRow == null)
        {
            // 방금 INSERT하거나 SELECT한 행이 없다 — 데이터 이상이다. 무응답으로 두지 않는다.
            User.OnDbFailed(nameof(AccountRepository), new InvalidOperationException($"t_user 행 없음 user_id={_userId}"));
            return;
        }

        if (_resultRow.is_banned == 1)
        {
            Reject(EResultCode.Banned, "밴");
            return;
        }

        if (_resultRow.is_deleted == 1)
        {
            Reject(EResultCode.Deleted, "삭제");
            return;
        }

        User.Initialize(_userId, _resultRow.nickname, _resultRow.admin_level, _isNewbie);
        return;

        // 응답부터 보내고 끊는다 — 조용히 return하면 클라는 영원히 기다린다.
        void Reject(EResultCode code, string reason)
        {
            ServerLog.Warn("로그인", $"거절 — {reason} 계정. Uid={_userId} Pid={User.Pid} sid={User.SessionId}");
            User.Send(new S_LoginResponse { Result = code, SessionId = User.SessionId });
            User.Destroy();
            User.CloseChannel();
        }
    }

    // Row 프로퍼티 = DB 컬럼명 그대로 — RepositoryContracts.cs 상단 주석 참조
    private sealed record AccountQueryRow
    {
        public long user_id { get; init; }
    }

    private sealed record AccountResultRow
    {
        public long user_id { get; init; }
        public required string nickname { get; init; }
        public int admin_level { get; init; }
        public int is_deleted { get; init; }
        public int is_banned { get; init; }
    }
}
