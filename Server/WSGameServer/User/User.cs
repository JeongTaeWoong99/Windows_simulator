using MikaNetwork.Server;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// Session 접속 후 로그인하면 생성되는 게임 로직 단위 객체.
/// 참조 방향은 User -> Session 단방향이며, Session은 User를 알지 못한다.
/// 생성은 반드시 <see cref="UserManager.CreateUser"/>를 통해서만 이루어진다.
/// </summary>
public sealed partial class User
{
    /// <summary>클라이언트로 나가는 통로. 전송 계층(ISession)은 이 뒤에만 있다.</summary>
    private readonly IClientChannel _channel;

    /// <summary>DB 작업 큐. 운영에서는 <see cref="DBManager"/>, 테스트에서는 기록만 하는 가짜가 들어온다.</summary>
    private readonly IDBQueue _db;
    
    private readonly ILogicExecutor _logicExecutor;

    /// <summary>다른 유저 조회(치트 우편 수신자 · 전체 우편 전달). 생략하면 전역 <see cref="UserManager"/>다.</summary>
    private readonly IOnlineUsers _onlineUsers;

    /// <summary>게임 시계. 시간 치트가 움직이고, 시각을 인자로 받을 수 없는 경계(OnDestroy·실패 콜백)만 읽는다. 생략하면 <see cref="GameClock.Instance"/>다.</summary>
    private readonly GameClock _clock;
    private readonly GatherSpeed _gatherSpeed;
    private readonly ItemUseCatalog _itemUses;

    /// <summary>로그인 응답 직전. <see cref="UserManager"/>가 이때 접속 목록에 올린다 — User는 매니저를 모른다.</summary>
    public event Action<User>? LoggedIn;

    /// <summary>종료 정산이 끝난 뒤. <see cref="UserManager"/>가 이때 접속 목록에서 내린다.</summary>
    public event Action<User>? Left;

    /// <summary>
    /// 채취 판정에 쓸 드롭 테이블. 생략하면 전역 인스턴스를 쓴다 —
    /// <see cref="WorkStation.Settle"/>이 이미 같은 규약이라 맞춘다.
    /// </summary>
    private readonly DropTableCatalog _dropTables;

    /// <summary>산업 레벨 테이블 인덱스. 배치·적재 시 판정 비용을 여기서 가져온다. 규약은 위와 같다.</summary>
    private readonly IndustryLevelCatalog _industryLevels;

    /// <summary>캐릭터 레벨 곡선. 정산 시 경험치 가산·레벨업 판정에 쓴다. 규약은 위와 같다.</summary>
    private readonly CharacterLevelCatalog _characterLevels;

    /// <summary>응축 ★ 기준·속도 가산. 응축과 슬롯 속도 가산에 쓴다. 규약은 위와 같다.</summary>
    private readonly CharacterStarCatalog _characterStars;

    /// <summary>해금 조건·작업슬롯 칸 인덱스. 해금 판정과 로그인 시 열린 칸 구성에 쓴다. 규약은 위와 같다.</summary>
    private readonly UnlockCatalog _unlockCatalog;

    /// <summary>장비 정의 인덱스. 적재·지급·장착 검증에 쓴다. 규약은 위와 같다.</summary>
    private readonly EquipCatalog _equipCatalog;

    /// <summary>계정 레벨 곡선. 캐릭터 경험치가 들어올 때 레벨업·특성 포인트를 판정한다. 규약은 위와 같다.</summary>
    private readonly AccountLevelCatalog _accountLevels;

    /// <summary>특성 트리(노드 비용·효과). 특성 찍기와 슬롯 속도 가산에 쓴다. 규약은 위와 같다.</summary>
    private readonly UserTraitCatalog _traitCatalog;
    private readonly CommonRewardCatalog _commonRewards;

    /// <summary>채취 공통 보상(판정 1회마다 굴리는 상자). 정산에 쓴다. 규약은 위와 같다.</summary>

    private readonly MailCatalog _mailCatalog;

    /// <summary>인챈트 옵션·등급·아이템 인덱스. 적재·롤에 쓴다. 규약은 위와 같다.</summary>
    private readonly EnchantCatalog _enchantCatalog;

    public long SessionId { get; }
    public string Pid { get; }

    // DB 작업 파티션 키. 접속(SessionId)이 아니라 계정(Pid)에 붙인다 —
    // 재접속한 유저의 마지막 쓰기와 새 접속의 첫 읽기가 같은 채널에서 순서대로 돌아야 한다.
    public long DbKey { get; }

    public string NickName { get; set; }
    public DateTime LoggedInAt { get; }

    public long Uid { get; set; }
    public int AdminLevel { get; set; }
    public bool IsNewbie { get; set; }

    /// <summary>로그인 응답이 나갔는가. DB 실패 응답을 로그인 중에만 보내기 위한 표시다.</summary>
    public bool IsLoggedIn { get; private set; }
    
    private bool _created;

    // DB 작업이 실패해 세션을 끊는 중. 메모리가 DB와 갈라졌으므로 종료 정산이 그 메모리를 확정값으로 저장하면 안 된다.
    private bool _dbFailed;

    // Destroy는 여러 곳에서 들어온다(소켓 해제·유휴 스윕·중복 로그인 정리).
    // 가드가 없으면 OnDestroy가 여러 번 큐에 실려 종료 정산이 중복된다.
    private int _destroyed;
    
    public ulong Key { get; } = AllocKey64();
    public ulong GetJobId() { return Key; }
    
    public bool Create()
    {
        if (_created)
        {
            return false;
        }
        
        _created = true;
        
        Post(OnCreate);

        return true;
    }
    
    public bool Destroy()
    {
        if (Interlocked.Exchange(ref _destroyed, 1) == 1)
        {
            return false;
        }

        Post(OnDestroy);
        return true;
    }
    
    /// <summary>정리가 이미 예약됐는지. 좀비 판정처럼 "이 객체를 아직 살아 있다고 볼지"에 쓴다.</summary>
    public bool IsDestroyed => Volatile.Read(ref _destroyed) == 1;
    
    public void Post(ulong id, Action job)
    {
        _logicExecutor.Post(job);
    }

    public void Post(Action job)
    {
        Post(Key, job);
    }

    // Inventory
    private Inventory Inventory { get; }

    /// <summary>
    /// <b>시각을 인자로 받는다</b> — 이 저장소는 순수 코어(<see cref="WorkStationSlot"/>·
    /// <see cref="WorkStation"/>)가 전부 그렇게 되어 있고, 시계를 필드로 들면 같은 문제에
    /// 두 번째 관례가 생긴다. 시각을 만드는 곳은 진입점(핸들러·타이머·Repository)이다.
    /// </summary>
    internal User(
        IClientChannel    channel,
        IDBQueue          db,
        ILogicExecutor    logicExecutor,
        string            pid,
        string            nickname,
        DateTime          loggedInAt,
        DropTableCatalog? dropTables = null,
        IndustryLevelCatalog? industryLevels = null,
        CharacterLevelCatalog? characterLevels = null,
        UnlockCatalog?        unlocks = null,
        EquipCatalog?         equips = null,
        AccountLevelCatalog?  accountLevels = null,
        UserTraitCatalog?     traits = null,
        CommonRewardCatalog?  commonRewards = null,
        MailCatalog?          mails = null,
        EnchantCatalog?       enchants = null,
        AuctionService?       auction = null,
        IOnlineUsers?         onlineUsers = null,
        GameClock?            clock = null,
        CharacterStarCatalog? characterStars = null,
        GatherSpeed?          gatherSpeed = null,
        ItemUseCatalog?       itemUses = null,
        RaidCatalog?          raids = null)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(db);

        _channel    = channel;
        _db         = db;
        _logicExecutor = logicExecutor;
        _dropTables = dropTables ?? DropTableCatalog.Instance;
        _industryLevels = industryLevels ?? IndustryLevelCatalog.Instance;
        _characterLevels = characterLevels ?? CharacterLevelCatalog.Instance;
        _unlockCatalog = unlocks ?? UnlockCatalog.Instance;
        _equipCatalog = equips ?? EquipCatalog.Instance;
        _accountLevels = accountLevels ?? AccountLevelCatalog.Instance;
        _traitCatalog = traits ?? UserTraitCatalog.Instance;
        _commonRewards = commonRewards ?? CommonRewardCatalog.Instance;
        _mailCatalog = mails ?? MailCatalog.Instance;
        _enchantCatalog = enchants ?? EnchantCatalog.Instance;
        _auction = auction ?? AuctionService.Current;
        _onlineUsers = onlineUsers ?? UserManager.Instance;
        _clock = clock ?? GameClock.Instance;
        _characterStars = characterStars ?? CharacterStarCatalog.Instance;
        _gatherSpeed = gatherSpeed ?? GatherSpeed.Instance;
        _itemUses    = itemUses ?? ItemUseCatalog.Instance;
        _raids       = raids ?? RaidCatalog.Instance;
        Inventory    = new Inventory(EContainer.Inventory, () => StorageCapacityOf(EStorageTab.Resource),
                                     gridLimit: () => MaxStorageCapacityOf(EStorageTab.Resource));
        Artifacts    = new Inventory(EContainer.Inventory, () => StorageCapacityOf(EStorageTab.Equip), InventoryEquipSlots,
                                     () => MaxStorageCapacityOf(EStorageTab.Equip));

        SessionId  = channel.SessionId;
        Pid        = pid;
        DbKey      = ComputeDbKey(pid);
        NickName   = nickname;
        LoggedInAt = loggedInAt;
    }

    // FNV-1a 64비트. string.GetHashCode()는 프로세스마다 달라 로그로 채널을 추적할 수 없다.
    private static long ComputeDbKey(string pid)
    {
        const ulong offset = 14695981039346656037;
        const ulong prime  = 1099511628211;

        var hash = offset;
        foreach (var b in System.Text.Encoding.UTF8.GetBytes(pid))
        {
            hash = (hash ^ b) * prime;
        }

        return (long)hash;
    }

    // 주의: 소멸자(finalizer)는 GC가 객체를 수거할 때 비결정적으로 호출된다.
    // Destroy() 호출과 무관하며, 결정적 정리·로그는 OnDestroy에서 처리한다.
    // (여기는 GC 수거 여부 진단용으로만 남겨둠)
    ~User()
    {
        // GC 수거 여부 진단용이라 평소에는 보이지 않는 Trace로 둔다.
        ServerLog.Trace("유저", $"GC 수거 SessionId={SessionId} Pid={Pid}");
    }

    public void Login(DateTime now)
    {
        // 연결되지 않았으면 정리
        if (!_channel.IsConnected)
        {
            Destroy();
            return;
        }
        
        LoggedIn?.Invoke(this);

        IsLoggedIn = true;
        Send(new S_LoginResponse { Result = EResultCode.Ok, SessionId = SessionId });
        SendServerTime(now); // S_ServerTimeResponse — 남은 시간·진행도를 그리기 전에 서버 시각을 안다
        
        SendInventory();   // S_InventoryResponse
        SendCurrency();    // S_CurrencyResponse
        SendAccountLevel(); // S_AccountLevelResponse — 건물 레벨의 상한

        // 캐릭터를 슬롯보다 먼저 보낸다 — 슬롯이 CharacterId를 참조하므로,
        // 클라이언트가 슬롯을 그릴 때 캐릭터를 이미 알고 있어야 한다.
        SendCharacters();  // S_CharacterListResponse

        // 장비를 캐릭터 뒤·슬롯 앞에 보낸다 — EquippedCharacterId가 캐릭터를, 슬롯 속도가 장비를 전제한다.
        SendEquipList();   // S_EquipListResponse

        // 열린 해금을 슬롯보다 먼저 보낸다 — 클라가 8칸 중 어느 칸이 잠겼는지 그릴 때 이미 알고 있어야 한다.
        SendUnlockList();  // S_UnlockListResponse
        SendBuildingList(); // S_BuildingListResponse — 건물 레벨 = 트리 포인트
        SendTraitList();   // S_UserTraitListResponse — 산업 레벨이 열렸는지도 여기서 정해진다
        SendArtifactList();      // S_ArtifactListResponse — 아티팩트 도감(장착한 번호)
        SendArtifactInventory(); // S_ArtifactInventoryResponse — 아티팩트 칸(인벤토리 장비 탭)
        SendBoostState(EResultCode.Ok, now); // S_ActiveBoostResponse — 관리소 부스트(T-240)

        // 오프라인 진행이 없으므로 로그인 시점에 정산할 구간이 없다.
        // 슬롯은 로그인 흐름에서 이미 "지금부터" 시작하도록 만들어져 있다.
        SendWorkStationSlots(); // S_WorkStationSlotsResponse

        // 우편함은 DB가 정리·전체 우편 복사까지 끝낸 뒤 S_MailListResponse로 늦게 내려간다.
        LoadMailbox(now);

        // 판매 중 건수를 읽는다. 끝나기 전의 경매 등록은 AuctionUnavailable로 거절된다.
        LoadAuctionState();
    }

    public void OnCreate()
    {
        ServerLog.Info("유저", $"생성 SessionId={SessionId} Pid={Pid}");
        
        PostDBTask(new AccountRepository(this));
    }

    /// <summary>
    /// 접속 종료 정리. <b>시각을 받는 이쪽이 본체고 <see cref="OnDestroy"/>는 배선만 한다</b> —
    /// base 시그니처가 고정이라 인자를 뚫을 수 없어 한 겹을 가른 것이다.
    ///
    /// <para>
    /// 마지막 정산을 한다. 접속 중 완성된 판정은 정당하게 번 것이므로 끊겼다고 버리지 않는다.
    /// 세션이 이미 닫혔으므로 푸시는 하지 않고(notify: false) 지급·저장만 한다.
    /// 판정에 못 미친 조각은 여기서 함께 사라진다 — 진행도는 세션과 수명을 같이한다.
    /// </para>
    /// </summary>
    public void Disconnect(DateTime now)
    {
        try
        {
            if (!_dbFailed)
            {
                SettleWorkStation(now, notify: false);
            }
        }
        catch (Exception e)
        {
            // 정산이 실패해도 세션 정리는 반드시 진행해야 한다(User가 남으면 누수다).
            ServerLog.Error("채취", $"종료 정산 실패 SessionId={SessionId}", e);
        }

        Left?.Invoke(this);
    }

    public void OnDestroy()
    {
        // 끊김 시 결정적으로 호출됨(로직 스레드). 소멸자가 아니라 여기가 정리 지점이다.
        ServerLog.Info("유저", $"소멸 SessionId={SessionId} Pid={Pid}");

        Disconnect(_clock.UtcNow);
    }

    public void Initialize(long userId, string nickName, int adminLevel, bool isNewbie)
    {
        Uid = userId;
        NickName = nickName;
        AdminLevel = adminLevel;
        IsNewbie = isNewbie;

        PostDBTask<LoginRepository>(new (this));
    }

    public void Send<T>(T packet) where T : IPacket => _channel.Send(packet);

    /// <summary>게임 시계 기준 "지금"을 알린다(로그인 직후·시간 치트 직후).</summary>
    public void SendServerTime(DateTime now)
    {
        Send(new S_ServerTimeResponse { ServerNowUnixMs = new DateTimeOffset(now, TimeSpan.Zero).ToUnixTimeMilliseconds() });
    }

    /// <summary>
    /// 클라이언트와의 통로를 닫는다. <see cref="Destroy"/>는 게임 상태만 정리하므로
    /// 소켓까지 끊으려면 이쪽을 함께 부른다(중복 로그인으로 밀려나는 세션).
    /// </summary>
    public void CloseChannel() => _channel.Disconnect();

    public void PostDBTask<TRepository>(TRepository repository) where TRepository : IRepository
    {
        _db.Post(repository);
    }

    // DB 작업 실패(로직 스레드). 로그인 중이면 응답부터 보낸다 — 클라가 무한 대기하지 않게.
    // 그 뒤 세션을 끊는다. 메모리를 버리고 재접속 때 DB를 다시 읽는 편이 갈라진 채 두는 것보다 낫다.
    public void OnDbFailed(string repositoryName, Exception e)
    {
        ServerLog.Error("DB", $"{repositoryName} 실패 — 세션을 끊는다. Uid={Uid} Pid={Pid} sid={SessionId}", e);
        _dbFailed = true;

        if (!IsLoggedIn)
        {
            Send(new S_LoginResponse { Result = EResultCode.DbError, SessionId = SessionId });
        }

        Destroy();
        CloseChannel();
    }
}
