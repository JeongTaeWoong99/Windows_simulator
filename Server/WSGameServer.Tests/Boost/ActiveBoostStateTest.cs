using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 관리소 액티브 부스트(T-241) — 4종이 하루 2회를 함께 쓰고, 한 번에 하나만 켜진다. 횟수는 한국시간 00시에 돌아온다.
/// 틀리면 하루 횟수가 새거나(같은 날 3회) 부스트가 겹쳐 효과가 두 배가 된다.
/// </summary>
public class ActiveBoostStateTest
{
    // UTC 14:59:59 = 한국시간 23:59:59
    private static readonly DateTimeOffset BeforeMidnight = new(2026, 12, 15, 14, 59, 59, TimeSpan.Zero);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private const int DailyUses = 2;

    [Fact]
    public void 처음에는_하루_횟수가_모두_남아_있다()
    {
        ActiveBoostState.None.RemainingUses(BeforeMidnight, DailyUses).ShouldBe(2);
    }

    [Fact]
    public void 켜면_한_시간_동안_그_부스트만_켜져_있다()
    {
        var state = ActiveBoostState.None.Activate(505, BeforeMidnight, Hour);

        (state.ActiveTid(BeforeMidnight.AddMinutes(59)), state.ActiveTid(BeforeMidnight.AddHours(1)))
            .ShouldBe((505, 0));
    }

    [Fact]
    public void 켜져_있는_동안에는_다른_부스트를_켤_수_없다()
    {
        var state = ActiveBoostState.None.Activate(505, BeforeMidnight.AddHours(-2), Hour);

        state.CanActivate(BeforeMidnight.AddHours(-1).AddSeconds(-1), DailyUses).ShouldBe(EResultCode.ActiveBoostRunning);
    }

    [Fact]
    public void 같은_날_두_번_쓰면_더_켤_수_없다()
    {
        var start = BeforeMidnight.AddHours(-5);
        var state = ActiveBoostState.None.Activate(505, start, Hour).Activate(506, start.AddHours(2), Hour);

        state.CanActivate(start.AddHours(4), DailyUses).ShouldBe(EResultCode.NotEnoughActiveBoostUse);
    }

    [Fact]
    public void 한국시간_자정이_지나면_횟수가_돌아온다()
    {
        var start = BeforeMidnight.AddHours(-5);
        var state = ActiveBoostState.None.Activate(505, start, Hour).Activate(506, start.AddHours(2), Hour);

        (state.RemainingUses(BeforeMidnight, DailyUses), state.RemainingUses(BeforeMidnight.AddSeconds(1), DailyUses))
            .ShouldBe((0, 2));
    }

    [Fact]
    public void 자정을_넘겨_켜져_있던_부스트는_전날_횟수로_센다()
    {
        // 23:30에 켜서 00:30에 끝난다 — 다음 날은 두 번 다 남는다.
        var state = ActiveBoostState.None.Activate(505, BeforeMidnight.AddMinutes(-30), Hour);

        state.RemainingUses(BeforeMidnight.AddMinutes(31), DailyUses).ShouldBe(2);
    }

    [Fact]
    public void 다음_리셋은_한국시간_다음_자정이다()
    {
        ActiveBoostState.NextResetAt(BeforeMidnight).ShouldBe(new DateTimeOffset(2026, 12, 15, 15, 0, 0, TimeSpan.Zero));
    }
}
