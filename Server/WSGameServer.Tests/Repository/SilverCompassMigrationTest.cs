namespace WSGameServer;

/// <summary>
/// 나침반 2종 정리(#168) 마이그레이션 <c>0018</c>이 은빛 나침반(100011)을 황금 나침반(100037)으로 옮기는지 지킨다.
/// 틀리면 표에서 사라진 은빛 나침반이 인벤토리·버프에 고아로 남는다.
/// </summary>
public class SilverCompassMigrationTest : IDisposable
{
    private const int MigrationVersion = 18;

    private readonly SqliteFixture _db = new();

    public SilverCompassMigrationTest()
    {
        var all = DbMigrator.LoadFrom(DbMigrator.DefaultDirectory);
        DbMigrator.Apply(_db.Connection, all.Where(m => m.Version < MigrationVersion).ToList());
    }

    public void Dispose() => _db.Dispose();

    private void ApplyMigration() => DbMigrator.Apply(_db.Connection, DbMigrator.LoadFrom(DbMigrator.DefaultDirectory));

    private long Count(string sql) => (long)_db.Query(sql)!;

    [Fact]
    public void 인벤토리의_은빛_나침반은_같은_개수의_황금_나침반이_된다()
    {
        _db.Execute("INSERT INTO t_user_inventory (user_id, container, slot, item_id, count) VALUES (1, 0, 0, 100011, 5), (1, 1, 2, 100036, 3)");

        ApplyMigration();

        Count("SELECT count FROM t_user_inventory WHERE slot = 0").ShouldBe(5);
        Count("SELECT item_id FROM t_user_inventory WHERE slot = 0").ShouldBe(100037);
        Count("SELECT item_id FROM t_user_inventory WHERE slot = 2").ShouldBe(100036);
    }

    [Fact]
    public void 잠금은_황금_나침반으로_옮겨진다()
    {
        _db.Execute("INSERT INTO t_user_item_lock (user_id, item_id) VALUES (1, 100011), (1, 100037), (2, 100011)");

        ApplyMigration();

        Count("SELECT COUNT(*) FROM t_user_item_lock WHERE item_id = 100011").ShouldBe(0);
        Count("SELECT COUNT(*) FROM t_user_item_lock WHERE item_id = 100037").ShouldBe(2);
    }

    [Fact]
    public void 우편_첨부의_은빛_나침반만_황금으로_바뀐다()
    {
        _db.Execute("INSERT INTO t_user_mail (mail_id, user_id, template_tid, gold, items) VALUES (1, 1, 1, 0, '[[100011,2],[20001,40]]')");

        ApplyMigration();

        _db.Query("SELECT items FROM t_user_mail WHERE mail_id = 1").ShouldBe("[[100037,2],[20001,40]]");
    }

    [Fact]
    public void 은빛_버프의_남은_횟수는_황금_버프에_합쳐진다()
    {
        _db.Execute("INSERT INTO t_user_slot_buff (user_id, slot_index, item_tid, remaining) VALUES (1, 0, 100011, 12), (1, 0, 100037, 5), (1, 1, 100011, 7)");

        ApplyMigration();

        Count("SELECT COUNT(*) FROM t_user_slot_buff WHERE item_tid = 100011").ShouldBe(0);
        Count("SELECT remaining FROM t_user_slot_buff WHERE slot_index = 0").ShouldBe(17);
        Count("SELECT remaining FROM t_user_slot_buff WHERE slot_index = 1").ShouldBe(7);
    }

    [Fact]
    public void 은빛_자동_사용이_켜져_있으면_황금이_켜진다()
    {
        _db.Execute("INSERT INTO t_user_slot_auto_use (user_id, slot_index, item_tid) VALUES (1, 0, 100011), (1, 0, 100037), (1, 1, 100011)");

        ApplyMigration();

        Count("SELECT COUNT(*) FROM t_user_slot_auto_use WHERE item_tid = 100011").ShouldBe(0);
        Count("SELECT COUNT(*) FROM t_user_slot_auto_use WHERE item_tid = 100037").ShouldBe(2);
    }
}
