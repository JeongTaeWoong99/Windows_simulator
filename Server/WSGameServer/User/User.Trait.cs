using GameData;
using MikaProtocol;

namespace WSGameServer;

public partial class User
{
    // 기본 레벨보다 올린 특성만 담는다. 없으면 UserTraitTable.BaseLevel이다.
    private readonly Dictionary<int, int> _traitLevels = new();

    /// <summary>DB에서 읽은 특성 레벨을 적재한다(로그인 시 1회). 표에 없는 특성은 경고 후 버린다.</summary>
    public void LoadTraits(IReadOnlyList<UserTraitRow> rows)
    {
        _traitLevels.Clear();
        foreach (var row in rows)
        {
            if (!_traitCatalog.TryGet(row.user_trait_tid, out var trait))
            {
                ServerLog.Warn("특성", $"표에 없는 특성 — 버린다. Uid={Uid} UserTraitTID={row.user_trait_tid}");
                continue;
            }

            // 치트로 내린 특성은 기본 레벨 행으로 남는다 — 담지 않아야 목록이 내리기 직후와 같다.
            var level = Math.Clamp(row.level, trait.BaseLevel, trait.MaxLevel);
            if (level > trait.BaseLevel)
            {
                _traitLevels[row.user_trait_tid] = level;
            }
        }
    }

    /// <summary>특성의 지금 레벨. 올린 적 없으면 기본 레벨, 없는 특성이면 0.</summary>
    public int GetTraitLevel(int userTraitTid)
    {
        if (_traitLevels.TryGetValue(userTraitTid, out var level))
        {
            return level;
        }

        return _traitCatalog.TryGet(userTraitTid, out var trait) ? trait.BaseLevel : 0;
    }

    /// <summary>특성 레벨 스냅샷을 보낸다(로그인 직후 · 레벨 치트 뒤). 목록에 없는 특성은 기본 레벨이다.</summary>
    public void SendTraitList()
    {
        Send(new S_UserTraitListResponse
        {
            Traits = _traitLevels.OrderBy(p => p.Key)
                .Select(p => new UserTraitInfo { UserTraitTID = p.Key, Level = p.Value })
                .ToList(),
        });
    }

    /// <summary>
    /// 건물 트리 노드를 1레벨 올린다(T-183). 조건은 앞 노드 최대 레벨 + 그 건물의 남은 포인트다 — 계정 레벨로는 잠그지 않는다.
    /// 포인트는 저장하지 않고 레벨에서 센다 — 레벨이 오르는 것이 곧 포인트를 쓰는 것이다.
    /// </summary>
    public void TryLearnTrait(int userTraitTid, DateTime now)
    {
        if (!_traitCatalog.TryGet(userTraitTid, out var trait))
        {
            Reject(EResultCode.InvalidUserTraitTID, "없는 TID", 0);
            return;
        }

        var current = GetTraitLevel(userTraitTid);
        var next    = current + 1;
        if (next > trait.MaxLevel)
        {
            Reject(EResultCode.TraitMaxLevel, $"최대 레벨 {trait.MaxLevel}", current);
            return;
        }

        foreach (var required in trait.RequiredTraitTIDs)
        {
            if (_traitCatalog.TryGet(required, out var pre) && GetTraitLevel(required) < pre.MaxLevel)
            {
                Reject(EResultCode.TraitPrerequisite, $"앞 노드 {required} Lv{GetTraitLevel(required)} < {pre.MaxLevel}", current);
                return;
            }
        }

        var points = GetBuildingPoints(trait.BuildingTID);
        if (points < trait.TraitPoint)
        {
            Reject(EResultCode.NotEnoughTraitPoint, $"건물 {trait.BuildingTID} 포인트 {points} < {trait.TraitPoint}", current);
            return;
        }

        // 속도·산출량·경험치는 판정에 붙는다 — 레벨을 바꾸기 전에 정산해야 이전 구간에 소급되지 않는다.
        if (IsSettledEffect(trait.EffectType))
        {
            SettleWorkStation(now);
        }

        _traitLevels[userTraitTid] = next;
        PostDBTask(new SaveUserTraitRepository(this, userTraitTid, next));
        ServerLog.Info("특성", $"Lv{next} Uid={Uid} UserTraitTID={userTraitTid}");

        if (trait.EffectType is UserTraitEffect.SpeedAdd or UserTraitEffect.BoostSpeedAdd)
        {
            RefreshWorkStationSpeed(now);
        }

        Send(new S_UserTraitLearnResponse { Result = EResultCode.Ok, UserTraitTID = userTraitTid, Level = next });
        return;

        void Reject(EResultCode code, string reason, int level)
        {
            ServerLog.Warn("특성", $"거절 — {reason}. Uid={Uid} UserTraitTID={userTraitTid}");
            Send(new S_UserTraitLearnResponse { Result = code, UserTraitTID = userTraitTid, Level = level });
        }
    }

    /// <summary>선행·포인트 없이 특성 레벨을 정한다(치트 · 망각의 묘약). 특성마다 기본~최대 레벨로 자르고, 바뀐 개수를 돌려준다.</summary>
    private int SetTraitLevels(IReadOnlyList<UserTraitTableRow> traits, int level, DateTime now, string reason = "치트")
    {
        var changes = traits
            .Select(trait => (Trait: trait, Next: Math.Clamp(level, trait.BaseLevel, trait.MaxLevel)))
            .Where(c => c.Next != GetTraitLevel(c.Trait.UserTraitTID))
            .ToList();

        // 정상 경로(TryLearnTrait)와 같다 — 레벨을 바꾸기 전에 정산해야 이전 구간에 소급되지 않는다.
        if (changes.Any(c => IsSettledEffect(c.Trait.EffectType)))
        {
            SettleWorkStation(now);
        }

        foreach (var (trait, next) in changes)
        {
            if (next == trait.BaseLevel)
            {
                _traitLevels.Remove(trait.UserTraitTID);
            }
            else
            {
                _traitLevels[trait.UserTraitTID] = next;
            }

            PostDBTask(new SaveUserTraitRepository(this, trait.UserTraitTID, next));
            ServerLog.Info("특성", $"{reason} Lv{next} Uid={Uid} UserTraitTID={trait.UserTraitTID}");
        }

        if (changes.Any(c => c.Trait.EffectType is UserTraitEffect.SpeedAdd or UserTraitEffect.BoostSpeedAdd))
        {
            ApplyWorkStationSpeed(notify: true);
        }

        // 여러 특성이 한꺼번에 바뀌고 내려가기도 해서 Learn 응답 대신 스냅샷 전체를 보낸다.
        if (changes.Count > 0)
        {
            SendTraitList();
        }

        return changes.Count;
    }

    /// <summary>속도 특성의 가산 합(천분율). 대상 산업이 <c>None</c>이면 전 산업에 붙는다.</summary>
    public int GetTraitSpeedAdd(IndustryType industry) => SumTraitEffect(_traitCatalog.SpeedAdds, industry);

    /// <summary>산출량 특성의 가산 합(천분율). 공통(<c>None</c>)과 그 산업을 더한다.</summary>
    public int GetTraitYieldAdd(IndustryType industry) => SumTraitEffect(_traitCatalog.YieldAdds, industry);

    /// <summary>산업 구분이 없는 효과의 합 — 캐릭터 경험치(‰) · 레이드 체력·공격력(‰) · 물약 주머니(개).</summary>
    public int GetTraitEffect(UserTraitEffect effect) => SumTraitEffect(_traitCatalog.OfEffect(effect), IndustryType.None);

    /// <summary>숙소 물약 주머니 — 한 전투 최대 물약 사용 횟수에 더하는 개수(T-224). 물약(T-221)이 이 값을 읽는다.</summary>
    public int RaidPotionCapBonus => GetTraitEffect(UserTraitEffect.RaidPotionCapAdd);

    // 판정에 붙는 효과 — 레벨을 바꾸기 전에 정산해야 이전 구간에 소급되지 않는다. 부스트는 켜져 있을 때만 붙는다.
    private static bool IsSettledEffect(UserTraitEffect effect)
        => effect is UserTraitEffect.SpeedAdd or UserTraitEffect.YieldAdd or UserTraitEffect.CharacterExpAdd
                  or UserTraitEffect.BoostSpeedAdd or UserTraitEffect.BoostYieldAdd or UserTraitEffect.BoostExpAdd;

    /// <summary>그 효과의 노드를 모두 최대 레벨까지 찍었을 때의 합.</summary>
    private int GetMaxTraitEffect(UserTraitEffect effect)
        => _traitCatalog.OfEffect(effect).Sum(trait => TraitEffectAt(trait, trait.MaxLevel));

    private int SumTraitEffect(IReadOnlyList<UserTraitTableRow> traits, IndustryType industry)
    {
        var sum = 0;
        foreach (var trait in traits)
        {
            if (trait.Industry == IndustryType.None || trait.Industry == industry)
            {
                sum += TraitEffectAt(trait, GetTraitLevel(trait.UserTraitTID));
            }
        }

        return sum;
    }

    // 레벨별 값이 있으면 그 레벨의 누적값, 없으면 레벨당 효과 × (지금 레벨 − 기본 레벨).
    private static int TraitEffectAt(UserTraitTableRow trait, int level)
    {
        var gained = level - trait.BaseLevel;
        if (gained <= 0)
        {
            return 0;
        }

        return trait.LevelValues.Length > 0 ? trait.LevelValues[gained - 1] : trait.EffectValue * gained;
    }
}
