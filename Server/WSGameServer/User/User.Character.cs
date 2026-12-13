using GameData;
using MikaProtocol;

namespace WSGameServer;

public partial class User
{
    /// <summary>
    /// 신규 유저에게 지급하는 시작 캐릭터. 2~1000번은 예약 대역이고 일반 캐릭터는 1001부터다.
    /// <b>전 산업 적성이 1 이상인 캐릭터여야 한다</b> — 적성 0인 산업은 배치가 막히므로,
    /// 시작 캐릭터에 0이 섞이면 신규 유저는 그 산업을 아예 시작하지 못한다.
    /// </summary>
    public static int DefaultCharacterTid => (int)Constants.DefaultCharacterTid;

    /// <summary>
    /// 유저가 소유한 캐릭터 개체들. 키는 <b>개체 PK</b>(<c>t_character.character_id</c>)이며 TID가 아니다.
    /// 같은 캐릭터를 여러 장 가질 수 있으므로 TID로는 유일하게 못 찾는다.
    /// </summary>
    private readonly Dictionary<long, Character> _characters = new();

    public IReadOnlyCollection<Character> Characters => _characters.Values;

    /// <summary>DB에서 읽은 캐릭터 Row를 도메인으로 변환해 적재한다(로그인 시 1회).</summary>
    public void LoadCharacters(IReadOnlyList<CharacterRow> rows)
    {
        _characters.Clear();
        _warehouseCharacters.Clear();
        foreach (var r in rows)
        {
            // 테이블에 없는 TID는 건너뛴다. 여기서 예외를 던지면 데이터 한 줄 때문에 로그인이 막힌다.
            if (!GameTable.CharacterTable.TryGet(r.character_tid, out var row))
            {
                ServerLog.Warn("로그인", $"CharacterTable에 없는 TID, 건너뜀: {r.character_tid} (개체 {r.character_id})");
                continue;
            }

            var target = r.container == (int)EContainer.Warehouse ? _warehouseCharacters : _characters;
            target[r.character_id] = new Character(r.character_id, row, r.level, r.exp, r.condense_count) { Slot = r.slot, IsLocked = r.is_locked != 0 };
        }
    }

    /// <summary>
    /// 가챠로 뽑은 캐릭터를 지급한다. 개체 PK는 DB가 발급하므로 결과는
    /// <see cref="OnCharactersGranted"/>로 돌아온다. <b>같은 TID가 여러 번 들어와도 된다</b> —
    /// 중복은 개체를 늘리는 것으로 처리한다(캐릭터 기획 1.1).
    /// </summary>
    public void GrantGachaCharacters(IReadOnlyList<int> characterTids)
    {
        GrantCharacters(characterTids, EContainer.Inventory);
    }

    /// <summary>가챠와 같은 지급을 보관함을 골라 한다. 남은 칸 검사는 부른 쪽이 한다.</summary>
    public void GrantCharacters(IReadOnlyList<int> characterTids, EContainer container)
    {
        var slots = ReserveCharacterSlots(characterTids.Count, container);
        PostDBTask(new GrantCharacterRepository(this, characterTids, slots, CharacterGrantReason.Gacha, container));
    }

    /// <summary>캐릭터 탭의 첫 빈 칸. 지급 대기 중인 칸도 찬 것으로 본다.</summary>
    public int NextFreeCharacterSlot(EContainer container = EContainer.Inventory)
    {
        return StorageSlots.FirstFree(CharactersOf(container).Values.Select(c => c.Slot).Concat(PendingCharacterSlotsOf(container)));
    }

    // 지급할 장수만큼 칸을 차례로 예약한다.
    private List<int> ReserveCharacterSlots(int count, EContainer container = EContainer.Inventory)
    {
        var pending = PendingCharacterSlotsOf(container);
        var slots   = new List<int>(count);
        for (var i = 0; i < count; i++)
        {
            var slot = NextFreeCharacterSlot(container);
            pending.Add(slot);
            slots.Add(slot);
        }

        return slots;
    }

    /// <summary>
    /// 가챠·치트 지급이 끝나면 불린다(로직 스레드). 적재 후 목록을 다시 내려보낸다 —
    /// 클라이언트가 <b>재로그인 없이</b> 뽑은 캐릭터를 배치할 수 있어야 한다.
    /// </summary>
    public void OnCharactersGranted(IReadOnlyList<(long Id, int Tid, int Slot)> granted, EContainer container = EContainer.Inventory)
    {
        foreach (var (characterId, characterTid, slot) in granted)
        {
            PendingCharacterSlotsOf(container).Remove(slot);
            AddCharacter(characterId, characterTid, slot, container);
        }

        SendCharacters();
    }

    /// <summary>
    /// 지급받은 캐릭터 하나를 메모리에 올린다.
    /// 테이블에 없는 TID는 <see cref="LoadCharacters"/>와 같은 정책으로 경고만 남기고 건너뛴다.
    /// </summary>
    private void AddCharacter(long characterId, int characterTid, int slot, EContainer container = EContainer.Inventory)
    {
        if (!GameTable.CharacterTable.TryGet(characterTid, out var row))
        {
            ServerLog.Warn("캐릭터", $"CharacterTable에 없는 TID, 지급 건너뜀: {characterTid} (개체 {characterId})");
            return;
        }

        CharactersOf(container)[characterId] = new Character(characterId, row, level: 1, exp: 0) { Slot = slot };
    }

    /// <summary>
    /// 보유 캐릭터 전체 스냅샷을 보낸다(로그인 직후).
    /// 클라이언트는 여기서 받은 CharacterId로 슬롯 배치를 요청한다.
    /// </summary>
    public void SendCharacters()
    {
        Send(new S_CharacterListResponse
        {
            Characters = _characters.Values.Concat(_warehouseCharacters.Values).Select(ToCharacterInfo).ToList(),
        });
    }

    /// <summary>
    /// 경험치를 캐릭터에 더한다(판정 정산·치트가 같은 경로를 쓴다). 바뀐 것이 있으면 <b>확정값을 저장하고 개체를 밀어 준다.</b>
    /// 만렙이라 아무것도 안 바뀌면 저장도 푸시도 하지 않는다.
    /// 레벨이 오르면 true — 속도 가산이 바뀌므로 부른 쪽이 정산 뒤 슬롯 속도를 다시 매긴다(이슈 #35).
    /// </summary>
    /// <param name="accountExp">false면 계정 경험치를 올리지 않는다 — 성장의 비약(계정은 작업으로만 자란다 · T-195).</param>
    public bool GrantCharacterExp(Character character, int amount, bool notify, bool accountExp = true)
    {
        // 캐릭터가 얻은 경험치는 그대로 계정 경험치가 된다(특성 3장). 캐릭터가 만렙이어도 계정은 자란다.
        if (accountExp)
        {
            GainAccountExp(amount, notify);
        }

        var levelBefore = character.Level;
        var expBefore   = character.Exp;

        character.GainExp(amount, _characterLevels);

        if (character.Level == levelBefore && character.Exp == expBefore)
        {
            return false;
        }

        PostDBTask(new SaveCharacterGrowthRepository(this, character));

        if (notify)
        {
            Send(new S_CharacterSyncResponse { Character = ToCharacterInfo(character) });
        }

        return character.Level != levelBefore;
    }

    /// <summary>배치된 캐릭터의 레벨 속도 가산(천분율). 빈 슬롯·미보유면 0이다.</summary>
    public int GetLevelSpeedAdd(long characterId)
        => TryGetCharacter(characterId, out var character) ? _characterLevels.SpeedAddAt(character.Level) : 0;

    /// <summary>배치된 캐릭터의 응축 ★ 속도 가산(천분율). 빈 슬롯·미보유면 0이다.</summary>
    public int GetStarSpeedAdd(long characterId)
        => TryGetCharacter(characterId, out var character) ? _characterStars.SpeedAddAt(StarOf(character)) : 0;

    public int StarOf(Character character) => _characterStars.StarAt(character.CondenseCount);

    /// <summary>그 캐릭터의 최고 ★ 개체를 인벤토리·창고 어디든 하나라도 가졌는가 — 캐릭터 아티팩트(T-233).</summary>
    public bool HasMaxStarCharacter(int characterTid)
    {
        if (_characterStars.MaxStar == 0)
        {
            return false;
        }

        return _characters.Values.Concat(_warehouseCharacters.Values)
            .Any(c => c.Tid == characterTid && StarOf(c) >= _characterStars.MaxStar);
    }

    /// <summary>
    /// 응축 — 같은 캐릭터 재료를 녹여 대상의 누적 재료 수를 올린다(기획 5.5). 전부 검증한 뒤에만 지운다.
    /// 대상은 배치·착용 중이어도 된다 — ★이 오르면 정산 뒤 슬롯 속도를 다시 매긴다.
    /// </summary>
    public void TryCondenseCharacter(long characterId, IReadOnlyList<long> materialIds, DateTime now)
    {
        if (!TryGetCharacter(characterId, out var target))
        {
            Reject(EResultCode.CharacterNotOwned, $"미보유 대상 {characterId}");
            return;
        }

        if (materialIds.Count == 0 || materialIds.Distinct().Count() != materialIds.Count || materialIds.Contains(characterId))
        {
            Reject(EResultCode.CondenseInvalidRequest, "빈 재료 · 중복 · 대상 포함");
            return;
        }

        if (StarOf(target) >= _characterStars.MaxStar)
        {
            Reject(EResultCode.CondenseMaxStar, $"최고 ★ 대상 {characterId}");
            return;
        }

        foreach (var materialId in materialIds)
        {
            if (!TryGetCharacter(materialId, out var material))
            {
                Reject(EResultCode.CharacterNotOwned, $"미보유 재료 {materialId}");
                return;
            }
            if (material.Tid != target.Tid)
            {
                Reject(EResultCode.CondenseTidMismatch, $"다른 캐릭터 재료 {materialId}(TID {material.Tid})");
                return;
            }
            if (material.IsLocked)
            {
                Reject(EResultCode.EntityLocked, $"잠긴 재료 {materialId}");
                return;
            }
            if (IsCharacterBusy(materialId))
            {
                Reject(EResultCode.CondenseMaterialBusy, $"배치·착용 중 재료 {materialId}");
                return;
            }
        }

        // 재료 1마리 몫 + 재료가 쌓아 둔 누적의 계승분. 지우기 전에 센다.
        var added = 0;
        foreach (var materialId in materialIds)
        {
            TryGetCharacter(materialId, out var material);
            added += 1 + Character.InheritedCondense(material.CondenseCount, Constants.CondenseInheritPermille);
        }

        foreach (var materialId in materialIds)
        {
            RemoveCharacter(materialId);
        }

        var starGained = target.Condense(added, _characterStars);

        PostDBTask(new CondenseCharacterRepository(this, target, materialIds.ToList()));

        // 배치된 대상은 새 속도를 받는다. 정산이 먼저라 오른 ★이 지난 구간에 소급되지 않는다.
        if (starGained > 0 && IsCharacterBusy(characterId))
        {
            RefreshWorkStationSpeed(now);
        }

        ServerLog.Info("캐릭터", $"응축 Uid={Uid} 캐릭터 {characterId} 재료 {materialIds.Count} → 누적 {target.CondenseCount} ★{StarOf(target)}");
        Send(new S_CharacterCondenseResponse { Result = EResultCode.Ok, Character = ToCharacterInfo(target) });
        return;

        void Reject(EResultCode code, string reason)
        {
            ServerLog.Warn("캐릭터", $"응축 거절 {code} Uid={Uid} 사유={reason}");
            Send(new S_CharacterCondenseResponse { Result = code });
        }
    }

    // 보관함은 개체가 지금 있는 쪽에서 읽는다 — 창고 캐릭터의 싱크에 인벤토리를 실으면 클라는 옮겨진 줄 안다.
    private CharacterInfo ToCharacterInfo(Character c)
    {
        return new CharacterInfo
        {
            Container      = _warehouseCharacters.ContainsKey(c.Id) ? EContainer.Warehouse : EContainer.Inventory,
            CharacterId    = c.Id,
            CharacterTid   = c.Tid,
            Level          = c.Level,
            Exp            = c.Exp,
            Aptitudes      = ToAptitudeInfos(c),
            Slot           = c.Slot,
            Star           = StarOf(c),
            CondenseCount  = c.CondenseCount,
            IsLocked       = c.IsLocked,
        };
    }

    // 적성을 산업과 짝지어 내려보낸다 — 클라가 CharacterTable을 직접 읽지 않게 하려는 것이다.
    // 보정이 생겨도 GetAptitude 한 곳만 바뀌고 이 변환은 그대로다.
    private static List<AptitudeInfo> ToAptitudeInfos(Character character)
    {
        return Character.Industries
            .Select(industry => new AptitudeInfo
            {
                Industry = (EIndustryType)industry,
                Value    = (byte)character.GetAptitude(industry),
            })
            .ToList();
    }

    /// <summary>인벤토리와 창고를 함께 본다 — 창고는 놓인 자리일 뿐이다(T-164).</summary>
    public bool TryGetCharacter(long characterId, out Character character)
    {
        if (_characters.TryGetValue(characterId, out character!))
        {
            return true;
        }

        return _warehouseCharacters.TryGetValue(characterId, out character!);
    }

    /// <summary>보유 캐릭터 수 — 창고까지. 마지막 캐릭터 판매·경매 판정에 쓴다.</summary>
    public int OwnedCharacterCount => _characters.Count + _warehouseCharacters.Count;

    // 있는 쪽에서 지운다(판매·경매 등록·응축 재료).
    private void RemoveCharacter(long characterId)
    {
        if (!_characters.Remove(characterId))
        {
            _warehouseCharacters.Remove(characterId);
        }
    }

    /// <summary>
    /// 이 캐릭터를 해당 산업에 배치할 수 있는지. <b>적성 0이면 배치하지 못한다.</b>
    /// 배치 자체를 막아야 "이 캐릭터는 발굴을 못 한다"가 규칙으로 성립한다 —
    /// 허용하고 아주 느리게 두면 슬롯이 남을 때 아무나 꽂게 되어 배치에 선택이 사라진다.
    /// </summary>
    public bool CanAssignCharacter(long characterId, IndustryType industry)
    {
        if (industry == IndustryType.None || characterId == 0)
        {
            return true;   // 배치 해제는 언제나 허용한다
        }

        return TryGetCharacter(characterId, out var character) && character.CanWork(industry);
    }

    /// <summary>슬롯에 배치됐거나 장비를 낀 캐릭터인가. 이런 캐릭터는 팔거나 경매에 올릴 수 없다 — 슬롯·착용 매핑이 허공을 가리키게 된다.</summary>
    public bool IsCharacterBusy(long characterId)
        => WorkStation.Slots.Any(s => s.CharacterId == characterId) || _worn.Keys.Any(k => k.CharacterId == characterId);

    /// <summary>우편·경매 매물의 캐릭터 개체를 클라 형식으로. 테이블에 없는 TID면 null이다.</summary>
    private CharacterInfo? ToCharacterInfo(MailCharacter m)
    {
        if (!GameTable.CharacterTable.TryGet(m.CharacterTid, out var row))
        {
            return null;
        }

        return ToCharacterInfo(new Character(m.CharacterId, row, m.Level, m.Exp, m.CondenseCount));
    }

    /// <summary>우편으로 온 잠긴 캐릭터를 받는다. 잠금 해제가 끝나면 <see cref="OnMailCharacterUnlocked"/>.</summary>
    private void UnlockMailCharacter(MailCharacter character)
    {
        var slot = ReserveCharacterSlots(1)[0];
        PostDBTask(new UnlockMailCharacterRepository(this, character, slot));
    }

    /// <summary>잠금 해제가 끝나면 불린다(로직 스레드). 메모리에 올리고 그 개체만 밀어 준다.</summary>
    public void OnMailCharacterUnlocked(MailCharacter mailCharacter, int slot, bool unlocked)
    {
        _pendingCharacterSlots.Remove(slot);

        if (!unlocked)
        {
            ServerLog.Warn("캐릭터", $"우편 캐릭터 잠금 해제 실패 — 이미 풀렸거나 남의 캐릭터. Uid={Uid} 캐릭터 {mailCharacter.CharacterId}");
            return;
        }

        if (!GameTable.CharacterTable.TryGet(mailCharacter.CharacterTid, out var row))
        {
            ServerLog.Warn("캐릭터", $"CharacterTable에 없는 TID, 수령 건너뜀: {mailCharacter.CharacterTid} (개체 {mailCharacter.CharacterId})");
            return;
        }

        var character = new Character(mailCharacter.CharacterId, row, mailCharacter.Level, mailCharacter.Exp, mailCharacter.CondenseCount) { Slot = slot };
        _characters[character.Id] = character;

        ServerLog.Info("캐릭터", $"우편 캐릭터 수령 Uid={Uid} 캐릭터 {character.Id}(TID {character.Tid}) Lv{character.Level}");
        Send(new S_CharacterSyncResponse { Character = ToCharacterInfo(character) });
    }
}
