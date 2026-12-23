using GameData;
using MikaProtocol;

// 레이드 능력치 하나 — 공격력 · 체력 · 공격 주기(ms).
public readonly struct RaidStat
{
    public readonly int Attack;
    public readonly int Health;
    public readonly int AttackIntervalMs;

    public RaidStat(int attack, int health, int attackIntervalMs)
    {
        Attack           = attack;
        Health           = health;
        AttackIntervalMs = attackIntervalMs;
    }

    // 초당 피해 — 공격력 ÷ 주기. 주기를 모르면 0.
    public float DamagePerSecond => AttackIntervalMs > 0 ? Attack * 1000f / AttackIntervalMs : 0f;
}

// 캐릭터의 레이드 능력치를 **보여 주려고** 계산한다 — 편성 화면이 쓴다. 전투 판정은 서버가 한다.
//
// ⚠️ 서버 'User.Raid.cs'의 'BuildRaidFighterStats'와 같은 식이다 — 서버가 바꾸면 여기도 바꾼다. 어긋나면 편성 화면의 숫자와 전투가 다르다.
//   (캐릭터 + 레벨 + 별) × (1000 + 인챈트 %합 + 숙소 특성) ÷ 1000 (버림) + 장비 · 인챈트 고정값
// ※ 수치는 전부 'RaidStatTable'에 있다 — 행이 없으면 0이다(능력치를 주지 않는 것).
public static class RaidStats
{
    private const int PermilleBase = 1000;

    // 이 캐릭터의 지금 능력치. 모르는 캐릭터면 전부 0.
    public static RaidStat Of(PlayerDataModel data, long characterId)
    {
        CharacterInfo? character = data.FindCharacter(characterId);

        if (character == null || !GameTable.CharacterTable.TryGet(character.CharacterTid, out CharacterTableRow row))
        {
            return default;
        }

        int attackFlat    = 0;
        int healthFlat    = 0;

        // 숙소의 레이드 특성은 편성 전원의 공격력과 체력에 같게 붙는다(T-224)
        int attackPercent = data.GetTraitEffectSum(UserTraitEffect.RaidStatAdd, EIndustryType.None);
        int healthPercent = attackPercent;

        foreach (EquipInfo equip in data.Equips)
        {
            if (equip.EquippedCharacterId != characterId)
            {
                continue;
            }

            attackFlat += ValueOf(RaidStatSource.Equip, equip.EquipTid, RaidStatType.Attack);
            healthFlat += ValueOf(RaidStatSource.Equip, equip.EquipTid, RaidStatType.Health);

            foreach (int optionTid in equip.EnchantOptions)
            {
                if (!GameDataLoader.TryGetEnchantOption(optionTid, out EnchantOptionTableRow option))
                {
                    continue;
                }

                switch (option.OptionType)
                {
                    case EnchantOptionType.AttackFlat:
                        attackFlat += option.Value;
                        break;

                    case EnchantOptionType.HealthFlat:
                        healthFlat += option.Value;
                        break;

                    case EnchantOptionType.AttackPercent:
                        attackPercent += option.Value;
                        break;

                    case EnchantOptionType.HealthPercent:
                        healthPercent += option.Value;
                        break;
                }
            }
        }

        return new RaidStat(Total(character, RaidStatType.Attack, attackPercent, attackFlat),
                            Total(character, RaidStatType.Health, healthPercent, healthFlat),
                            row.AttackIntervalMs);
    }

    // 기본값(캐릭터 + 레벨 + 별)에 퍼센트를 곱하고 고정값을 더한다.
    private static int Total(CharacterInfo character, RaidStatType type, int percent, int flat)
    {
        long basis = (long)ValueOf(RaidStatSource.Character, character.CharacterTid, type)
                   + ValueOf(RaidStatSource.Level, character.Level, type)
                   + ValueOf(RaidStatSource.Star, character.Star, type);

        return (int)(basis * (PermilleBase + percent) / PermilleBase + flat);
    }

    // 장비 하나가 주는 레이드 고정 능력치 — 장비 툴팁이 쓴다(#219). 인챈트 옵션은 빼고 장비 표 값만이다.
    public static (int Attack, int Health) OfEquip(int equipTid)
        => (ValueOf(RaidStatSource.Equip, equipTid, RaidStatType.Attack),
            ValueOf(RaidStatSource.Equip, equipTid, RaidStatType.Health));

    // 능력치 표의 값 하나. 없으면 0.
    // ※ 표를 훑는다 — 사전을 만들어 두지 않는다. 편성 창을 그릴 때(사람이 누를 때)만 부른다.
    private static int ValueOf(RaidStatSource source, int sourceTid, RaidStatType type)
    {
        foreach (RaidStatTableRow row in GameTable.RaidStatTable.All)
        {
            if (row.Source == source && row.SourceTID == sourceTid && row.StatType == type)
            {
                return row.Value;
            }
        }

        return 0;
    }
}
