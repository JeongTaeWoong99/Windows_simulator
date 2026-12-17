using MikaProtocol;

namespace WSGameServer;

/// <summary>
/// 칸이 줄었을 때(관리소 칸 노드 초기화 — T-241). 넘친 칸의 묶음은 지우거나 옮기지 않고 제자리에 두며,
/// 빈 칸이 생길 때까지 새 묶음을 받지 않는다. 틀리면 망각의 묘약 한 번에 물건이 사라지거나 칸이 끝없이 늘어난다.
/// </summary>
public class InventoryShrinkTest
{
    private const int MaxStack = 9999;

    // 칸 2개 · 노드를 다 찍으면 4칸인 인벤토리에 칸 3번까지 묶음이 있다.
    private static (Inventory Inventory, List<ItemChangeInfo> Moved) Shrunk()
    {
        var inventory = new Inventory(EContainer.Inventory, () => 2, gridLimit: () => 4);
        var moved = inventory.Load(new[] { new Item(1, 5, 0), new Item(2, 5, 1), new Item(3, 5, 3) });
        return (inventory, moved);
    }

    [Fact]
    public void 넘친_칸의_묶음은_로그인에서_옮기지_않는다()
    {
        var (inventory, moved) = Shrunk();

        (moved.Count, inventory.TryGetAt(3, out _)).ShouldBe((0, true));
    }

    [Fact]
    public void 칸이_넘쳐_있으면_새_묶음을_받지_않는다()
    {
        var (inventory, _) = Shrunk();

        inventory.AddItem(4, 1, MaxStack, out var added);

        added.ShouldBe(0);
    }

    [Fact]
    public void 이미_있는_묶음에는_계속_쌓인다()
    {
        var (inventory, _) = Shrunk();

        inventory.AddItem(3, 10, MaxStack, out var added);

        (added, inventory.GetCount(3)).ShouldBe((10, 15));
    }

    [Fact]
    public void 보존_한계_밖의_칸은_로그인에서_첫_빈_칸으로_옮긴다()
    {
        var inventory = new Inventory(EContainer.Inventory, () => 2, gridLimit: () => 4);

        inventory.Load(new[] { new Item(1, 5, 9) });

        inventory.TryGetAt(0, out _).ShouldBeTrue();
    }
}
