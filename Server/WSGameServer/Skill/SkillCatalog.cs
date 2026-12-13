using GameData;
using MikaUtils;

namespace WSGameServer;

/// <summary>쿨타임마다 쓰는 피해 스킬. 피해 = 쓰는 쪽 공격력 × <paramref name="DamagePermille"/>, 대상은 상대 편 기준.</summary>
public readonly record struct ActiveSkill(int SkillTid, SkillTarget Target, int DamagePermille, int CooldownMs);

/// <summary>
/// 공용 스킬 — <c>SkillTable</c>(정의) + <c>SkillOwnerTable</c>(누가 가졌나)을 보유자별로 묶는다(T-228).
/// 보스 · 캐릭터 · 별 · 장비가 같은 스킬을 가질 수 있다. 잘못된 행은 기동 때 예외로 막는다.
/// </summary>
public sealed class SkillCatalog : Singleton<SkillCatalog>
{
    private Dictionary<(SkillOwnerType, int), IReadOnlyList<ActiveSkill>> _actives = new();
    private Dictionary<(SkillOwnerType, int), int> _lifeSteals = new();

    public void LoadAll() => Load(GameTable.SkillTable.All, GameTable.SkillOwnerTable.All);

    public void Load(IEnumerable<SkillTableRow> skillRows, IEnumerable<SkillOwnerTableRow> ownerRows)
    {
        var skills = skillRows.ToDictionary(row => row.SkillTID);
        foreach (var skill in skills.Values)
        {
            Validate(skill);
        }

        var actives = new Dictionary<(SkillOwnerType, int), List<ActiveSkill>>();
        var lifeSteals = new Dictionary<(SkillOwnerType, int), int>();
        foreach (var owner in ownerRows.OrderBy(row => row.SkillOwnerTID))
        {
            if (!OwnerExists(owner.OwnerType, owner.OwnerTID) || !skills.TryGetValue(owner.SkillTID, out var skill))
            {
                throw new InvalidOperationException($"스킬 보유자가 잘못됐습니다. SkillOwnerTID={owner.SkillOwnerTID}");
            }

            var key = (owner.OwnerType, owner.OwnerTID);
            if (skill.Kind == SkillKind.Active)
            {
                if (!actives.TryGetValue(key, out var list))
                {
                    actives[key] = list = [];
                }

                list.Add(new ActiveSkill(skill.SkillTID, skill.Target, skill.ValuePermille, skill.CooldownMs));
                continue;
            }

            lifeSteals[key] = lifeSteals.GetValueOrDefault(key) + skill.ValuePermille;
        }

        _actives = actives.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<ActiveSkill>)pair.Value.ToArray());
        _lifeSteals = lifeSteals;
    }

    public IReadOnlyList<ActiveSkill> ActiveSkillsOf(SkillOwnerType type, int ownerTid)
        => _actives.GetValueOrDefault((type, ownerTid), []);

    /// <summary>그 보유자가 가진 흡혈 패시브의 합(‰).</summary>
    public int LifeStealOf(SkillOwnerType type, int ownerTid) => _lifeSteals.GetValueOrDefault((type, ownerTid));

    // 액티브 = 피해 · 대상 · 쿨타임 / 패시브 = 흡혈 · 대상 없음 · 쿨타임 0
    private static void Validate(SkillTableRow skill)
    {
        bool valid = skill.Kind switch
        {
            SkillKind.Active => skill.Effect == SkillEffect.Damage && skill.Target is SkillTarget.All or SkillTarget.Front or SkillTarget.Back &&
                                skill.CooldownMs > 0 && skill.ValuePermille > 0,
            SkillKind.Passive => skill.Effect == SkillEffect.LifeSteal && skill.Target == SkillTarget.None && skill.CooldownMs == 0 &&
                                 skill.ValuePermille > 0,
            _ => false,
        };

        if (!valid)
        {
            throw new InvalidOperationException($"스킬 행이 잘못됐습니다. SkillTID={skill.SkillTID}");
        }
    }

    private static bool OwnerExists(SkillOwnerType type, int ownerTid) => type switch
    {
        SkillOwnerType.RaidBoss => GameTable.RaidBossTable.Contains(ownerTid),
        SkillOwnerType.Character => GameTable.CharacterTable.Contains(ownerTid),
        SkillOwnerType.Star => GameTable.CharacterStarTable.Contains(ownerTid),
        SkillOwnerType.Equip => GameTable.EquipTable.Contains(ownerTid),
        _ => false,
    };
}
