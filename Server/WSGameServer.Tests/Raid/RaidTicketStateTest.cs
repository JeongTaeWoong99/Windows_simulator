namespace WSGameServer;

/// <summary>한국시간 자정에만 충전하고, 최대치를 넘긴 충전은 나중에 되살리지 않는다.</summary>
public class RaidTicketStateTest
{
    private static readonly DateTimeOffset BeforeMidnight = new(2026, 11, 18, 14, 59, 59, TimeSpan.Zero);

    [Fact]
    public void 첫_해금은_티켓_세_장으로_시작한다()
    {
        RaidTicketState.FirstUnlock(BeforeMidnight, 3).ShouldBe(new RaidTicketState(3, new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void 한국시간_자정이_되면_한_장_충전된다()
    {
        var state = new RaidTicketState(1, new DateOnly(2026, 11, 18));

        (state.Recharge(BeforeMidnight, 3).Count, state.Recharge(BeforeMidnight.AddSeconds(1), 3).Count)
            .ShouldBe((1, 2));
    }

    [Fact]
    public void 오프라인_충전은_세_장에서_멈추고_초과분은_보존하지_않는다()
    {
        var state = new RaidTicketState(0, new DateOnly(2026, 11, 10));
        var afterVictory = state.Recharge(BeforeMidnight, 3).ConsumeAfterVictory();

        afterVictory.Recharge(BeforeMidnight, 3).ShouldBe(new RaidTicketState(2, new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void 게임_시계가_과거로_돌아가도_충전_기준일을_되돌리지_않는다()
    {
        var state = new RaidTicketState(1, new DateOnly(2026, 11, 19));

        state.Recharge(BeforeMidnight, 3).ShouldBe(state);
    }

    [Fact]
    public void 레이드권으로_얻은_티켓은_세_장을_넘겨_쌓인다()
    {
        var state = new RaidTicketState(3, new DateOnly(2026, 11, 18));

        state.AddFromItem(2).ShouldBe(new RaidTicketState(5, new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void 세_장을_넘긴_티켓은_자정_충전에도_줄지_않는다()
    {
        // 충전은 3장까지만 채운다 — 넘긴 몫을 3장으로 깎으면 레이드권이 사라진다.
        var state = new RaidTicketState(5, new DateOnly(2026, 11, 16));

        state.Recharge(BeforeMidnight, 3).ShouldBe(new RaidTicketState(5, new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void 빈_티켓은_소모할_수_없다()
    {
        var state = new RaidTicketState(0, new DateOnly(2026, 11, 18));

        Should.Throw<InvalidOperationException>(() => state.ConsumeAfterVictory());
    }
}
