namespace WSGameServer;

/// <summary>보스 상자 1개 = 골드 + 보스 전용 재료(확정) + 등급별 아티팩트 중 최대 1개(T-225).</summary>
public sealed class RaidBoxReward
{
    public const int RollCount = 1_000;
    public const int MaxArtifactChancePermille = 10;

    private readonly int _gold;
    private readonly int _materialTid;
    private readonly int _materialCount;
    private readonly int[] _artifactTids;
    private readonly int[] _artifactChancesPermille;

    public RaidBoxReward(int gold, int materialTid, int materialCount, int[] artifactTids, int[] artifactChancesPermille)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(gold);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(materialTid);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(materialCount);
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

        _gold = gold;
        _materialTid = materialTid;
        _materialCount = materialCount;
        _artifactTids = artifactTids;
        _artifactChancesPermille = artifactChancesPermille;
    }

    // 한 번 굴린 값이 앞에서부터 쌓은 ‰ 구간 안에 들면 그 아티팩트다.
    public (int Gold, int MaterialTid, int MaterialCount, int? ArtifactTid) Open(int roll)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(roll);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(roll, RollCount);

        var upper = 0;
        for (var i = 0; i < _artifactTids.Length; i++)
        {
            upper += _artifactChancesPermille[i];
            if (roll < upper)
            {
                return (_gold, _materialTid, _materialCount, _artifactTids[i]);
            }
        }

        return (_gold, _materialTid, _materialCount, null);
    }
}
