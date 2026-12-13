namespace WSGameServer;

public readonly record struct RaidTicketState(int Count, DateOnly LastRechargeDate)
{
    public const int Capacity = 3;

    private static readonly TimeSpan KoreaStandardTimeOffset = TimeSpan.FromHours(9);

    public DateTimeOffset NextRechargeAt
        => new(LastRechargeDate.AddDays(1).ToDateTime(TimeOnly.MinValue), KoreaStandardTimeOffset);

    public static RaidTicketState FirstUnlock(DateTimeOffset now)
    {
        return new RaidTicketState(Capacity, KoreanDate(now));
    }

    public RaidTicketState Recharge(DateTimeOffset now)
    {
        DateOnly today = KoreanDate(now);
        int elapsedDays = today.DayNumber - LastRechargeDate.DayNumber;
        if (elapsedDays <= 0)
        {
            return this;
        }

        // 이미 최대치여도 오늘까지의 충전은 처리한 것으로 기록한다. 레이드권으로 넘긴 몫은 깎지 않는다.
        int recharged = Count >= Capacity ? Count : Math.Min(Capacity, Count + elapsedDays);
        return new RaidTicketState(recharged, today);
    }

    // 레이드권 사용 — 최대치를 넘겨 쌓인다 (T-217).
    public RaidTicketState AddFromItem(int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        return this with { Count = checked(Count + amount) };
    }

    public RaidTicketState ConsumeAfterVictory()
    {
        if (Count == 0)
        {
            throw new InvalidOperationException("소모할 레이드 티켓이 없습니다.");
        }

        return this with { Count = Count - 1 };
    }

    private static DateOnly KoreanDate(DateTimeOffset now)
        => DateOnly.FromDateTime(now.ToOffset(KoreaStandardTimeOffset).DateTime);
}
