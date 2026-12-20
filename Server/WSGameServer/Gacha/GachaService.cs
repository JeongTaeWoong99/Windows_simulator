using GameData;
using MikaProtocol;
using MikaUtils;

namespace WSGameServer;

/// <summary>
/// 가챠 뽑기 흐름을 조립하는 서비스 계층(Singleton).
/// 추첨은 <see cref="GachaPoolCatalog"/>(엑셀 가챠 시트 기반)에 위임하고,
/// 인벤토리/재화/DB 부수효과는 <see cref="User"/>에 위임한다. 여기서는 검증·조립·응답만 담당한다.
/// 골드로 뽑는 <see cref="Draw"/>와 상자를 여는 <see cref="OpenBox"/>는 <b>지급 경로가 같다</b>(<see cref="Grant"/>).
/// </summary>
public sealed class GachaService : Singleton<GachaService>
{
    // 허용하는 뽑기 횟수(단차 / 연차) — Constants.xlsx
    private static int SingleDraw => (int)Constants.GachaDrawSingle;
    private static int MultiDraw  => (int)Constants.GachaDrawMulti;

    /// <summary>한 번에 여는 상자 수 상한 — Constants.xlsx(50). 상자 최대 수량(MaxStack 1000)보다 작아 여러 번 나눠 연다.</summary>
    public static int MaxOpenCount => (int)Constants.BoxOpenMax;

    /// <summary>유물은 한 번에 1개만 감정한다(T-186 · #88) — 상자의 <see cref="MaxOpenCount"/>와 따로 둔다.</summary>
    public const int RelicAppraiseCount = 1;

    private const int MaxSimulatedBoxCount = 10_000;

    private const int PermilleScale = 1000;

    private readonly GachaPoolCatalog _pools;
    private readonly RaidCatalog _raids;
    private readonly Func<int> _rollPermille;

    public GachaService() : this(null)
    {
    }

    /// <summary>풀 보관소를 생략하면 전역 인스턴스를 쓴다 — <see cref="User"/>의 카탈로그 규약과 같다. <paramref name="rollPermille"/>은 0~999 굴림(테스트 주입용).</summary>
    public GachaService(GachaPoolCatalog? pools, RaidCatalog? raids = null, Func<int>? rollPermille = null)
    {
        _pools        = pools ?? GachaPoolCatalog.Instance;
        _raids        = raids ?? RaidCatalog.Instance;
        _rollPermille = rollPermille ?? (() => Random.Shared.Next(PermilleScale));
    }

    public void Draw(User user, int gachaId, int drawCount)
    {
        // 1) 검증: 뽑기 횟수와 풀 존재 여부 — 실패해도 반드시 응답한다(코드로 이유를 구분)
        if (drawCount != SingleDraw && drawCount != MultiDraw)
        {
            user.Send(new S_GachaDrawResponse { Result = EResultCode.InvalidDrawCount });
            return;
        }

        // 비용을 적어 둔 메타가 없으면 거절한다 — 없는 채로 통과시키면 그 풀만 공짜가 된다.
        // 비용 재화가 None인 풀은 상자 전용이다 — 골드로 열면 상자 없이 내용물을 산다.
        if (!GameTable.GachaInfoTable.TryGet(gachaId, out var info) || info.CostCurrency == CurrencyType.None)
        {
            user.Send(new S_GachaDrawResponse { Result = EResultCode.InvalidGachaId });
            return;
        }

        if (!_pools.TryGet(gachaId, out var pool))
        {
            user.Send(new S_GachaDrawResponse { Result = EResultCode.InvalidGachaId });
            return;
        }

        // 2) 추첨(순수) → 칸 검사 → 비용 차감 → 지급. 칸 검사에 결과가 필요해 추첨이 차감보다 앞선다.
        var picked = pool.PickMany(drawCount);
        if (!HasStorageFor(user, picked.Select(e => (e, MaxCountOf(e))).ToList()))
        {
            user.Send(new S_GachaDrawResponse { Result = EResultCode.StorageFull });
            return;
        }

        // 차감은 반드시 지급 전에 한다. 모자라면 아무것도 바뀌지 않는다.
        var cost = drawCount == MultiDraw ? info.CostMulti : info.CostSingle;
        if (!TrySpend(user, info.CostCurrency, cost))
        {
            user.Send(new S_GachaDrawResponse { Result = EResultCode.NotEnoughCurrency });
            return;
        }

        // 3) 지급. Rewards는 연출용(델타), ItemChangeInfos는 인벤토리 반영용(누적 총량)
        var (rewards, changes) = Grant(user, Roll(picked));

        user.Send(new S_GachaDrawResponse
        {
            Result = EResultCode.Ok,
            Rewards = rewards,
            ItemChangeInfos = changes,
        });
    }

    /// <summary>
    /// 상자를 연다(T-029). 상자 = <c>OpenGachaId</c>가 있는 아이템. 그 풀을 개수만큼 <b>비용 없이</b> 돈다.
    /// 차감을 지급보다 먼저 한다 — 모자라면 아무것도 바뀌지 않는다.
    /// </summary>
    public void OpenBox(User user, int itemTid, int count, DateTime now)
    {
        if (count < 1 || count > MaxOpenCount)
        {
            Reply(EResultCode.InvalidUseCount);
            return;
        }

        if (!GameTable.ItemTable.TryGet(itemTid, out var item) || item.OpenGachaId == 0)
        {
            Reply(EResultCode.ItemNotUsable);
            return;
        }

        if (!TryGetBoxRewards(item, out var raidReward, out var pool))
        {
            Reply(EResultCode.ItemNotUsable);
            return;
        }

        // 유물은 1개씩 감정한다(T-186) — 낮은 확률의 아티팩트를 한 번씩 기대하게 한다.
        if (item.ItemType == ItemType.Relic && count != RelicAppraiseCount)
        {
            Reply(EResultCode.InvalidUseCount);
            return;
        }

        if (user.GetItemCount(itemTid) < count)
        {
            Reply(EResultCode.NotEnoughItem);
            return;
        }

        // 연 상자가 먼저 빠진다 — 그 칸이 비면 빈 칸까지 보고 판정한다.
        var rolled = RollBox(raidReward, pool, count);
        if (item.ItemType == ItemType.Box)
        {
            rolled.AddRange(RollCharacterArtifacts(user.HasMaxStarCharacter, rolled));
        }

        var fits   = HasStorageFor(user, rolled, new Dictionary<int, int> { [itemTid] = count }) && user.HasArtifactRoomFor(ArtifactsOf(rolled));

        // 창고에 안 들어가면 우편에 맡긴다(T-082). 우편함도 가득하면 원래대로 거절 — 우편함이 두 번째 창고가 되지 않게 한다.
        if (!fits && !user.HasMailboxRoom)
        {
            Reply(EResultCode.StorageFull);
            return;
        }

        // 유물 감정은 골드가 든다(T-150) — 아티팩트 할인을 붙인 1개 비용 × 개수. 모자라면 아무것도 바뀌지 않는다.
        var cost = item.OpenCostGold > 0 ? user.GetAppraiseCost(item.OpenCostGold) * count : 0;
        if (user.Gold < cost)
        {
            Reply(EResultCode.NotEnoughCurrency);
            return;
        }

        if (!user.TryConsumeItems(new Dictionary<int, int> { [itemTid] = count }, out var consumed))
        {
            Reply(EResultCode.NotEnoughItem);
            return;
        }

        if (cost > 0 && !user.TrySpendGold(cost))
        {
            // 위에서 잔액을 봤으므로 오지 않는다. 오면 유물만 빠진 셈이라 로그로 남긴다.
            ServerLog.Error("감정", $"골드 차감 실패 — 유물은 이미 빠졌다. Uid={user.Uid} ItemTID={itemTid} Cost={cost}");
        }

        if (!fits)
        {
            user.StoreOverflowMail(ToAttachment(rolled), now);
            user.Send(new S_ItemUseResponse
            {
                Result          = EResultCode.Ok,
                ItemTID         = itemTid,
                Rewards         = rolled.Select(r => ToRewardInfo(r.Entry, r.Count)).ToList(),
                ItemChangeInfos = consumed,
                StoredInMail    = true,
            });
            return;
        }

        var (rewards, changes) = Grant(user, rolled);
        GrantArtifacts(user, rolled);

        // 상자 차감을 앞에 싣는다 — 클라는 누적 총량으로 덮어쓰기만 하면 된다.
        // ⚠️ 새 목록에 담는다 — consumed는 차감 저장 작업이 DB 스레드에서 순회 중이라 덧붙이면 세션이 끊긴다.
        var allChanges = new List<ItemChangeInfo>(consumed.Count + changes.Count);
        allChanges.AddRange(consumed);
        allChanges.AddRange(changes);
        user.Send(new S_ItemUseResponse
        {
            Result          = EResultCode.Ok,
            ItemTID         = itemTid,
            Rewards         = rewards,
            ItemChangeInfos = allChanges,
        });
        return;

        void Reply(EResultCode code)
        {
            ServerLog.Warn("상자", $"거절 — {code}. Uid={user.Uid} ItemTID={itemTid} Count={count}");
            user.Send(new S_ItemUseResponse { Result = code, ItemTID = itemTid });
        }
    }

    // 뽑힌 항목을 종류별로 지급하고 연출용 목록과 인벤토리 변경분을 돌려준다.
    // 같은 종류는 한 번에 모은다 — 아이템은 종류당 UPSERT 1번, 골드는 저장·통지 1번, 캐릭터는 DB 왕복 1번.
    private static (List<GachaRewardInfo> Rewards, List<ItemChangeInfo> Changes) Grant(User user, IReadOnlyList<(GachaEntry Entry, int Count)> rolled)
    {
        var rewards = new List<GachaRewardInfo>(rolled.Count);
        var gained = new Dictionary<int, int>();
        var characterTids = new List<int>();
        long gold = 0;

        foreach (var (entry, count) in rolled)
        {
            rewards.Add(ToRewardInfo(entry, count));

            switch (entry.RewardType)
            {
                case GachaRewardType.Item:
                    gained[entry.RewardTID] = gained.GetValueOrDefault(entry.RewardTID) + count;
                    break;

                case GachaRewardType.Character:
                    // 중복은 그대로 쌓인다 — 캐릭터 기획 1.1. 개체 PK는 DB가 발급해 목록이 늦게 내려간다.
                    characterTids.AddRange(Enumerable.Repeat(entry.RewardTID, count));
                    break;

                case GachaRewardType.Equip:
                    // 개체마다 창고 칸이 달라 1개씩 요청한다. 개체는 S_EquipSyncResponse로 늦게 내려간다.
                    for (var i = 0; i < count; i++)
                    {
                        user.GrantEquip(entry.RewardTID);
                    }

                    break;

                case GachaRewardType.Gold:
                    gold += count;
                    break;
            }
        }

        // 아티팩트(GachaRewardType.Artifact)는 GrantArtifacts가 아티팩트 칸에 넣는다.
        var changes = gained.SelectMany(kv => user.GainItem(kv.Key, kv.Value)).ToList();

        if (characterTids.Count > 0)
        {
            user.GrantGachaCharacters(characterTids);
        }

        if (gold > 0)
        {
            user.GainGold(gold);
        }

        return (rewards, changes);
    }

    // 굴린 보상 중 아티팩트만 모아 아티팩트 칸(인벤토리 장비 탭)에 넣는다(T-181). 칸은 HasStorageFor와 함께 미리 봤다.
    private static void GrantArtifacts(User user, IReadOnlyList<(GachaEntry Entry, int Count)> rolled)
    {
        var gained = ArtifactsOf(rolled).ToDictionary(a => a.ArtifactTid, a => a.Count);
        if (gained.Count > 0)
        {
            user.GainArtifacts(gained);
        }
    }

    // 테마 상자에서 나온 캐릭터마다 CharacterArtifactTable로 아티팩트를 굴린다(T-233). ★4 개체가 있으면 ★4 확률을 쓴다.
    private List<(GachaEntry Entry, int Count)> RollCharacterArtifacts(Func<int, bool> hasMaxStar, IReadOnlyList<(GachaEntry Entry, int Count)> rolled)
    {
        var artifacts = new List<(GachaEntry Entry, int Count)>();
        foreach (var (entry, count) in rolled)
        {
            if (entry.RewardType != GachaRewardType.Character || !GameTable.CharacterArtifactTable.TryGet(entry.RewardTID, out var row))
            {
                continue;
            }

            var chance = row.ChancePermille;
            if (row.MaxStarChancePermille > chance && hasMaxStar(entry.RewardTID))
            {
                chance = row.MaxStarChancePermille;
            }

            for (var i = 0; i < count; i++)
            {
                if (_rollPermille() < chance)
                {
                    artifacts.Add((new GachaEntry(entry.GachaId, GachaRewardType.Artifact, row.ArtifactTID, 1, 0), 1));
                }
            }
        }

        return artifacts;
    }

    // 같은 번호는 한 번에 모은다.
    private static List<(int ArtifactTid, int Count)> ArtifactsOf(IReadOnlyList<(GachaEntry Entry, int Count)> rolled)
        => rolled.Where(r => r.Entry.RewardType == GachaRewardType.Artifact)
            .GroupBy(r => r.Entry.RewardTID)
            .Select(g => (g.Key, g.Sum(r => r.Count)))
            .ToList();

    // 캐릭터·장비는 개체 수, 자원은 수량이 묶음으로 차지하는 칸 수가 칸이다(T-160).
    // 아직 굴리지 않았으면 구간의 최대치를 넘긴다 — 지급 때 굴린 값이 검사보다 크면 안 된다.
    private static bool HasStorageFor(User user, IReadOnlyList<(GachaEntry Entry, int Count)> rolled,
        IReadOnlyDictionary<int, int>? consumed = null)
    {
        var items      = rolled.Where(r => r.Entry.RewardType == GachaRewardType.Item).Select(r => (r.Entry.RewardTID, r.Count));
        var characters = rolled.Where(r => r.Entry.RewardType == GachaRewardType.Character).Sum(r => r.Count);
        var equips     = rolled.Where(r => r.Entry.RewardType == GachaRewardType.Equip).Sum(r => r.Count);
        return user.HasStorageFor(items, characters, equips, consumed);
    }

    /// <summary>일반 상자와 레이드 상자를 실제와 같은 규칙으로 굴려 종류·TID별 지급 수량을 반환한다.</summary>
    public (EResultCode Result, string Message) SimulateBoxOpen(long itemTid, long count)
    {
        if (count is < 1 or > MaxSimulatedBoxCount || itemTid is < 1 or > int.MaxValue)
        {
            return (EResultCode.InvalidCheatArgs, $"상자 TID 또는 개수 범위 오류 (1~{MaxSimulatedBoxCount})");
        }

        if (!GameTable.ItemTable.TryGet((int)itemTid, out var item) || item.ItemType != ItemType.Box ||
            item.OpenGachaId == 0 || !TryGetBoxRewards(item, out var raidReward, out var pool))
        {
            return (EResultCode.ItemNotUsable, $"개봉 가능한 상자가 아님 ({itemTid})");
        }

        // 캐릭터 아티팩트는 ★ 조건 없이 기본 확률만 본다 — 시뮬에는 유저가 없다(T-233).
        var rolled = RollBox(raidReward, pool, (int)count);
        if (item.ItemType == ItemType.Box)
        {
            rolled.AddRange(RollCharacterArtifacts(_ => false, rolled));
        }

        var results = rolled
            .GroupBy(roll => (roll.Entry.RewardType, roll.Entry.RewardTID))
            .OrderBy(group => group.Key.RewardType)
            .ThenBy(group => group.Key.RewardTID)
            .Select(group => FormattableString.Invariant(
                $"{(byte)group.Key.RewardType}:{group.Key.RewardTID}:{group.Sum(roll => (long)roll.Count)}"));
        return (EResultCode.Ok, string.Join(",", results));
    }

    private bool TryGetBoxRewards(ItemTableRow item, out RaidBoxReward? raidReward, out WeightedPicker<GachaEntry>? pool)
    {
        if (_raids.TryGetBoxReward(item.ItemTID, out raidReward))
        {
            pool = null;
            return true;
        }

        return _pools.TryGet(item.OpenGachaId, out pool);
    }

    private static List<(GachaEntry Entry, int Count)> RollBox(
        RaidBoxReward? raidReward, WeightedPicker<GachaEntry>? pool, int count)
        => raidReward is not null ? RollRaidBoxes(raidReward, count) : Roll(pool!.PickMany(count));

    private static int MaxCountOf(GachaEntry entry) => Math.Max(entry.Count, entry.MaxCount);

    private static List<(GachaEntry Entry, int Count)> RollRaidBoxes(RaidBoxReward reward, int count)
    {
        var rolled = new List<(GachaEntry Entry, int Count)>(count * 4);
        for (int index = 0; index < count; index++)
        {
            var opened = reward.Open(Random.Shared.Next(RaidBoxReward.RollCount), Random.Shared.Next(RaidBoxReward.RollCount),
                                     Random.Shared.Next(RaidBoxReward.RollCount));
            rolled.Add((new GachaEntry(0, GachaRewardType.Gold, 0, opened.Gold, 0), opened.Gold));
            rolled.Add((new GachaEntry(0, GachaRewardType.Item, opened.MaterialTid, opened.MaterialCount, 0),
                        opened.MaterialCount));
            if (opened.ArtifactTid is int artifactTid)
            {
                rolled.Add((new GachaEntry(0, GachaRewardType.Artifact, artifactTid, 1, 0), 1));
            }

            if (opened.BonusItemTid is int bonusItemTid)
            {
                rolled.Add((new GachaEntry(0, GachaRewardType.Item, bonusItemTid, 1, 0), 1));
            }
        }

        return rolled;
    }

    // 수량을 한 번만 굴린다 — 창고로 지급하든 우편에 담든 같은 값이어야 한다.
    private static List<(GachaEntry Entry, int Count)> Roll(IReadOnlyList<GachaEntry> entries)
        => entries.Select(e => (e, RollCount(e))).ToList();

    // 굴린 보상을 우편 첨부로 옮긴다. 같은 아이템은 한 줄로 합친다(지급 경로의 UPSERT와 같은 모양).
    private static MailAttachment ToAttachment(IReadOnlyList<(GachaEntry Entry, int Count)> rolled)
    {
        var items = rolled.Where(r => r.Entry.RewardType == GachaRewardType.Item)
            .GroupBy(r => r.Entry.RewardTID)
            .Select(g => (g.Key, g.Sum(r => r.Count)))
            .ToList();

        return new MailAttachment(
            rolled.Where(r => r.Entry.RewardType == GachaRewardType.Gold).Sum(r => (long)r.Count),
            items,
            rolled.Where(r => r.Entry.RewardType == GachaRewardType.Character).SelectMany(r => Enumerable.Repeat(r.Entry.RewardTID, r.Count)).ToList(),
            rolled.Where(r => r.Entry.RewardType == GachaRewardType.Equip).SelectMany(r => Enumerable.Repeat(r.Entry.RewardTID, r.Count)).ToList(),
            ArtifactItems: ArtifactsOf(rolled));
    }

    // 구간 보상(골드)은 Count~MaxCount에서 고른다. MaxCount가 없거나 작으면 Count 고정이다.
    private static int RollCount(GachaEntry entry)
        => entry.MaxCount > entry.Count ? Random.Shared.Next(entry.Count, entry.MaxCount + 1) : entry.Count;

    // 재화가 늘면 여기에 분기를 추가한다. 엑셀 CurrencyType에 없는 값은 데이터 오류이므로 지급하지 않는다.
    private static bool TrySpend(User user, CurrencyType currency, long cost)
    {
        return currency switch
        {
            CurrencyType.Gold => user.TrySpendGold(cost),
            _                 => false,
        };
    }

    private static GachaRewardInfo ToRewardInfo(GachaEntry entry, int count)
    {
        return entry.RewardType switch
        {
            GachaRewardType.Equip => new GachaRewardInfo
            {
                RewardType = EGachaRewardType.Equip, EquipTid = entry.RewardTID, Count = count, Rarity = EquipRarityOf(entry.RewardTID),
            },
            GachaRewardType.Character => new GachaRewardInfo
            {
                RewardType = EGachaRewardType.Character, CharacterTid = entry.RewardTID, Count = count, Rarity = CharacterRarityOf(entry.RewardTID),
            },
            GachaRewardType.Artifact => new GachaRewardInfo
            {
                RewardType = EGachaRewardType.Artifact, ArtifactTid = entry.RewardTID, Count = count, Rarity = ArtifactRarityOf(entry.RewardTID),
            },
            // 골드는 등급이 없다 — 연출은 None을 기본 칸으로 그린다.
            GachaRewardType.Gold => new GachaRewardInfo { RewardType = EGachaRewardType.Gold, Count = count },
            _ => new GachaRewardInfo
            {
                RewardType = EGachaRewardType.Item, ItemId = entry.RewardTID, Count = count, Rarity = ItemRarityOf(entry.RewardTID),
            },
        };
    }

    // GameData.GlobalRarity와 프로토콜 EGlobalRarity는 값이 1:1이라 byte 캐스팅으로 옮긴다.
    // 풀의 TID는 시트 Ref 검사로 실재가 보장되므로 None은 실제로는 나오지 않는다.
    private static EGlobalRarity ItemRarityOf(int itemTid)
    {
        if (!GameTable.ItemTable.TryGet(itemTid, out var item))
        {
            return EGlobalRarity.None;
        }

        return (EGlobalRarity)(byte)item.GlobalRarity;
    }

    private static EGlobalRarity EquipRarityOf(int equipTid)
    {
        if (!GameTable.EquipTable.TryGet(equipTid, out var equip))
        {
            return EGlobalRarity.None;
        }

        return (EGlobalRarity)(byte)equip.GlobalRarity;
    }

    private static EGlobalRarity ArtifactRarityOf(int artifactTid)
    {
        if (!GameTable.ArtifactTable.TryGet(artifactTid, out var artifact))
        {
            return EGlobalRarity.None;
        }

        return (EGlobalRarity)(byte)artifact.GlobalRarity;
    }

    private static EGlobalRarity CharacterRarityOf(int characterTid)
    {
        if (!GameTable.CharacterTable.TryGet(characterTid, out var character))
        {
            return EGlobalRarity.None;
        }

        return (EGlobalRarity)(byte)character.GlobalRarity;
    }
}
