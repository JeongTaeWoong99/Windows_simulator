using Microsoft.Extensions.Configuration;

namespace WSGameServer;

// 게임 서버 설정 — appsettings.json의 Game 절. 기본값은 개발용(10050)이고, 원격(Docker 30329)은 환경 변수(Game__ListenPort)로,
// 같은 PC에서 개발 서버를 하나 더 띄울 땐 명령줄(--Game:ListenPort=10051)로 덮는다. 원격 전용 설정 파일은 두지 않는다.
public sealed class GameSettings
{
    public int ListenPort { get; set; } = 10050;

    // 개발은 이 PC(127.0.0.1)에서만 받는다 — 모든 인터페이스로 열면 빌드 경로마다 Windows 방화벽 창이 뜬다.
    // 원격(Docker)은 컨테이너 밖에서 받아야 하므로 환경 변수 Game__ListenAddress=0.0.0.0으로 덮는다.
    public string ListenAddress { get; set; } = "127.0.0.1";

    /// <summary>파일명이면 저장소의 <c>Server/Shared/</c>에서 찾고, 절대 경로면 그대로 쓴다(Docker 볼륨).</summary>
    public string DbPath { get; set; } = "game.sqlite3";

    /// <summary>치트를 쓸 수 있는 최소 admin_level. 개발 0(모든 계정) · 원격 1.</summary>
    public int CheatAdminLevel { get; set; }

    /// <summary>서버 로그 출력 하한(<see cref="ServerLog.MinLevel"/>). 개발은 패킷까지 보이는 Debug · 이름으로 쓴다("Info").</summary>
    public LogLevel LogLevel { get; set; } = LogLevel.Debug;

    public AuctionClientSettings Auction { get; set; } = new();

    /// <summary>스팀 티켓 없이 Id만으로 들어오는 개발용 로그인을 받는가(T-207). 빠지면 false — 설정을 잊은 서버가 아무 Id나 받지 않게.</summary>
    public bool AllowDevLogin { get; set; }

    public SteamSettings Steam { get; set; } = new();

    /// <summary><paramref name="directory"/>의 appsettings.json → 환경 변수 → 명령줄 순으로 덮어 읽는다.</summary>
    public static GameSettings Load(string directory, string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(directory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();

        return From(configuration);
    }

    public static GameSettings From(IConfiguration configuration)
    {
        return configuration.GetSection("Game").Get<GameSettings>() ?? new GameSettings();
    }
}
