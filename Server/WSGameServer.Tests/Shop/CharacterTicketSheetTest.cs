using GameData;

namespace WSGameServer;

/// <summary>
/// 실제 캐릭터 뽑기권 시트 검증(#78). 뽑기권은 <b>최고 등급이 고정</b>되고, <b>골드 상점에서 팔지 않는다</b>(1122 회의 · T-244).
/// 깨지면: 엑셀에서 뽑기권 풀에 등급을 넘는 캐릭터가 들어갔거나, 상점에 뽑기권·상자 행이 다시 들어간 것이다.
/// </summary>
public class CharacterTicketSheetTest
{
    public CharacterTicketSheetTest() => GameTableFixture.EnsureLoaded();

    /// <summary>캐릭터 뽑기권 A~D. 더는 팔지 않지만 가진 사람은 열 수 있다.</summary>
    internal static readonly int[] TicketTids = { 100071, 100072, 100073, 100074 };

    private static List<(ItemTableRow Item, List<GachaCharacterTableRow> Pool)> Tickets()
        => TicketTids
            .Select(tid => GameTable.ItemTable[tid])
            .Select(item => (item, GameTable.GachaCharacterTable.All.Where(r => r.GachaId == item.OpenGachaId).ToList()))
            .ToList();

    [Fact]
    public void 상점은_뽑기권과_상자를_팔지_않는다()
    {
        // 1122 회의(#149) — 상자와 뽑기권은 골드로 판매하지 않는다. 여는 아이템이 상점에 있으면 막힌 길이 다시 열린다.
        foreach (var shop in GameTable.ShopTable.All)
        {
            GameTable.ItemTable[shop.ItemTID].OpenGachaId.ShouldBe(0, $"상점 {shop.ShopTID}");
        }
    }

    [Fact]
    public void 뽑기권은_네_장이고_최고_등급이_희귀_영웅_전설_신화다()
    {
        Tickets().Select(t => t.Item.GlobalRarity)
            .ShouldBe(new[] { GlobalRarity.Rare, GlobalRarity.Epic, GlobalRarity.Legendary, GlobalRarity.Mythic });
    }

    [Fact]
    public void 뽑기권_풀은_뽑기권_등급을_넘는_캐릭터를_담지_않고_그_등급은_담는다()
    {
        foreach (var (item, pool) in Tickets())
        {
            var rarities = pool.Select(r => GameTable.CharacterTable[r.CharacterTID].GlobalRarity).ToList();
            rarities.Max().ShouldBe(item.GlobalRarity, $"뽑기권 {item.ItemTID}");
        }
    }

    [Fact]
    public void 뽑기권_풀은_상자_전용이라_골드로_직접_뽑을_수_없다()
    {
        foreach (var (item, _) in Tickets())
        {
            GameTable.GachaInfoTable[item.OpenGachaId].CostCurrency.ShouldBe(CurrencyType.None);
        }
    }

    [Fact]
    public void 캐릭터를_주는_풀은_전부_골드로_직접_뽑을_수_없다()
    {
        // 캐릭터는 상점 뽑기권으로만 얻는다(T-184) — 골드 직접 풀이 남으면 뽑기권 가격이 우회된다.
        foreach (var gachaId in GameTable.GachaCharacterTable.All.Select(r => r.GachaId).Distinct())
        {
            GameTable.GachaInfoTable[gachaId].CostCurrency.ShouldBe(CurrencyType.None, $"캐릭터 풀 {gachaId}");
        }
    }
}
