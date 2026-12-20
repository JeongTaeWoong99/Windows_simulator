namespace WSGameServer;

/// <summary>보스 상자 1개 = 골드 + 보스 전용 재료(확정 · 수량은 가중치로 굴림 · T-253) + 등급별 아티팩트 중 최대 1개(T-225) + 추가 아이템 1개(따로 굴림 · T-252).</summary>
public sealed class RaidBoxReward
{
    public const int RollCount = 1_000;
    public const int MaxArtifactChancePermille = 10;

    private readonly int _gold;
    private readonly int _materialTid;
    private readonly int[] _materialCounts;
    private readonly int[] _materialCountWeights;
    private readonly int[] _artifactTids;
    private readonly int[] _artifactChancesPermille;
    private readonly int _bonusItemTid;
    private readonly int _bonusItemChancePermille;

    public RaidBoxReward(int gold, int materialTid, int[] materialCounts, int[] materialCountWeights, int[] artifactTids, int[] artifactChancesPermille,
                         int bonusItemTid = 0, int bonusItemChancePermille = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(gold);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(materialTid);
        if (materialCounts.Length == 0 || materialCounts.Length != materialCountWeights.Length)
        {
            throw new ArgumentException("재료 수량과 가중치의 개수가 다릅니다.", nameof(materialCountWeights));
        }

        foreach (var count in materialCounts)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count, nameof(materialCounts));
        }

        foreach (var weight in materialCountWeights)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(weight, nameof(materialCountWeights));
        }

        if (materialCountWeights.Sum() != RollCount)
        {
            throw new ArgumentException("재료 수량 가중치의 합은 1000이어야 합니다.", nameof(materialCountWeights));
        }

        if (artifactTids.Length != artifactChancesPermille.Length)
        {
            throw new ArgumentException("아티팩트와 확률의 개수가 다릅니다.", nameof(artifactChancesPermille));
        }

        foreach (var tid in artifactTids)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tid, nameof(artifactTids));
        }

        foreach (var chance in artifactChancesPermille)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(chance, nameof(artifactChancesPermille));
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(artifactChancesPermille.Sum(), MaxArtifactChancePermille,
                                                       nameof(artifactChancesPermille));
        ArgumentOutOfRangeException.ThrowIfNegative(bonusItemChancePermille);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bonusItemChancePermille, RollCount);
        if (bonusItemChancePermille > 0 && bonusItemTid <= 0)
        {
            throw new ArgumentException("추가 아이템 확률이 있는데 아이템이 없습니다.", nameof(bonusItemTid));
        }

        _gold = gold;
        _materialTid = materialTid;
        _materialCounts = materialCounts;
        _materialCountWeights = materialCountWeights;
        _artifactTids = artifactTids;
        _artifactChancesPermille = artifactChancesPermille;
        _bonusItemTid = bonusItemTid;
        _bonusItemChancePermille = bonusItemChancePermille;
    }

    // 아티팩트: 한 번 굴린 값이 앞에서부터 쌓은 ‰ 구간 안에 들면 그 아티팩트다. 추가 아이템·재료 수량은 따로 굴린다.
    public (int Gold, int MaterialTid, int MaterialCount, int? ArtifactTid, int? BonusItemTid) Open(int roll, int bonusRoll, int materialRoll)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(roll);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(roll, RollCount);
        ArgumentOutOfRangeException.ThrowIfNegative(bonusRoll);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bonusRoll, RollCount);

        var materialCount = PickMaterialCount(materialRoll);
        int? bonusItemTid = bonusRoll < _bonusItemChancePermille ? _bonusItemTid : null;

        var upper = 0;
        for (var i = 0; i < _artifactTids.Length; i++)
        {
            upper += _artifactChancesPermille[i];
            if (roll < upper)
            {
                return (_gold, _materialTid, materialCount, _artifactTids[i], bonusItemTid);
            }
        }

        return (_gold, _materialTid, materialCount, null, bonusItemTid);
    }

    private int PickMaterialCount(int materialRoll)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(materialRoll);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(materialRoll, RollCount);

        var upper = 0;
        for (var i = 0; i < _materialCounts.Length; i++)
        {
            upper += _materialCountWeights[i];
            if (materialRoll < upper)
            {
                return _materialCounts[i];
            }
        }

        return _materialCounts[^1];
    }
}
