using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 관리소 액티브 부스트 상태(T-241). 4종이 하루 횟수를 함께 쓰고 한 번에 하나만 켜진다.
/// 횟수는 켠 날(한국시간)로 센다 — 자정을 넘겨 켜져 있어도 다음 날 횟수를 쓰지 않는다.
/// </summary>
/// <param name="UsedCount">그 날 쓴 횟수.</param>
/// <param name="UsedDate">마지막으로 켠 날(한국시간).</param>
/// <param name="ActiveTraitTid">마지막으로 켠 부스트 노드. 0이면 켠 적 없음.</param>
/// <param name="ActiveUntil">마지막 부스트가 끝나는 시각.</param>
public readonly record struct ActiveBoostState(int UsedCount, DateOnly UsedDate, int ActiveTraitTid, DateTimeOffset ActiveUntil)
{
    private static readonly TimeSpan KoreaStandardTimeOffset = TimeSpan.FromHours(9);

    public static ActiveBoostState None => new(0, DateOnly.MinValue, 0, DateTimeOffset.MinValue);

    /// <summary>지금 켜져 있는 부스트 노드. 없거나 끝났으면 0.</summary>
    public int ActiveTid(DateTimeOffset now) => ActiveTraitTid != 0 && now < ActiveUntil ? ActiveTraitTid : 0;

    public int RemainingUses(DateTimeOffset now, int dailyUses)
        => KoreanDate(now) == UsedDate ? Math.Max(0, dailyUses - UsedCount) : dailyUses;

    /// <summary>지금 켤 수 있는가. 켜져 있는 것이 먼저다 — 횟수가 남아도 겹쳐 켜지 않는다.</summary>
    public EResultCode CanActivate(DateTimeOffset now, int dailyUses)
    {
        if (ActiveTid(now) != 0)
        {
            return EResultCode.ActiveBoostRunning;
        }

        return RemainingUses(now, dailyUses) > 0 ? EResultCode.Ok : EResultCode.NotEnoughActiveBoostUse;
    }

    /// <summary>켠다. 조건은 <see cref="CanActivate"/>가 본다 — 여기서는 기록만 한다.</summary>
    public ActiveBoostState Activate(int traitTid, DateTimeOffset now, TimeSpan duration)
    {
        var today = KoreanDate(now);
        var used  = today == UsedDate ? UsedCount + 1 : 1;
        return new ActiveBoostState(used, today, traitTid, now + duration);
    }

    /// <summary>다음 횟수 리셋 — 한국시간 다음 자정.</summary>
    public static DateTimeOffset NextResetAt(DateTimeOffset now)
        => new DateTimeOffset(KoreanDate(now).AddDays(1).ToDateTime(TimeOnly.MinValue), KoreaStandardTimeOffset).ToUniversalTime();

    private static DateOnly KoreanDate(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(KoreaStandardTimeOffset).DateTime);
}
