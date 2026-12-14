namespace WSGameServer;

public readonly record struct RaidTicketState(int Count, DateOnly LastRechargeDate)
{
    // 매일 충전 상한은 유저마다 다르다 — 기본 + 관리소 노드(T-240). 부르는 쪽이 넘긴다.
    private static readonly TimeSpan KoreaStandardTimeOffset = TimeSpan.FromHours(9);

    public DateTimeOffset NextRechargeAt
        => new(LastRechargeDate.AddDays(1).ToDateTime(TimeOnly.MinValue), KoreaStandardTimeOffset);

    public static RaidTicketState FirstUnlock(DateTimeOffset now, int capacity)
    {
        return new RaidTicketState(capacity, KoreanDate(now));
    }

    public RaidTicketState Recharge(DateTimeOffset now, int capacity)
    {
        DateOnly today = KoreanDate(now);
        int elapsedDays = today.DayNumber - LastRechargeDate.DayNumber;
        if (elapsedDays <= 0)
        {
            return this;
        }

        // 이미 최대치여도 오늘까지의 충전은 처리한 것으로 기록한다. 레이드권으로 넘긴 몫은 깎지 않는다.
        int recharged = Count >= capacity ? Count : Math.Min(capacity, Count + elapsedDays);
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
