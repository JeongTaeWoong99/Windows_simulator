using System.Text.Json;
using GameData;
using MikaProtocol;

namespace WSGameServer;

public partial class User
{
    private readonly RaidCatalog _raids;
    private RaidProfile? _raid;
    private bool _raidBusy;

    private void InitializeRaid(DateTime now) => RefreshRaidUnlocks(now, notify: false);

    // 조건(숙소 레벨 · 계정 레벨 · 선행)이 바뀌는 곳마다 부른다 — 로그인 · 계정 레벨업 · 건물 레벨업.
    // 레이드 자체(첫 보스)가 열린 뒤에야 티켓 프로필을 만든다(T-222).
    private void RefreshRaidUnlocks(DateTime now, bool notify)
    {
        GrantReachedRaidUnlocks(now, notify);
        EnsureRaidProfile(now);
    }

    private void EnsureRaidProfile(DateTime now)
    {
        if (_raids.StartingBoss is not { } boss || !IsUnlocked(boss.UnlockTID))
        {
            return;
        }

        var tickets = _raid?.Tickets.Recharge(new DateTimeOffset(now, TimeSpan.Zero), RaidTicketCap)
                      ?? RaidTicketState.FirstUnlock(new DateTimeOffset(now, TimeSpan.Zero), RaidTicketCap);
        if (_raid?.Tickets != tickets)
        {
            var profile = new RaidProfile(tickets, _raid?.PartyCharacterIds ?? []);
            _raid = profile;
            SaveRaidProfile(profile);
        }
    }

    // 비용 없는 레이드 해금은 조건을 채우면 서버가 연다(T-222 · T-223) — 목록이 해금한 보스만 보내 클라가 열 길이 없다.
    private void GrantReachedRaidUnlocks(DateTime now, bool notify)
    {
        foreach (var boss in _raids.Bosses.OrderBy(boss => boss.Level).ThenBy(boss => boss.RaidBossTID))
        {
            if (!_unlockCatalog.TryGetUnlock(boss.UnlockTID, out var row) || row.Gold > 0 || row.ItemTIDs.Length > 0)
            {
                continue;
            }

            if (CheckUnlockConditions(boss.UnlockTID, row).Code == EResultCode.Ok)
            {
                ApplyUnlock(boss.UnlockTID, now, notify);
            }
        }
    }

    /// <summary>레이드 티켓 매일 충전 상한 — 기본 + 관리소 노드(T-240). 레이드권은 이 상한을 넘겨 쌓인다.</summary>
    public int RaidTicketCap => (int)Constants.RaidTicketBaseCap + GetTraitEffect(UserTraitEffect.RaidTicketCapAdd);

    public void SendRaidStatus(DateTime now)
    {
        var raid = _raid;
        var tickets = raid?.Tickets.Recharge(new DateTimeOffset(now, TimeSpan.Zero), RaidTicketCap);
        Send(new S_RaidStatusResponse
        {
            Result = EResultCode.Ok,
            Unlocked = raid is not null,
            TicketCount = tickets?.Count ?? 0,
            NextRechargeUnixMs = tickets?.NextRechargeAt.ToUnixTimeMilliseconds() ?? 0,
            TicketCap = RaidTicketCap,
            PartyCharacterIds = raid?.PartyCharacterIds.ToList() ?? [],
            Bosses = _raids.Bosses.Where(boss => IsUnlocked(boss.UnlockTID)).OrderBy(boss => boss.Level)
                .ThenBy(boss => boss.RaidBossTID).Select(boss => new RaidBossInfo
                {
                    BossTID = boss.RaidBossTID, Name = boss.Name, Level = boss.Level,
                    Attack = boss.Attack, Health = boss.Health, AttackIntervalMs = boss.AttackIntervalMs,
                }).ToList(),
        });
    }

    public void SaveRaidParty(IReadOnlyList<long>? characterIds, DateTime now)
    {
        if (_raid is not { } raid)
        {
            Reply(EResultCode.UnlockLocked);
            return;
        }

        if (_raidBusy)
        {
            Reply(EResultCode.RaidInProgress);
            return;
        }

        var error = ValidateRaidParty(characterIds);
        if (error != EResultCode.Ok)
        {
            Reply(error);
            return;
        }

        var updated = new RaidProfile(raid.Tickets.Recharge(new DateTimeOffset(now, TimeSpan.Zero), RaidTicketCap), characterIds!.ToArray());
        _raidBusy = true;
        SaveRaidProfile(updated, () =>
        {
            _raid = updated;
            _raidBusy = false;
            Reply(EResultCode.Ok);
        });

        void Reply(EResultCode result)
        {
            Send(new S_RaidSavePartyResponse { Result = result, CharacterIds = _raid?.PartyCharacterIds.ToList() ?? [] });
        }
    }

    private EResultCode ValidateRaidParty(IReadOnlyList<long>? characterIds)
    {
        if (characterIds is null || characterIds.Count is < 1 or > 3 ||
            characterIds.Distinct().Count() != characterIds.Count)
        {
            return EResultCode.InvalidRaidParty;
        }

        foreach (long id in characterIds)
        {
            if (!TryGetCharacter(id, out _))
            {
                return EResultCode.CharacterNotOwned;
            }

            if (WorkStation.Slots.Any(slot => slot.CharacterId == id))
            {
                return EResultCode.RaidCharacterBusy;
            }
        }

        return EResultCode.Ok;
    }

    // 레이드권 — 티켓을 EffectValue × 개수만큼 더한다. 최대치를 넘겨 쌓인다(T-217).
    private void UseRaidTicket(ItemUseTableRow use, int count, DateTime now)
    {
        if (_raid is not { } raid)
        {
            RejectUse(use.ItemTID, EResultCode.UnlockLocked, "레이드 미해금");
            return;
        }

        // 도전 결과가 저장되면 그때의 티켓으로 덮어쓴다 — 그 사이에 더한 몫이 사라진다.
        if (_raidBusy)
        {
            RejectUse(use.ItemTID, EResultCode.RaidInProgress, "레이드 진행 중");
            return;
        }

        if (!TryConsumeItems(new Dictionary<int, int> { [use.ItemTID] = count }, out var consumed))
        {
            RejectUse(use.ItemTID, EResultCode.NotEnoughItem, "차감 실패");
            return;
        }

        var tickets = raid.Tickets.Recharge(new DateTimeOffset(now, TimeSpan.Zero), RaidTicketCap).AddFromItem(use.EffectValue * count);
        var updated = raid with { Tickets = tickets };
        _raid = updated;
        SaveRaidProfile(updated);
        ReplyUsed(use.ItemTID, count, consumed);
        SendRaidStatus(now);
    }

    private void SaveRaidProfile(RaidProfile profile, Action? afterSave = null)
    {
        long userId = Uid;
        PostDBTask(new RaidRequestRepository<bool>(this, async connection =>
        {
            await RaidDb.SaveAsync(connection, userId, profile);
            return true;
        }, _ => afterSave?.Invoke()));
    }

    public void ChallengeRaid(int bossTid, Guid requestId, DateTime now, IReadOnlyList<RaidPotionInfo>? potions = null)
    {
        if (requestId == Guid.Empty)
        {
            SendRaidFailure(EResultCode.InvalidRaidRequestId, bossTid, requestId);
            return;
        }

        if (_raidBusy)
        {
            SendRaidFailure(EResultCode.RaidInProgress, bossTid, requestId);
            return;
        }

        _raidBusy = true;
        long userId = Uid;
        string requestKey = requestId.ToString("N");
        PostDBTask(new RaidRequestRepository<string?>(this,
            connection => RaidDb.FindAttemptAsync(connection, userId, requestKey), json =>
            {
                if (json is null)
                {
                    ResolveRaidChallenge(bossTid, requestId, requestKey, potions ?? [], now);
                    return;
                }

                _raidBusy = false;
                var prior = JsonSerializer.Deserialize<S_RaidChallengeResponse>(json)
                    ?? throw new InvalidOperationException("저장된 레이드 결과를 읽지 못했습니다.");
                if (prior.BossTID != bossTid)
                {
                    SendRaidFailure(EResultCode.InvalidRaidRequestId, bossTid, requestId);
                    return;
                }

                Send(prior);
            }));
    }

    private void ResolveRaidChallenge(int bossTid, Guid requestId, string requestKey, IReadOnlyList<RaidPotionInfo> potions, DateTime now)
    {
        if (!_raids.TryGetBoss(bossTid, out var boss))
        {
            Reject(EResultCode.InvalidRaidBossTID);
            return;
        }

        if (_raid is not { } raid || !IsUnlocked(boss.UnlockTID))
        {
            Reject(EResultCode.UnlockLocked);
            return;
        }

        var tickets = raid.Tickets.Recharge(new DateTimeOffset(now, TimeSpan.Zero), RaidTicketCap);
        if (tickets.Count == 0)
        {
            Reject(EResultCode.NotEnoughRaidTicket);
            return;
        }

        var error = ValidateRaidParty(raid.PartyCharacterIds);
        if (error != EResultCode.Ok)
        {
            Reject(error);
            return;
        }

        var (potionError, plan) = BuildRaidPotionPlan(potions);
        if (potionError != EResultCode.Ok)
        {
            Reject(potionError);
            return;
        }

        var fighterStats = raid.PartyCharacterIds.Select(id =>
        {
            TryGetCharacter(id, out var character);
            return BuildRaidFighter(character);
        }).ToArray();
        var battle = RaidBattleSimulator.Simulate(fighterStats, _raids.BossFighter(boss), _raids.RollSkillFirstUseMs(), plan);
        bool won = battle.Outcome == RaidBattleOutcome.Victory;
        if (won && !HasMailboxRoom)
        {
            Reject(EResultCode.StorageFull);
            return;
        }

        // 마신 물약은 승패와 무관하게 빠진다. 저장이 실패하면 아래에서 돌려준다.
        var consumed = new List<ItemChangeInfo>();
        if (battle.UsedPotions.Count > 0 && !TryConsumeItems(battle.UsedPotions, out consumed))
        {
            Reject(EResultCode.NotEnoughItem);
            return;
        }

        MailAttachment? reward = null;
        if (won)
        {

            tickets = tickets.ConsumeAfterVictory();
            reward = new MailAttachment(0, [(boss.RewardBoxItemTID, 1)], [], []);
            // 우편·티켓·결과를 함께 저장하는 동안 다른 넘침 우편이 이 자리를 쓰지 않게 한다.
            _pendingOverflowMails++;
        }

        var updated = raid with { Tickets = tickets };
        var response = new S_RaidChallengeResponse
        {
            Result = EResultCode.Ok, RequestId = requestId, BossTID = bossTid,
            Outcome = battle.Outcome switch
            {
                RaidBattleOutcome.Victory => ERaidBattleOutcome.Victory,
                RaidBattleOutcome.PartyDefeated => ERaidBattleOutcome.PartyDefeated,
                _ => ERaidBattleOutcome.TimeLimitReached,
            },
            DurationMs = battle.DurationMs, BossInitialHealth = boss.Health,
            BossRemainingHealth = battle.RemainingBossHealth, TicketCount = tickets.Count,
            RewardBoxItemTID = won ? boss.RewardBoxItemTID : 0, StoredInMail = won,
            Party = raid.PartyCharacterIds.Select((id, index) => new RaidParticipantInfo
            {
                CharacterId = id, InitialHealth = fighterStats[index].MaxHealth,
                RemainingHealth = battle.RemainingPartyHealth[index],
            }).ToList(),
            Hits = battle.Hits.Select(hit => new RaidHitInfo
            {
                ElapsedMs = hit.ElapsedMs, AttackerIndex = hit.AttackerIndex, TargetIndex = hit.TargetIndex,
                Damage = hit.Damage, TargetHealth = hit.TargetHealth, SkillTID = hit.SkillTid, AttackerHeal = hit.AttackerHeal,
            }).ToList(),
            PotionUses = battle.PotionUses.Select(use => new RaidPotionUseInfo
            {
                ElapsedMs = use.ElapsedMs, TargetIndex = use.TargetIndex, ItemTID = use.ItemTid,
                Heal = use.Heal, TargetHealth = use.TargetHealth,
            }).ToList(),
        };

        string json = JsonSerializer.Serialize(response);
        long userId = Uid;
        PostDBTask(new RaidRequestRepository<(UserMailRow? Mail, bool Full)>(this,
            async connection =>
            {
                try
                {
                    var mail = await RaidDb.CommitAttemptAsync(connection, userId, updated, requestKey, json, reward, now);
                    return (mail, false);
                }
                catch (RaidMailboxFullException)
                {
                    return (null, true);
                }
            }, stored =>
            {
                _raidBusy = false;
                if (stored.Full)
                {
                    _pendingOverflowMails--;
                    RefundRaidPotions(battle.UsedPotions, consumed);
                    SendRaidFailure(EResultCode.StorageFull, bossTid, requestId);
                    return;
                }

                _raid = updated;
                if (consumed.Count > 0)
                {
                    Send(new S_UpdateItemResponse { Result = EResultCode.Ok, ItemChangeInfos = consumed });
                }

                if (stored.Mail is not null)
                {
                    OnOverflowMailStored(stored.Mail);
                }
                Send(response);
            }));

        void Reject(EResultCode result)
        {
            _raidBusy = false;
            SendRaidFailure(result, bossTid, requestId);
        }
    }

    // 티켓·해금·보상 없이 저장된 편성으로 계산만 한다. 스킬 TID를 주면 보스 데이터의 스킬 대신 그것만 쓴다.
    private (EResultCode, string) CheatSimulateRaid(long bossTid, long skillTid)
    {
        if (!_raids.TryGetBoss((int)bossTid, out var boss))
        {
            return (EResultCode.InvalidRaidBossTID, $"없는 보스 {bossTid}");
        }

        var bossFighter = _raids.BossFighter(boss);
        if (skillTid != 0)
        {
            if (!GameTable.SkillTable.TryGet((int)skillTid, out var row) || row.Kind != SkillKind.Active)
            {
                return (EResultCode.InvalidCheatArgs, $"없는 액티브 스킬 {skillTid}");
            }

            bossFighter = bossFighter with { Skills = [new ActiveSkill(row.SkillTID, row.Target, row.ValuePermille, row.CooldownMs)] };
        }

        var partyIds = _raid?.PartyCharacterIds ?? [];
        var error = ValidateRaidParty(partyIds);
        if (error != EResultCode.Ok)
        {
            return (error, "저장된 편성이 없거나 잘못됨");
        }

        var party = partyIds.Select(id =>
        {
            TryGetCharacter(id, out var character);
            return BuildRaidFighter(character);
        }).ToArray();
        int firstUseMs = _raids.RollSkillFirstUseMs();
        var battle = RaidBattleSimulator.Simulate(party, bossFighter, firstUseMs);
        int skillHits = battle.Hits.Count(hit => hit.SkillTid != 0);
        return (EResultCode.Ok, $"결과={battle.Outcome} 시간={battle.DurationMs}ms 첫스킬={firstUseMs}ms " +
                                $"타격={battle.Hits.Count} 스킬타격={skillHits} " +
                                $"남은체력={string.Join(',', battle.RemainingPartyHealth)} 보스={battle.RemainingBossHealth}");
    }

    /// <summary>물약 자동 사용 기준(‰) — 기본 + 숙소 「물약 사용 기준」 + 도감 아티팩트(T-221).</summary>
    public int RaidPotionThresholdPermille =>
        (int)Constants.RaidPotionThresholdPermille + GetTraitEffect(UserTraitEffect.RaidPotionThresholdAdd)
        + GetArtifactEffect(UserTraitEffect.RaidPotionThresholdAdd, IndustryType.None);

    /// <summary>한 전투에 가져갈 수 있는 물약 합계 — 기본 + 숙소 물약 주머니(T-221 · T-224).</summary>
    public int RaidPotionCap => (int)Constants.RaidPotionBaseCap + RaidPotionCapBonus;

    // 가져갈 물약을 검사해 주머니를 만든다. 아무것도 빼지 않는다 — 마신 만큼은 전투 뒤에 뺀다.
    private (EResultCode Error, RaidPotionPlan? Plan) BuildRaidPotionPlan(IReadOnlyList<RaidPotionInfo> potions)
    {
        var pouch = new List<RaidPotion>();
        var total = 0;
        foreach (var potion in potions)
        {
            bool isPotion = _itemUses.TryGet(potion.ItemTID, out var use) && use.UseEffect == ItemUseEffect.RaidHeal;
            if (!isPotion || potion.Count < 1 || pouch.Any(p => p.ItemTid == potion.ItemTID))
            {
                return (EResultCode.InvalidRaidPotion, null);
            }

            if (GetItemCount(potion.ItemTID) < potion.Count)
            {
                return (EResultCode.NotEnoughItem, null);
            }

            total += potion.Count;
            pouch.Add(new RaidPotion(potion.ItemTID, use.EffectValue, potion.Count));
        }

        if (total > RaidPotionCap)
        {
            return (EResultCode.RaidPotionOverCap, null);
        }

        return (EResultCode.Ok, new RaidPotionPlan(pouch, RaidPotionThresholdPermille));
    }

    // 우편함이 막혀 도전이 취소됐다 — 뺀 물약을 돌려주고 칸 상태를 함께 알린다.
    private void RefundRaidPotions(IReadOnlyDictionary<int, int> used, List<ItemChangeInfo> consumed)
    {
        if (used.Count == 0)
        {
            return;
        }

        var changes = new List<ItemChangeInfo>(consumed);
        foreach (var (itemTid, count) in used)
        {
            changes.AddRange(GainItem(itemTid, count));
        }

        Send(new S_UpdateItemResponse { Result = EResultCode.Ok, ItemChangeInfos = changes });
    }

    private void SendRaidFailure(EResultCode result, int bossTid, Guid requestId)
    {
        Send(new S_RaidChallengeResponse { Result = result, BossTID = bossTid, RequestId = requestId });
    }

    // 캐릭터 전투원 — 스탯 + 캐릭터 · 별 · 착용 장비가 가진 스킬(T-228). 스킬 순서는 캐릭터 → 별 → 장비(착용 순).
    private RaidFighter BuildRaidFighter(Character character)
    {
        var attackFlat = 0;
        var healthFlat = 0;
        // 숙소 레이드 노드는 편성 전원의 배율 합에 같게 붙는다(T-224) — 장비 고정값에는 붙지 않는다.
        var attackPercent = GetTraitEffect(UserTraitEffect.RaidStatAdd);
        var healthPercent = attackPercent;
        int stars = StarOf(character);
        var skills = new List<ActiveSkill>(_raids.Skills.ActiveSkillsOf(SkillOwnerType.Character, character.Tid));
        skills.AddRange(_raids.Skills.ActiveSkillsOf(SkillOwnerType.Star, stars));
        int lifeSteal = _raids.Skills.LifeStealOf(SkillOwnerType.Character, character.Tid) +
                        _raids.Skills.LifeStealOf(SkillOwnerType.Star, stars);
        foreach (var ((characterId, _), equip) in _worn)
        {
            if (characterId != character.Id)
            {
                continue;
            }

            skills.AddRange(_raids.Skills.ActiveSkillsOf(SkillOwnerType.Equip, equip.Tid));
            lifeSteal += _raids.Skills.LifeStealOf(SkillOwnerType.Equip, equip.Tid);

            attackFlat += _raids.StatOf(RaidStatSource.Equip, equip.Tid, RaidStatType.Attack);
            healthFlat += _raids.StatOf(RaidStatSource.Equip, equip.Tid, RaidStatType.Health);
            foreach (var option in equip.EnchantOptions)
            {
                switch (option.OptionType)
                {
                    case EnchantOptionType.AttackFlat: attackFlat += option.Value; break;
                    case EnchantOptionType.HealthFlat: healthFlat += option.Value; break;
                    case EnchantOptionType.AttackPercent: attackPercent += option.Value; break;
                    case EnchantOptionType.HealthPercent: healthPercent += option.Value; break;
                }
            }
        }

        return new RaidFighter(CalculateStat(RaidStatType.Attack, attackPercent, attackFlat),
                               CalculateStat(RaidStatType.Health, healthPercent, healthFlat),
                               character.Row.AttackIntervalMs)
        {
            Skills = skills,
            LifeStealPermille = lifeSteal,
        };

        int CalculateStat(RaidStatType statType, int percent, int flat)
        {
            return RaidStatCalculator.Calculate(_raids.StatOf(RaidStatSource.Character, character.Tid, statType),
                                                _raids.StatOf(RaidStatSource.Level, character.Level, statType),
                                                _raids.StatOf(RaidStatSource.Star, stars, statType), percent, flat);
        }
    }
}
