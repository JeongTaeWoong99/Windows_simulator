using GameData;
using MikaProtocol;

namespace WSGameServer;

public partial class User
{
    /// <summary>플레이어의 작업슬롯 전체. 채취는 여기서 시작된다. 칸 수·상한은 <c>WorkSlotTable</c>과 해금이 정한다.</summary>
    public WorkStation WorkStation { get; } = new();

    /// <summary>
    /// 이 산업 레벨이 열려 있는가. 원본은 그 산업 개척 특성의 레벨이다 — 특성 Lv k가 k번째 단계를 연다(T-208).
    /// 레벨은 실제 값(1 · 20 · 40 …)이고 필요 특성 레벨은 표(<c>RequiredTraitLevel</c>)가 갖는다.
    /// 기본 레벨(Lv1)은 늘 열려 있고, 표에 없는 레벨은 닫혀 있다. <b>해금은 계정 단위·영구다</b>(산업레벨.md 3.2).
    /// </summary>
    public bool IsIndustryLevelUnlocked(IndustryType industry, int level)
    {
        if (level == WorkStationSlot.DefaultIndustryLevel)
        {
            return true;
        }

        return level > WorkStationSlot.DefaultIndustryLevel &&
               _industryLevels.TryGet(industry, level, out var row) &&
               _traitCatalog.TryGetIndustryUnlock(industry, out var pioneer) &&
               GetTraitLevel(pioneer.UserTraitTID) >= row.RequiredTraitLevel;
    }

    /// <summary>이 칸이 열려 있는가. <c>WorkSlotTable</c>에 없는 번호는 없는 칸이라 false다.</summary>
    private bool IsWorkSlotOpen(int slotIndex)
    {
        foreach (var slot in _unlockCatalog.WorkSlots)
        {
            if (slot.WorkSlotTID == slotIndex)
            {
                return IsUnlocked(slot.UnlockTID);
            }
        }

        return false;
    }

    /// <summary>해금이 작업슬롯 칸이면 그 칸을 만들고 스냅샷을 밀어 준다. 슬롯이 아닌 해금이면 아무것도 안 한다.</summary>
    private void OnWorkSlotUnlocked(int unlockTid, DateTime now)
    {
        if (!_unlockCatalog.TryGetWorkSlotOf(unlockTid, out var slotIndex))
        {
            return;
        }

        var slot = WorkStation.Unlock(slotIndex, now);
        Send(new S_WorkStationSlotSyncResponse { Slot = slot.ToInfo() });
    }

    /// <summary>DB에서 읽은 슬롯 Row를 도메인으로 변환해 적재한다(로그인 시 1회). 캐릭터·해금 적재가 먼저다.</summary>
    private void LoadWorkStation(IReadOnlyList<WorkStationSlotRow> rows, DateTime startedAt)
    {
        // 잠긴(또는 없는) 칸의 배치 행은 만들지 않는다 — "열렸다"의 원본은 t_user_unlock 하나다(해금 #18).
        // 행은 지우지 않는다. 미보유 캐릭터 경고와 같은 태도다.
        var openRows = new List<WorkStationSlotRow>(rows.Count);
        foreach (var r in rows)
        {
            if (!IsWorkSlotOpen(r.slot_index))
            {
                ServerLog.Warn("작업슬롯", $"잠긴 칸의 배치 행을 무시. Uid={Uid} Slot={r.slot_index}");
                continue;
            }

            openRows.Add(r);
        }

        // 보유하지 않은 캐릭터를 물고 있는 칸은 배치를 풀어 적재한다(방출·삭제 경로가 생기면 정상 발생 가능 · 이슈 #39).
        // 두면 클라가 없는 캐릭터를 찾다 경고를 띄우고, 그 칸은 기본 속도로 조용히 돈다. 산업은 그대로 둔다.
        var orphaned = new List<WorkStationSlot>();
        var slots = openRows.Select(r =>
        {
            var industry    = (IndustryType)r.industry;
            var level       = r.industry_level;
            var characterId = r.character_id;

            var orphan = characterId != 0 && !TryGetCharacter(characterId, out _);
            if (orphan)
            {
                ServerLog.Warn("작업슬롯",
                    $"슬롯이 미보유 캐릭터를 참조 — 배치 해제. Uid={Uid} Slot={r.slot_index} Character={characterId}");
                characterId = 0;
            }

            var slot = new WorkStationSlot(r.slot_index, industry, characterId, startedAt,
                                           industryLevel: level,
                                           judgeCostUnits: ResolveJudgeCost(industry, level));
            if (orphan)
            {
                orphaned.Add(slot);
            }

            return slot;
        }).ToList();

        WorkStation.Load(slots);

        // 푼 칸은 DB에도 비워 둔다 — 안 그러면 로그인할 때마다 같은 경고가 남는다.
        if (orphaned.Count > 0)
        {
            PostDBTask(new SaveWorkStationSlotRepository(this, orphaned));
        }
    }

    /// <summary>
    /// 이 (산업, 레벨)의 판정 비용. 미지정 산업이거나 테이블 행이 없으면 기본(30초)으로 두고 경고만 남긴다 —
    /// 여기서 예외를 던지면 데이터 한 줄 누락에 로그인·배치가 통째로 죽는다 (드롭 테이블 누락과 같은 규약).
    /// </summary>
    private long ResolveJudgeCost(IndustryType industry, int level)
    {
        if (industry == IndustryType.None)
        {
            return WorkStationSlot.JudgeCost;
        }

        if (!_industryLevels.TryGet(industry, level, out _))
        {
            ServerLog.Warn("작업슬롯", $"IndustryLevelTable 행 없음, 기본 판정 비용(30초) 사용: {industry} Lv{level}");
            return WorkStationSlot.JudgeCost;
        }

        return _industryLevels.GetJudgeCostUnits(industry, level);
    }

    /// <summary>이 (산업, 레벨)의 판정 1회당 캐릭터 경험치. 행이 없으면 0 — 판정 비용과 같은 규약으로 정산을 죽이지 않는다.</summary>
    private int ResolveExpPerJudge(IndustryType industry, int level)
    {
        if (!_industryLevels.TryGet(industry, level, out var row))
        {
            return 0;
        }

        return row.ExpPerJudge;
    }

    /// <summary>슬롯 전체 스냅샷을 보낸다(로그인 직후).</summary>
    public void SendWorkStationSlots()
    {
        Send(new S_WorkStationSlotsResponse { Slots = WorkStation.Snapshot() });
    }

    /// <summary>모든 슬롯을 정산하고 수확을 인벤토리에 넣은 뒤 슬롯별로 밀어 준다. 로그인은 부르지 않는다(정산할 구간이 없다).</summary>
    /// <param name="notify">접속 종료 정산에서는 false — 보낼 곳이 없다. 지급·저장은 그대로 한다 → Server/docs/채취-정산.md 3장</param>
    /// <returns>정산된 슬롯 수.</returns>
    public int SettleWorkStation(DateTime now, bool notify = true)
    {
        var settled = SettleSlots(now, notify);

        // 끝난 부스트는 정산 뒤에 내린다 — 끝나기 전까지의 구간은 부스트로 센다(소모품 버프와 같다).
        ExpireBoostIfDue(now, notify);
        return settled;
    }

    private int SettleSlots(DateTime now, bool notify)
    {
        var harvests = WorkStation.Settle(now, _dropTables);
        if (harvests.Count == 0)
        {
            return 0;
        }

        var leveledUp      = false;
        var speedChanged   = false;
        var buffChanges    = new List<SlotBuffChange>();
        var autoUseItems = new List<ItemChangeInfo>();
        foreach (var harvest in harvests)
        {
            var inventoryFull = false;
            if (WorkStation.TryGet(harvest.SlotIndex, out var rolledSlot))
            {
                // 소모품 버프(T-195) — 이번 판정 수만큼 깎고, 앞쪽 판정부터 붙인다. 속도 버프는 이미 판정 수에 들어 있다.
                // 버프가 다 되면 ON인 영약을 보유분에서 이어 쓴다. 속도 가산이 달라졌을 때만 속도를 다시 매긴다.
                var speedBefore = GetSlotBuffSpeedAdd(rolledSlot);
                var applied     = rolledSlot.ConsumeBuffs(harvest.JudgeCount,
                    tid => ConsumeAutoUseItem(tid, autoUseItems), ShouldPreloadAutoUse);
                foreach (var (itemTid, _) in applied)
                {
                    buffChanges.Add(new SlotBuffChange(rolledSlot.SlotIndex, itemTid, rolledSlot.Buffs.GetValueOrDefault(itemTid)));
                }

                speedChanged |= GetSlotBuffSpeedAdd(rolledSlot) != speedBefore;

                // 산출량 — 자원에만 붙는다. 상자를 얹기 전에 곱해야 상자가 늘지 않는다(T-108).
                var yieldAdd  = GetTraitYieldAdd(rolledSlot.Industry) + GetArtifactEffect(UserTraitEffect.YieldAdd, rolledSlot.Industry)
                                + GetBoostEffect(UserTraitEffect.BoostYieldAdd);
                var yieldBuff = SlotBuffAddsPerJudge(applied, harvest.JudgeCount, effect => effect == ItemUseEffect.SlotYield);
                if (yieldAdd > 0 || yieldBuff.Any(add => add > 0))
                {
                    ApplyYieldPerJudge(harvest.Gained, yieldAdd, yieldBuff, Random.Shared);
                }

                // 상자 — 자원 롤과 따로, 판정 1회마다 그 슬롯 (산업, 레벨)의 행을 굴려 이 슬롯의 수확에 얹는다(T-030).
                // 발굴은 상자 대신 유물이 나오고, 아티팩트의 유물 발견 확률이 그 확률에 곱해진다(T-150). 나침반은 판정마다 더 얹는다.
                var chanceAdd = rolledSlot.Industry == IndustryType.Excavation ? GetArtifactEffect(UserTraitEffect.RelicChanceAdd, IndustryType.None) : 0;
                var boxBuff   = SlotBuffAddsPerJudge(applied, harvest.JudgeCount, BoxBuffMatcher(rolledSlot.Industry));
                foreach (var (judges, buffAdd) in RunsOf(boxBuff))
                {
                    foreach (var (itemTid, count) in _commonRewards.Roll(rolledSlot.Industry, rolledSlot.IndustryLevel, judges, Random.Shared, chanceAdd + buffAdd))
                    {
                        harvest.Gained[itemTid] = harvest.Gained.GetValueOrDefault(itemTid) + count;
                    }
                }

                inventoryFull = !GrantGatherArtifacts(rolledSlot, harvest.JudgeCount, now, notify);
            }

            // 아이템별로 한 번씩만 인벤토리를 갱신한다(판정 횟수만큼 UPSERT하지 않는다).
            var changes       = new List<ItemChangeInfo>(harvest.Gained.Count);
            foreach (var (itemTid, count) in harvest.Gained)
            {
                // 칸이 전부 차서 못 넣은 몫은 버린다 — 진행·경험치는 그대로 간다(T-085 기획 결정 가 · T-160).
                changes.AddRange(GainItem(itemTid, count, out var granted));
                inventoryFull |= granted < count;
            }

            // 판정 1회마다 배치된 캐릭터가 (산업, 레벨)의 ExpPerJudge만큼 경험치를 번다 (캐릭터 기획 5.2).
            // 인챈트 경험치 줄과 숙소 경험치 노드가 한 괄호에 더해져 천분율로 곱해진다. 중간값이 ×1000이라 long으로 계산한다.
            if (WorkStation.TryGet(harvest.SlotIndex, out var slot) &&
                TryGetCharacter(slot.CharacterId, out var worker))
            {
                var baseExp = (long)harvest.JudgeCount * ResolveExpPerJudge(slot.Industry, slot.IndustryLevel);
                var gained  = baseExp * (1000 + GetEquipExpAdd(slot.CharacterId) + GetTraitEffect(UserTraitEffect.CharacterExpAdd)
                                         + GetBoostEffect(UserTraitEffect.BoostExpAdd)) / 1000;

                leveledUp |= GrantCharacterExp(worker, (int)gained, notify);
            }

            if (!notify)
            {
                continue;
            }

            Send(new S_GatherResultResponse
            {
                SlotIndex   = harvest.SlotIndex,
                JudgeCount  = harvest.JudgeCount,
                ItemChanges   = changes,
                InventoryFull = inventoryFull,
            });

            if (WorkStation.TryGet(harvest.SlotIndex, out var settledSlot))
            {
                Send(new S_WorkStationSlotSyncResponse { Slot = settledSlot.ToInfo() });
            }
        }

        // 자동 사용 차감·버프를 함께 저장한다. 정산 보상이 차감한 인벤토리 칸을 다시 채울 수도 있다.
        if (autoUseItems.Count > 0)
        {
            var items = ItemChangeSnapshot(autoUseItems);
            PostDBTask(new SaveSlotAutoUseRepository(this, Array.Empty<SlotAutoUseChange>(), buffChanges, items));
            if (notify)
            {
                Send(new S_UpdateItemResponse { Result = EResultCode.Ok, ItemChangeInfos = items });
            }
        }
        else if (buffChanges.Count > 0)
        {
            PostDBTask(new SaveSlotBuffRepository(this, buffChanges));
        }

        // 레벨이 오르거나 속도 버프가 끝나면 속도가 바뀐다. 정산이 방금 구간을 끊었으므로 새 속도는 소급되지 않는다(이슈 #35).
        // 버프가 판정 도중에 끝나도 그 정산 구간은 버프 속도로 센다 — 정산은 짧게 자주 돌아 차이가 판정 1회를 넘지 않는다.
        if (leveledUp || speedChanged)
        {
            ApplyWorkStationSpeed(notify);
        }

        // 슬롯 자체는 저장하지 않는다. 진행도(LastTickAt·ProgressUnits)가 세션 지역 상태가 되면서
        // 정산으로 바뀌는 영속 상태가 없어졌다 — 지급된 아이템은 GainItem이 각자 저장한다.
        return harvests.Count;
    }

    private bool GrantGatherArtifacts(WorkStationSlot slot, int judgeCount, DateTime now, bool notify)
    {
        var (tid, count) = _commonRewards.RollGatherArtifacts(slot.Industry, slot.IndustryLevel, judgeCount, Random.Shared);
        if (count == 0)
        {
            return true;
        }

        if (HasArtifactRoomFor([(tid, count)]))
        {
            GainArtifacts(new Dictionary<int, int> { [tid] = count }, notify);
            return true;
        }

        if (HasMailboxRoom)
        {
            StoreOverflowMail(new MailAttachment(0, new(), new(), new(), ArtifactItems: [(tid, count)]), now);
            return true;
        }

        ServerLog.Warn("채취", $"아티팩트 칸과 우편함이 가득 참. Uid={Uid} ArtifactTID={tid} 미지급 {count}");
        return false;
    }

    /// <summary>기본 산업 레벨로 배치한다. 기본 레벨은 Constants.xlsx 값이라 기본 매개변수로 둘 수 없다.</summary>
    public void AssignWorkStation(int slotIndex, IndustryType industry, long characterId, DateTime now)
    {
        AssignWorkStation(slotIndex, industry, characterId, now, WorkStationSlot.DefaultIndustryLevel);
    }

    /// <summary>슬롯에 산업·레벨·캐릭터를 배치한다. 바꾸기 전에 먼저 정산한다. 레벨은 클라가 보낸 값이라 해금 여부를 서버가 검증한다(P4).</summary>
    public void AssignWorkStation(
        int slotIndex,
        IndustryType industry,
        long characterId,
        DateTime now,
        int industryLevel)
    {
        if (!WorkStation.TryGet(slotIndex, out var slot))
        {
            ServerLog.Warn("작업슬롯",
                $"배치 거절 — 없는 슬롯. Uid={Uid} Slot={slotIndex} Industry={industry} Character={characterId}");
            Send(new S_WorkStationAssignResponse { Result = EResultCode.InvalidSlotIndex });
            return;
        }

        // 적성 0인 산업에는 배치할 수 없다. 정산보다 먼저 막아야 상태를 건드리지 않고 끝난다.
        if (!CanAssignCharacter(characterId, industry))
        {
            // 미보유와 적성 0은 클라 조치가 다르다(id 오류 vs 기획상 불가). 결과 코드로도 구분해 준다.
            var owned = TryGetCharacter(characterId, out _);
            ServerLog.Warn("작업슬롯",
                $"배치 거절 — {(owned ? "적성 0" : "미보유 캐릭터")}. Uid={Uid} Slot={slotIndex} Industry={industry} Character={characterId}");
            Send(new S_WorkStationAssignResponse
            {
                Result = owned ? EResultCode.NoAptitude : EResultCode.CharacterNotOwned,
            });
            return;
        }

        // 해금하지 않은 레벨은 거절한다. 0·음수·표에 없는 레벨도 닫힌 것으로 본다.
        if (!IsIndustryLevelUnlocked(industry, industryLevel))
        {
            ServerLog.Warn("작업슬롯",
                $"배치 거절 — 미해금 레벨. Uid={Uid} Slot={slotIndex} Industry={industry} Level={industryLevel}");
            Send(new S_WorkStationAssignResponse { Result = EResultCode.IndustryLevelLocked });
            return;
        }

        // 배치 변경 전 구간 정산 (해당 슬롯뿐 아니라 전체를 정리해 둔다)
        SettleWorkStation(now);

        slot.Assign(industry, characterId, now, industryLevel, ResolveJudgeCost(industry, industryLevel));
        var clearedBuffs = new List<SlotBuffChange>();
        if (slot.IsActive)
        {
            RefillAutoUseAndSave(slot);
        }
        else
        {
            foreach (var itemTid in slot.Buffs.Keys.Where(tid => AutoUseEffectCount(tid) == 1).ToList())
            {
                slot.RemoveBuff(itemTid);
                clearedBuffs.Add(new SlotBuffChange(slotIndex, itemTid, 0));
            }
        }

        // 배치가 바뀌면 그 캐릭터의 속도로 갈아탄다. Assign이 방금 구간을 끊었으므로
        // 여기서 바꾸는 것은 소급되지 않는다.
        slot.ApplyWorkSpeed(ResolveSlotSpeed(slot));

        SaveWorkStationSlots(new[] { slotIndex }, clearedBuffs);

        Send(new S_WorkStationAssignResponse { Result = EResultCode.Ok, Slot = slot.ToInfo() });
    }

    /// <summary>슬롯 속도를 다시 계산해 반영한다(버프·스탯 변화). 반드시 정산을 먼저 한다.</summary>
    /// <param name="notify">로그인 적재 중에는 false — 직후 SendWorkStationSlots가 어차피 보낸다.</param>
    public void RefreshWorkStationSpeed(DateTime now, bool notify = true)
    {
        SettleWorkStation(now);
        ApplyWorkStationSpeed(notify);
    }

    // 모든 슬롯에 지금 속도를 매긴다. 정산 직후에만 부른다 — 그래야 새 속도가 지난 구간에 소급되지 않는다.
    private void ApplyWorkStationSpeed(bool notify)
    {
        foreach (var slot in WorkStation.Slots)
        {
            if (slot.ApplyWorkSpeed(ResolveSlotSpeed(slot)) && notify)
            {
                Send(new S_WorkStationSlotSyncResponse { Slot = slot.ToInfo() });
            }
        }
    }

    /// <summary>
    /// 판정 <paramref name="count"/>번 나온 자원에 산출량을 붙인 개수. 산출량 = 1000‰ + <paramref name="yieldAddPermille"/>.
    /// 판정마다 정수부만큼 주고, 소수부는 확률로 1개 더 준다 — 120%면 1개 + 20% 확률로 1개 더(T-108).
    /// </summary>
    public static int ApplyYield(int count, int yieldAddPermille, Random random)
    {
        var yieldPermille = WorkStationSlot.WorkSpeedScale + yieldAddPermille;
        var whole = yieldPermille / WorkStationSlot.WorkSpeedScale;
        var frac  = yieldPermille % WorkStationSlot.WorkSpeedScale;

        var total = count * whole;
        for (var i = 0; i < count && frac > 0; i++)
        {
            if (random.Next(WorkStationSlot.WorkSpeedScale) < frac)
            {
                total++;
            }
        }

        return total;
    }

    // 판정마다 산출량을 붙인다 — i번째 판정의 자원에는 기본 가산 + 그 판정의 버프 가산(T-195). 판정당 자원은 YieldPerJudge개다.
    // 자원은 판정마다 같은 표에서 독립으로 뽑히므로 어느 자원이 어느 판정 몫인지는 순서대로 나눠도 같다.
    private static void ApplyYieldPerJudge(Dictionary<int, int> gained, int baseAdd, int[] buffAdds, Random random)
    {
        var unit = 0;
        foreach (var itemTid in gained.Keys.ToList())
        {
            var total = 0;
            for (var i = 0; i < gained[itemTid]; i++, unit++)
            {
                var judge = unit / WorkStationSlot.YieldPerJudge;
                var extra = judge < buffAdds.Length ? buffAdds[judge] : 0;
                total += ApplyYield(1, baseAdd + extra, random);
            }

            gained[itemTid] = total;
        }
    }

    // 판정마다의 가산을 같은 값이 이어지는 구간(판정 수, 가산)으로 묶는다 — 구간마다 한 번만 굴린다.
    private static IEnumerable<(int Judges, int Add)> RunsOf(int[] perJudge)
    {
        var start = 0;
        for (var i = 1; i <= perJudge.Length; i++)
        {
            if (i == perJudge.Length || perJudge[i] != perJudge[start])
            {
                yield return (i - start, perJudge[start]);
                start = i;
            }
        }
    }

    // 이 슬롯의 채취 속도 내역. 속도에 관여하는 것은 전부 여기로 모은다 — 정산 → ApplyWorkSpeed 순서를 타는 유일한 경로라
    // 여기서 곱하면 소급이 불가능하다. 합성 규칙은 WorkSpeedBreakdown.Resolve → Server/docs/채취-정산.md 5장
    private WorkSpeedBreakdown ResolveSlotSpeed(WorkStationSlot slot)
    {
        // 비어 있는 슬롯은 어차피 돌지 않는다(IsActive=false). 값은 의미가 없으므로 기준값을 둔다.
        if (!slot.IsActive || !TryGetCharacter(slot.CharacterId, out var character))
        {
            return WorkSpeedBreakdown.Of(WorkStationSlot.DefaultWorkSpeed) with { GatherSpeedPermille = _gatherSpeed.Permille };
        }

        return new WorkSpeedBreakdown(
            BaseWorkSpeed:       character.GetBaseWorkSpeed(slot.Industry),
            LevelAddPermille:    GetLevelSpeedAdd(slot.CharacterId),
            // 아티팩트(T-150)는 특성(건물 노드)과 같은 자리 — 계정에 붙는 가산이다
            TraitAddPermille:    GetTraitSpeedAdd(slot.Industry) + GetArtifactEffect(UserTraitEffect.SpeedAdd, slot.Industry)
                                 + GetBoostEffect(UserTraitEffect.BoostSpeedAdd),
            EquipAddPermille:    GetEquipSpeedAdd(slot.CharacterId, slot.Industry),
            StarAddPermille:     GetStarSpeedAdd(slot.CharacterId),
            GatherSpeedPermille: _gatherSpeed.Permille,
            BuffAddPermille:     GetSlotBuffSpeedAdd(slot));
    }

    /// <summary>지정한 슬롯들의 <b>배치 설정</b>을 DB에 반영한다(진행도는 저장하지 않는다).</summary>
    private void SaveWorkStationSlots(IEnumerable<int> slotIndexes, IReadOnlyList<SlotBuffChange> buffChanges)
    {
        var targets = slotIndexes
            .Select(i => WorkStation.TryGet(i, out var s) ? s : null)
            .Where(s => s is not null)
            .Select(s => s!)
            .ToList();

        if (targets.Count > 0)
        {
            PostDBTask(new SaveWorkStationSlotRepository(this, targets, buffChanges));
        }
    }
}
