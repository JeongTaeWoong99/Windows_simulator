using GameData;
using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 관리소 트리 노드(T-241) — 인벤토리 칸 3종 · 레이드 티켓 상한 · 액티브 부스트 4종.
/// 칸이 틀리면 꽉 찬 인벤토리에 물건이 새거나 사라지고, 부스트가 틀리면 끝난 뒤에도 효과가 남거나 하루 횟수가 샌다.
/// </summary>
public class UserOfficeTraitTest
{
    private static readonly DateTime Base = TestUserBuilder.Base;

    private const int  AllRounderTid = 1001;
    private const long CharacterId   = 500;

    private const int ResourceSlotNode = 501;
    private const int CharacterSlotNode = 502;
    private const int RaidTicketNode   = 504;
    private const int SpeedBoost       = 505;
    private const int ExpBoost         = 507;
    private const int GoldBoost        = 508;

    /// <summary>붕어 — BasePrice 10.</summary>
    private const int CarpTid = 10001;

    public UserOfficeTraitTest() => GameTableFixture.EnsureLoaded();

    /// <summary>발굴 Lv1 판정당 경험치 3인 유저. 특성 표는 엑셀 그대로다.</summary>
    private static (User User, TestUserBuilder B) UserWith(params (int Tid, int Level)[] traits)
    {
        var b = new TestUserBuilder().WithExcavationDrops();
        b.Levels.Load(new[]
        {
            new IndustryLevelTableRow
            {
                IndustryLevelTID = 201, IndustryType = IndustryType.Excavation, Level = 1,
                Name = "개울", RequiredScore = 30_000, ExpPerJudge = 3,
            },
        });
        b.Growth.Load(new[]
        {
            new CharacterLevelTableRow { CharacterLevelTID = 1, RequiredExp = 0,    SpeedAddPermille = 0 },
            new CharacterLevelTableRow { CharacterLevelTID = 2, RequiredExp = 1000, SpeedAddPermille = 0 },
        });

        var user = b.Build();
        user.LoadTraits(traits.Select(t => new UserTraitRow { user_trait_tid = t.Tid, level = t.Level }).ToList());
        user.LoadCharacters(new[]
        {
            new CharacterRow { character_id = CharacterId, character_tid = AllRounderTid, level = 1, exp = 0 },
        });
        user.WorkStation.Load(new[] { new WorkStationSlot(0, IndustryType.Excavation, CharacterId, Base) });
        user.RefreshWorkStationSpeed(Base, notify: false);
        b.Channel.Sent.Clear();
        return (user, b);
    }

    private static int ExpOf(User user)
    {
        user.TryGetCharacter(CharacterId, out var character).ShouldBeTrue();
        return character.Exp;
    }

    // ─────────────────────── 칸 ───────────────────────

    [Fact]
    public void 칸_노드는_자기_탭의_칸만_늘린다()
    {
        // 기본 50 · 자원 칸 Lv2 = +10 → 60. 캐릭터 · 장비는 그대로 50.
        var (user, _) = UserWith((ResourceSlotNode, 2));

        (user.StorageCapacityOf(EStorageTab.Resource), user.StorageCapacityOf(EStorageTab.Character), user.StorageCapacityOf(EStorageTab.Equip))
            .ShouldBe((60, 50, 50));
    }

    [Fact]
    public void 캐릭터_칸_노드만큼_더_받을_수_있다()
    {
        // 캐릭터 칸 Lv1 = 55칸 — 보유 1명에 54명은 들어가고 55명은 넘친다.
        var (user, _) = UserWith((CharacterSlotNode, 1));

        (user.HasStorageFor(Array.Empty<(int, int)>(), 54, 0), user.HasStorageFor(Array.Empty<(int, int)>(), 55, 0))
            .ShouldBe((true, false));
    }

    // ─────────────────────── 레이드 티켓 ───────────────────────

    [Theory]
    [InlineData(0, 3)]
    [InlineData(7, 10)]
    public void 레이드_티켓_상한은_기본_세_장에_노드만큼_더한다(int level, int cap)
    {
        var (user, _) = level == 0 ? UserWith() : UserWith((RaidTicketNode, level));

        user.RaidTicketCap.ShouldBe(cap);
    }

    // ─────────────────────── 부스트 ───────────────────────

    [Fact]
    public void 노드가_Lv0인_부스트는_켤_수_없다()
    {
        var (user, b) = UserWith();

        user.TryActivateBoost(SpeedBoost, Base);

        b.Channel.SentOf<S_ActiveBoostResponse>().Single().Result.ShouldBe(EResultCode.ActiveBoostLocked);
    }

    [Fact]
    public void 부스트_노드가_아닌_TID는_거절한다()
    {
        var (user, b) = UserWith((ResourceSlotNode, 1));

        user.TryActivateBoost(ResourceSlotNode, Base);

        b.Channel.SentOf<S_ActiveBoostResponse>().Single().Result.ShouldBe(EResultCode.InvalidActiveBoost);
    }

    [Fact]
    public void 속도_부스트를_켜면_슬롯_속도가_오르고_한_시간_뒤_돌아온다()
    {
        // 속도 부스트 Lv1 = +20% → 기본 × 1.2
        var (user, _) = UserWith((SpeedBoost, 1));
        user.WorkStation.TryGet(0, out var slot).ShouldBeTrue();
        var before = slot.CurrentWorkSpeed;

        user.TryActivateBoost(SpeedBoost, Base);
        var boosted = slot.CurrentWorkSpeed;
        user.SettleWorkStation(Base.AddHours(1));

        (boosted, slot.CurrentWorkSpeed).ShouldBe((before * 12 / 10, before));
    }

    [Fact]
    public void 경험치_부스트는_켜진_동안의_판정에만_붙는다()
    {
        // 판정 30초 · 경험치 3. 부스트 1시간 = 판정 120회 × 3 = 360 × 1.2 = 432.
        // 끝난 뒤 150초 = 판정 5회 × 3 = 15 (부스트 없음) → 합계 447.
        var (user, _) = UserWith((ExpBoost, 1));

        user.TryActivateBoost(ExpBoost, Base);
        user.SettleWorkStation(Base.AddHours(1));
        user.SettleWorkStation(Base.AddHours(1).AddSeconds(150));

        ExpOf(user).ShouldBe(447);
    }

    [Fact]
    public void 한_번에_하나만_켜진다()
    {
        var (user, b) = UserWith((SpeedBoost, 1), (ExpBoost, 1));

        user.TryActivateBoost(SpeedBoost, Base);
        user.TryActivateBoost(ExpBoost, Base.AddMinutes(30));

        b.Channel.SentOf<S_ActiveBoostResponse>().Select(r => r.Result)
            .ShouldBe(new[] { EResultCode.Ok, EResultCode.ActiveBoostRunning });
    }

    [Fact]
    public void 하루_두_번을_네_종류가_함께_쓴다()
    {
        var (user, b) = UserWith((SpeedBoost, 1), (ExpBoost, 1), (GoldBoost, 1));

        user.TryActivateBoost(SpeedBoost, Base);
        user.TryActivateBoost(ExpBoost, Base.AddHours(2));
        user.TryActivateBoost(GoldBoost, Base.AddHours(4));

        // 사이사이 끝남 통지도 오므로 마지막 응답만 본다.
        var last = b.Channel.SentOf<S_ActiveBoostResponse>().Last();
        (last.Result, last.RemainingUses).ShouldBe((EResultCode.NotEnoughActiveBoostUse, 0));
    }

    [Fact]
    public void 골드_부스트는_즉시_판매_대금에_붙는다()
    {
        // 붕어 10골드 × 10개 = 100 · 골드 부스트 Lv1 = +10% → 110
        var (user, b) = UserWith((GoldBoost, 1));
        user.GainItem(CarpTid, 10);
        user.TryActivateBoost(GoldBoost, Base);

        ShopService.Instance.Sell(user, new List<ItemInfo> { new() { ItemId = CarpTid, Count = 10 } });

        b.Channel.SentOf<S_ItemSellResponse>().Single().GainedGold.ShouldBe(110);
    }

    [Fact]
    public void 켜진_부스트는_저장된다()
    {
        var (user, b) = UserWith((SpeedBoost, 1));

        user.TryActivateBoost(SpeedBoost, Base);

        var saved = b.DB.PostedOf<SaveActiveBoostRepository>().Single().State;
        (saved.ActiveTraitTid, saved.UsedCount, saved.ActiveUntil).ShouldBe((SpeedBoost, 1, new DateTimeOffset(Base.AddHours(1))));
    }
}
