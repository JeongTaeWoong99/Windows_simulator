namespace WSGameServer;

/// <summary>
/// 로그인한 유저에게 딸린 데이터(인벤토리·재화·캐릭터·작업슬롯)를 한 번에 읽어 온다.
/// 유저 조회·자동가입은 <see cref="AccountRepository"/>가 먼저 끝낸다.
///
/// <para>
/// ExecuteAsync(DB 스레드)는 <b>읽기 전용 — Row 수집까지만</b> 한다. 도메인 변환·신규 지급 판단·
/// 응답 전송은 로직 스레드(<see cref="User.OnLoginDataLoaded"/>)가 맡는다.
/// </para>
/// </summary>
public sealed class LoginRepository : IRepository
{
    // ExecuteAsync에서 채우고 Apply에서 넘기는 조회 결과 (전부 Row — 변환하지 않는다)
    private List<InventoryRow>       _inventoryRows       = new();
    private CurrencyRow?             _currency;
    private List<CharacterRow>       _characterRows       = new();
    private List<WorkStationSlotRow> _workStationSlotRows = new();
    private AccountRow?                _account;
    private List<UserUnlockRow>        _unlockRows        = new();
    private List<UserTraitRow>         _traitRows         = new();
    private List<UserBuildingRow>      _buildingRows      = new();
    private List<UserArtifactRow>      _artifactRows      = new();
    private List<UserArtifactStackRow> _artifactStackRows = new();
    private List<UserEquipRow>         _equipRows          = new();
    private List<CharacterEquipRow>    _characterEquipRows = new();
    private List<UserItemLockRow>      _itemLockRows       = new();
    private List<UserArtifactLockRow>  _artifactLockRows   = new();
    private List<SlotBuffRow>          _slotBuffRows       = new();
    private List<SlotAutoUseRow>       _slotAutoUseRows    = new();
    private RaidProfile?              _raid;
    private ActiveBoostState?         _boost;

    // DBExecutor 파티션 키 — 같은 계정의 작업은 직렬 처리
    public long Key => User.DbKey;

    public User User { get; init; }

    public LoginRepository(User user)
    {
        User = user;
    }

    // === DB 스레드에서 실행 ===
    //
    // Row 프로퍼티 = DB 컬럼명 그대로(snake_case)라 매핑 옵션 없이 1:1로 대응된다.
    // RepositoryContracts.cs 상단 주석 참조.
    public async Task ExecuteAsync(DbConnection connection)
    {
        await LegacySlotAutoUseRefund.RefundAsync(connection, User.Uid, GameClock.Instance.UtcNow);

        // 1) 자원 — 인벤토리·창고를 함께 읽고 container로 가른다(T-107).
        _inventoryRows = await connection.QueryAsync<InventoryRow>(
            "SELECT item_id, count, slot, container FROM t_user_inventory WHERE user_id = @userId",
            new { userId = User.Uid });

        // 1-1) 잠긴 자원 종류(T-159). 보유가 0개인 종류도 행이 남아 있다.
        _itemLockRows = await connection.QueryAsync<UserItemLockRow>(
            "SELECT item_id FROM t_user_item_lock WHERE user_id = @userId",
            new { userId = User.Uid });

        // 2) 재화. 한 번도 벌지 않았으면 행 자체가 없고, 그건 0으로 본다
        //    (가입 시 0짜리 행을 만들지 않는다 — 재화 컬럼이 늘 때마다 백필이 필요해진다).
        _currency = await connection.QueryFirstOrDefaultAsync<CurrencyRow>(
            "SELECT gold FROM t_user_currency WHERE user_id = @userId",
            new { userId = User.Uid });

        // 3) 캐릭터. 신규 계정은 가입 시 지급된다. 보유 캐릭터가 없는 기존 계정의 지급 판단은 로직 스레드가 한다.
        _characterRows = await connection.QueryAsync<CharacterRow>(
            @"SELECT character_id, character_tid, level, exp, slot, condense_count, is_locked, container
              FROM t_character WHERE user_id = @userId AND auction_trade_id = 0",
            new { userId = User.Uid });

        // 4) 작업슬롯. 슬롯 행에는 진행도가 없다 — 배치 설정(산업·캐릭터)뿐이다.
        //    오프라인 진행이 폐지돼 비운 동안의 누적이 없으므로 저장할 진행도 자체가 없다.
        //    기본 슬롯 개설도 로직 스레드가 한다.
        _workStationSlotRows = await connection.QueryAsync<WorkStationSlotRow>(
            @"SELECT slot_index, industry, industry_level, character_id
              FROM t_user_workstation_slot WHERE user_id = @userId",
            new { userId = User.Uid });

        // 5) 계정 레벨. 한 번도 경험치를 번 적 없으면 행이 없고, 레벨 1로 본다(재화와 같은 규약).
        _account = await connection.QueryFirstOrDefaultAsync<AccountRow>(
            "SELECT level, exp FROM t_user_account WHERE user_id = @userId",
            new { userId = User.Uid });

        // 6) 열린 해금. 열린 것만 행이 있다 — 작업슬롯의 열린 칸이 이 목록으로 정해진다.
        _unlockRows = await connection.QueryAsync<UserUnlockRow>(
            "SELECT unlock_tid FROM t_user_unlock WHERE user_id = @userId",
            new { userId = User.Uid });

        // 6-1) 건물 트리 노드(특성) 레벨과 건물 레벨. 기본 레벨보다 올린 노드 · 지은 건물만 행이 있다.
        _traitRows = await connection.QueryAsync<UserTraitRow>(
            "SELECT user_trait_tid, level FROM t_user_trait WHERE user_id = @userId",
            new { userId = User.Uid });

        _buildingRows = await connection.QueryAsync<UserBuildingRow>(
            "SELECT building_tid, level FROM t_user_building WHERE user_id = @userId",
            new { userId = User.Uid });

        // 6-2) 아티팩트 도감(장착한 번호)과 아티팩트 칸(인벤토리 장비 탭) (T-181).
        _artifactRows = await connection.QueryAsync<UserArtifactRow>(
            "SELECT artifact_tid FROM t_user_artifact WHERE user_id = @userId",
            new { userId = User.Uid });

        _artifactStackRows = await connection.QueryAsync<UserArtifactStackRow>(
            "SELECT slot, artifact_tid, count FROM t_user_artifact_stack WHERE user_id = @userId",
            new { userId = User.Uid });

        _artifactLockRows = await connection.QueryAsync<UserArtifactLockRow>(
            "SELECT artifact_tid FROM t_user_artifact_lock WHERE user_id = @userId",
            new { userId = User.Uid });

        // 7) 장비 개체와 착용 매핑. 매핑은 유저 컬럼이 없어 개체 테이블과 JOIN으로 유저를 가른다.
        // 경매에 잠긴 개체(등록 중·우편 대기)는 싣지 않는다 — 메모리에 있으면 저장이 잠긴 행을 덮는다.
        _equipRows = await connection.QueryAsync<UserEquipRow>(
            @"SELECT equip_id, equip_tid, slot_position, enchant_grade, enchant_1, enchant_2, enchant_3,
                     pending_grade, pending_1, pending_2, pending_3, is_locked, container
              FROM t_user_equip WHERE user_id = @userId AND auction_trade_id = 0",
            new { userId = User.Uid });

        _characterEquipRows = await connection.QueryAsync<CharacterEquipRow>(
            @"SELECT ce.character_id, ce.slot, ce.equip_id
              FROM t_character_equip ce
              JOIN t_user_equip ue ON ue.equip_id = ce.equip_id
              WHERE ue.user_id = @userId",
            new { userId = User.Uid });

        // 8) 작업슬롯 소모품 버프(T-195). 남은 횟수가 있는 것만 행이 있다.
        _slotBuffRows = await connection.QueryAsync<SlotBuffRow>(
            "SELECT slot_index, item_tid, remaining FROM t_user_slot_buff WHERE user_id = @userId",
            new { userId = User.Uid });

        // 9) ON인 자동 사용 설정. 재고가 0이어도 남는다.
        _slotAutoUseRows = await connection.QueryAsync<SlotAutoUseRow>(
            "SELECT slot_index, item_tid FROM t_user_slot_auto_use WHERE user_id = @userId",
            new { userId = User.Uid });
        _raid = await RaidDb.LoadAsync(connection, User.Uid);
        _boost = await ActiveBoostDb.LoadAsync(connection, User.Uid);
    }

    // === 로직 스레드에서 실행 ===
    //
    // 시각은 여기서 만든다. Apply()는 인자를 받을 수 없는 인프라 경계이고,
    // User 쪽은 시각을 전부 인자로 받도록 되어 있어 "만드는 곳"이 진입점으로 밀려난 결과다.
    public void Apply()
    {
        User.OnLoginDataLoaded(
            new PlayerLoginData(_inventoryRows, _currency, _characterRows,
                                _workStationSlotRows, _unlockRows,
                                _equipRows, _characterEquipRows, _account, _traitRows, _artifactRows, _itemLockRows, _artifactStackRows, _artifactLockRows, _buildingRows, _slotBuffRows, _slotAutoUseRows, _raid, _boost),
            GameClock.Instance.UtcNow);
    }
}
