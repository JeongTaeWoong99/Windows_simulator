using GameData;
using MikaProtocol;

// 레이드 화면들이 함께 쓰는 문구 — 공격 속도 이름 · 능력치 한 줄 · 초. 문구는 'Loc_UI.xlsx'의 'UI.Raid.*'.
public static class RaidText
{
    // 공격 주기(ms)가 이보다 짧으면 그 이름이다 — 시작 캐릭터 1.6초가 '보통'.
    private const int VeryFastBelow = 1300;
    private const int FastBelow     = 1500;
    private const int NormalBelow   = 1700;
    private const int SlowBelow     = 1900;

    // 공격 주기를 말로 — '빠름'. 편성은 서로 견주는 일이라 숫자보다 말이 빨리 읽힌다.
    public static string SpeedName(int attackIntervalMs)
    {
        string key = attackIntervalMs < VeryFastBelow ? "VeryFast"
                   : attackIntervalMs < FastBelow     ? "Fast"
                   : attackIntervalMs < NormalBelow   ? "Normal"
                   : attackIntervalMs < SlowBelow     ? "Slow"
                   : "VerySlow";

        return Lang.Get($"UI.Raid.Speed.{key}");
    }

    // '3.2초'
    public static string Seconds(int ms) => Lang.Format("UI.Raid.Seconds", $"{ms / 1000f:0.0}");

    // '공격력 10 · 체력 100 · 보통'
    public static string StatLine(in RaidStat stat)
        => $"{AttackAndHealth(stat.Attack, stat.Health)} · {SpeedName(stat.AttackIntervalMs)}";

    // '공격력 10 · 체력 100'
    public static string AttackAndHealth(int attack, int health)
        => $"{Lang.Get("UI.Raid.Attack")} {attack:N0} · {Lang.Get("UI.Raid.Health")} {health:N0}";

    // '공격력 20 · 체력 200 · 초당 피해 약 12.5' — 편성 전체의 합
    public static string PartySummary(int attack, int health, float damagePerSecond)
        => $"{AttackAndHealth(attack, health)} · {Lang.Format("UI.Raid.Dps", $"{damagePerSecond:0.0}")}";

    // 보스 초상 칸 — 그림이 없으면 이름 첫 글자('ItemIconView'가 글자로 그린다)
    public static ItemIconContent BossIcon(int bossTid)
    {
        string           name   = RaidModel.BossName(bossTid);
        CharacterVisual? visual = VisualCatalog.RaidBossOf(bossTid);

        return new ItemIconContent(GlobalRarity.None, name.Length > 0 ? name.Substring(0, 1) : "?", "", null, visual != null ? visual.Portrait : null);
    }
}
