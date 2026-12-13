namespace WSGameServer;

/// <summary>레이드 테스트가 함께 쓰는 준비 — 레이드는 숙소 Lv1 이상이어야 열린다(T-222).</summary>
public static class RaidTestUsers
{
    public const int Lodge = 4;

    // 숙소 Lv1 비용 = 골드 200 · 자원 없음(BuildingLevelTable). 낸 골드만큼 먼저 채워 잔액은 그대로 둔다.
    public static void BuildLodge(User user)
    {
        user.GainGold(200);
        user.TryUpgradeBuilding(Lodge);
    }
}
