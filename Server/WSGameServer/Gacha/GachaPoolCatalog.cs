using GameData;
using MikaUtils;

namespace WSGameServer;

// 가챠 풀 항목 하나. RewardType이 RewardTID의 의미를 정한다(종류는 값이 아니라 출처가 정한다).
// 등급은 여기 두지 않는다 — 원본은 각 정의 테이블 하나 → Server/docs/데이터-카탈로그.md 3장
// MaxCount가 Count보다 크면 지급 수량은 Count~MaxCount에서 무작위다(골드 구간). 0이면 Count 고정.
public readonly record struct GachaEntry(
    int              GachaId,
    GachaRewardType  RewardType,
    int              RewardTID,
    int              Count,
    int              Weight,
    int              MaxCount = 0);

// 가챠 풀 보관소. GachaId별 추첨기. 원본은 Gacha.xlsx의 아이템·캐릭터·장비·골드·아티팩트 시트이며 같은 GachaId면 한 풀에 섞인다.
// GameTable.LoadAll 다음에 LoadAll 한 번, 이후 조회만(불변) → Server/docs/데이터-카탈로그.md
public sealed class GachaPoolCatalog : Singleton<GachaPoolCatalog>
{
    private Dictionary<int, WeightedPicker<GachaEntry>> _byPool = new();

    /// <summary>등록된 풀 수.</summary>
    public int Count => _byPool.Count;

    /// <summary>엑셀의 아이템·캐릭터·장비 시트 전 행을 풀별 추첨기로 만든다. GameTable.LoadAll 이후에 부른다.</summary>
    public void LoadAll()
    {
        var items = ToEntries(GameTable.GachaItemTable.All, GachaRewardType.Item,
                              r => r.GachaId, r => r.ItemTID, r => r.Count, r => r.Weight);

        var characters = ToEntries(GameTable.GachaCharacterTable.All, GachaRewardType.Character,
                                   r => r.GachaId, r => r.CharacterTID, r => r.Count, r => r.Weight);

        var equips = ToEntries(GameTable.GachaEquipTable.All, GachaRewardType.Equip,
                               r => r.GachaId, r => r.EquipTID, r => r.Count, r => r.Weight);

        // 골드는 TID가 없다 — 구간(MinAmount~MaxAmount)이 곧 보상이다.
        var golds = GameTable.GachaGoldTable.All.Select(r => new GachaEntry(
            r.GachaId, GachaRewardType.Gold, 0, r.MinAmount, r.Weight, r.MaxAmount));

        // 가챠 풀의 아티팩트는 전용 보관함으로 간다. 레이드 상자는 확정 보상과 별도 추첨을 사용한다.
        // 풀 안 아티팩트 행 가중치의 합이 칸 크기다 — 칸 안에서는 등급 가중치로 나눈다(T-221).
        var artifacts = SplitArtifactSlots(ToEntries(GameTable.GachaArtifactTable.All, GachaRewardType.Artifact,
                                                     r => r.GachaId, r => r.ArtifactTID, r => r.Count, r => r.Weight),
                                           ArtifactSlotWeight);

        Load(items.Concat(characters).Concat(equips).Concat(golds).Concat(artifacts));

        ServerLog.Info("데이터", $"가챠 풀 {Count}개 등록 완료");
    }

    private static int ArtifactSlotWeight(int artifactTid)
        => GameTable.ArtifactRarityTable[(int)GameTable.ArtifactTable[artifactTid].GlobalRarity].SlotWeight;

    /// <summary>
    /// 아티팩트 항목을 풀마다 칸 하나로 보고, 칸 크기(행 가중치 합)를 등급 가중치 비율로 다시 나눈다.
    /// 나머지는 소수점이 큰 순서로 1씩 붙여 칸 크기를 정확히 지킨다.
    /// </summary>
    public static List<GachaEntry> SplitArtifactSlots(IEnumerable<GachaEntry> artifacts, Func<int, int> slotWeightOf)
    {
        var result = new List<GachaEntry>();
        foreach (var pool in artifacts.GroupBy(e => e.GachaId))
        {
            var entries = pool.ToList();
            long slot = entries.Sum(e => (long)e.Weight);
            long[] shares = entries.Select(e => (long)slotWeightOf(e.RewardTID)).ToArray();
            long shareSum = shares.Sum();
            if (shareSum <= 0)
            {
                throw new InvalidOperationException($"아티팩트 칸 등급 가중치 합이 0이다. GachaId={pool.Key}");
            }

            long[] weights = shares.Select(share => slot * share / shareSum).ToArray();
            long left = slot - weights.Sum();
            foreach (int index in Enumerable.Range(0, entries.Count)
                         .OrderByDescending(i => slot * shares[i] % shareSum).ThenBy(i => i).Take((int)left))
            {
                weights[index]++;
            }

            result.AddRange(entries.Select((e, i) => e with { Weight = (int)weights[i] }));
        }

        return result;
    }

    /// <summary>Row 목록을 한 종류의 보상 항목으로 정규화한다.</summary>
    public static IEnumerable<GachaEntry> ToEntries<TRow>(
        IEnumerable<TRow> rows,
        GachaRewardType   rewardType,
        Func<TRow, int>   gachaIdSelector,
        Func<TRow, int>   rewardTidSelector,
        Func<TRow, int>   countSelector,
        Func<TRow, int>   weightSelector)
    {
        return rows.Select(r => new GachaEntry(
            gachaIdSelector(r), rewardType, rewardTidSelector(r), countSelector(r), weightSelector(r)));
    }

    /// <summary>정규화된 항목으로 풀별 추첨기를 만든다. 기존 등록은 전부 교체된다.</summary>
    public void Load(IEnumerable<GachaEntry> entries)
    {
        _byPool = WeightedPicker.GroupBy(entries, e => e.GachaId, e => e.Weight);
    }

    public bool TryGet(int gachaId, out WeightedPicker<GachaEntry> pool)
        => _byPool.TryGetValue(gachaId, out pool!);
}
