using System.Net;
using GameData;
using MikaNetwork;
using MikaNetwork.Server;
using MikaProtocol;

namespace WSGameServer;

public class GameServer : IDisposable
{
    private readonly GameSettings _settings;

    private readonly LogicExecutor _logicExecutor;
    private readonly NetworkManager _networkManager;
    private readonly GatheringScheduler _gatheringScheduler;
    private readonly SessionWatchdog _sessionWatchdog;
    private readonly DBManager _dbManager;

    // 경매장 연결. 경매장이 꺼져 있어도 게임은 돈다 — 경매 요청만 AuctionUnavailable로 돌아가고 릴레이가 재시도한다.
    private GrpcAuctionClient? _auctionClient;
    private readonly CancellationTokenSource _auctionStop = new();

    // 스팀 Web API 호출용. 하나를 계속 쓴다 — 요청마다 만들면 소켓이 고갈된다.
    private readonly HttpClient _steamHttp = new();
    private bool _dbOpened;

    // 매니저, Executor 등 전역 싱글톤은 한번 생성하고 이후는 생성자 주입
    public GameServer(GameSettings settings)
    {
        _settings = settings;
        _logicExecutor = new LogicExecutor();
        _sessionWatchdog = new SessionWatchdog(_logicExecutor);
        _networkManager = new NetworkManager(IPAddress.Parse(settings.ListenAddress), settings.ListenPort, _logicExecutor, _sessionWatchdog);
        _gatheringScheduler = new GatheringScheduler(_logicExecutor);
        _dbManager = new DBManager(_logicExecutor);
    }

    public void Initialize()
    {
        UserManager.Instance.Initialize(_dbManager, _logicExecutor);
    }

    public async Task Run()
    {
        await Task.Run(() =>
        {
            // Dapper 컬럼 매핑 옵션은 쓰지 않는다 — Row 프로퍼티가 DB 컬럼명(snake_case)과 1:1이다.
            GameTable.LoadAll(name => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", name)));
            ConstantsCheck.EnsureAll();   // 공용 상수가 데이터에 다 있는지 — 없으면 여기서 기동이 멈춘다

            // 드롭 테이블·가챠 풀 추첨기와 산업 레벨 인덱스를 미리 만들어 둔다. 반드시 GameTable.LoadAll 뒤에 온다.
            DropTableCatalog.Instance.LoadAll();
            GachaPoolCatalog.Instance.LoadAll();
            IndustryLevelCatalog.Instance.LoadAll();
            CharacterLevelCatalog.Instance.LoadAll();
            CharacterStarCatalog.Instance.LoadAll();
            RaidCatalog.Instance.LoadAll();
            UnlockCatalog.Instance.LoadAll();   // 데이터 오류(선행 순환·1:1 위반)면 여기서 기동이 멈춘다
            EquipCatalog.Instance.LoadAll();
            EnchantCatalog.Instance.LoadAll();
            AccountLevelCatalog.Instance.LoadAll();
            UserTraitCatalog.Instance.LoadAll();
            CommonRewardCatalog.Instance.LoadAll();
            MailCatalog.Instance.LoadAll();   // ItemTIDs·ItemCounts 개수가 다르면 여기서 기동이 멈춘다
            ItemUseCatalog.Instance.LoadAll();   // 효과 없는 행·슬롯 수 0인 슬롯 효과면 여기서 기동이 멈춘다

            // 실행기 예외 훅. Lib은 로그 정책이 없다 — 여기서 채우지 않으면 예외가 조용히 사라진다.
            DBExecutor.JobFailed    = e => ServerLog.Error("DB", "DB 작업 예외", e);
            LogicExecutor.JobFailed = e => ServerLog.Error("로직", "로직 작업 예외", e);

            DBExecutor.Instance.Start(8);
            _logicExecutor.Start();

            User.CheatAdminLevel = _settings.CheatAdminLevel;
            ServerLog.Info("설정", $"주소 {_settings.ListenAddress}:{_settings.ListenPort} · DB {_settings.DbPath} · 경매장 {_settings.Auction.Address} · 치트 레벨 {_settings.CheatAdminLevel} · 로그 {_settings.LogLevel}");

            ConfigureLogin();

            // 스키마를 서버 판까지 올린 뒤에 연다 — 판이 더 높은 DB(더 새 서버가 쓰던 것)면 여기서 기동이 멈춘다.
            // 파일이 없으면(원격 첫 기동) 빈 DB를 만들고 마이그레이션이 스키마를 채운다.
            var dbPath = DBManager.ResolveDbPath(_settings.DbPath);
            DbMigrator.MigrateFile(dbPath, DbMigrator.DefaultDirectory);

            // 테스트는 팩토리 오버로드로 :memory:를 넣는다.
            _dbManager.Initialize(dbPath);
            _dbOpened = true;
            _networkManager.Initialize();

            // 접속 중인 플레이어의 채취를 주기적으로 정산해 밀어 준다(서버 권위).
            _gatheringScheduler.Start();

            StartAuction();
        });

    }
    
    
    // 로그인 관문(T-207) — 스팀 티켓은 스팀 Web API로 확인하고, 개발용 Id는 AllowDevLogin일 때만 받는다.
    private void ConfigureLogin()
    {
        var steam = _settings.Steam;
        var gate = new LoginGate(
            new SteamWebApi(_steamHttp, steam),
            _settings.AllowDevLogin,
            post: _logicExecutor.Post,
            createUser: UserManager.Instance.CreateUser,
            reject: RejectLogin);
        LoginGate.Configure(gate);

        // 키는 로그에 찍지 않는다 — 있는지만 남긴다.
        var keyState = string.IsNullOrEmpty(steam.WebApiKey) ? "키 없음(스팀 로그인 불가)" : "키 있음";
        ServerLog.Info("설정", $"스팀 AppID {steam.AppId} · {keyState} · identity {steam.Identity} · 개발용 로그인 {(_settings.AllowDevLogin ? "켬" : "끔")}");
    }

    // 응답부터 보낸다 — 조용히 두면 클라는 영원히 기다린다. 밴만 끊고, 나머지는 새 티켓으로 다시 시도할 수 있게 둔다.
    private static void RejectLogin(ISession session, EResultCode code)
    {
        session.SendPacket(new S_LoginResponse { Result = code, SessionId = session.SessionId });
        if (code == EResultCode.Banned)
        {
            session.Disconnect();
        }
    }

    private void StartAuction()
    {
        var settings = _settings.Auction;
        _auctionClient = new GrpcAuctionClient(settings);

        var relay = new AuctionRelay(_auctionClient, _dbManager, _logicExecutor,
                                     uid => UserManager.Instance.TryGetUserByUid(uid, out var user) ? user : null);
        AuctionService.Configure(new AuctionService(_auctionClient, _logicExecutor) { KickRelay = relay.Kick });

        _ = Task.Run(() => relay.RunAsync(GameClock.Instance, _auctionStop.Token));
        ServerLog.Info("경매", $"경매장 {settings.Address} — 릴레이 시작");
    }

    public void Dispose()
    {
        _auctionStop.Cancel();
        _auctionClient?.Dispose();
        _steamHttp.Dispose();

        // 기동 도중 실패했으면 DB를 연 적이 없다
        if (!_dbOpened)
        {
            return;
        }

        // 실패해도 데이터는 -wal에 남아 다음 기동이 합친다 — 종료를 막지 않는다.
        try
        {
            _dbManager.Checkpoint();
        }
        catch (Exception e)
        {
            ServerLog.Warn("DB", $"종료 체크포인트 실패 — -wal이 남는다: {e.Message}");
        }
    }
}
