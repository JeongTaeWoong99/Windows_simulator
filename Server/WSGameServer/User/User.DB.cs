using GameData;

namespace WSGameServer;

public partial class User
{

    /// <param name="now">
    /// 적재 기준 시각. 슬롯 진행도가 여기서부터 시작한다 —
    /// 호출자(<see cref="LoginRepository.Apply"/>)가 넘긴다.
    /// </param>
    public void OnLoginDataLoaded(PlayerLoginData data, DateTime now)
    {
        LoadPlayerData(data, now);

        EnsureUnlockedSlots(now);

        // 버프는 열린 칸 전부가 생긴 뒤에 얹는다 — 배치 행이 없는 칸은 EnsureUnlockedSlots에서야 생긴다.
        LoadSlotBuffs(data.SlotBuffRows ?? new List<SlotBuffRow>());
        LoadSlotAutoUse(data.SlotAutoUseRows ?? new List<SlotAutoUseRow>());

        // 보유 캐릭터가 없는 기존 계정의 지급 경로다. 창고에 캐릭터가 있으면 지급하지 않는다.
        if (_characters.Count == 0 && _warehouseCharacters.Count == 0)
        {
            // 만약 캐릭터가 없을 경우, 발급 후 마무리를 이어감.
            // 마무리 시각은 지급이 끝난 뒤 GrantCharacterRepository가 새로 넘긴다 —
            // DB 왕복을 건너므로 여기 시각을 끌고 가면 낡은 값이 된다.
            GrantDefaultCharacter();
            return;
        }

        FinishLogin(now);
    }

    /// <summary>
    /// 조회 결과(Row)를 도메인으로 변환해 적재한다 — 적재만 하고 아무것도 판단하지 않는다.
    ///
    /// <para>
    /// <b>Row가 들어오는 것은 여기(User의 partial)까지다.</b> 순수 코어(Inventory·WorkStation)에는
    /// 도메인 객체만 넘긴다 — 코어가 Repository 타입을 참조하면 의존 방향이 뒤집힌다.
    /// </para>
    /// </summary>
    private void LoadPlayerData(PlayerLoginData data, DateTime startedAt)
    {
        // 관리소 칸 노드가 인벤토리 칸 수의 근거라 인벤토리보다 먼저 적재한다(T-241).
        LoadTraits(data.TraitRows ?? new List<UserTraitRow>());
        LoadInventory(data.InventoryRows);
        LoadItemLocks(data.ItemLockRows ?? new List<UserItemLockRow>());
        LoadCurrency(data.Currency);

        // 캐릭터가 슬롯 속도의 근거이므로 슬롯보다 먼저 적재한다.
        LoadCharacters(data.CharacterRows);
        LoadAccount(data.Account);

        // 착용 장비가 슬롯 속도의 근거라 캐릭터 뒤·슬롯 앞에 적재한다.
        LoadEquips(data.EquipRows, data.CharacterEquipRows);

        // 열린 해금이 곧 열린 칸의 근거라 슬롯보다 먼저 적재한다 — 잠긴 칸의 배치 행을 걸러야 한다.
        LoadUnlocks(data.UnlockRows);
        _raid = data.Raid;
        LoadActiveBoost(data.Boost, startedAt);
        LoadBuildings(data.BuildingRows ?? new List<UserBuildingRow>());

        // 아티팩트도 특성처럼 슬롯 속도의 근거라 슬롯 앞에 적재한다.
        LoadArtifacts(data.ArtifactRows ?? new List<UserArtifactRow>(), data.ArtifactStackRows ?? new List<UserArtifactStackRow>());
        LoadArtifactLocks(data.ArtifactLockRows ?? new List<UserArtifactLockRow>());
        LoadWorkStation(data.WorkStationSlotRows, startedAt);
    }

    /// <summary>
    /// <c>WorkSlotTable</c>을 돌며 열린 칸을 전부 만든다. 시작 2칸(해금 0)과 열어 둔 칸이 여기서 생긴다.
    /// 배치 행이 있던 칸은 이미 있으므로 그대로 둔다. 빈 칸은 저장하지 않는다 — "열렸다"의 원본은 <c>t_user_unlock</c>이다.
    /// </summary>
    private void EnsureUnlockedSlots(DateTime now)
    {
        foreach (var slot in _unlockCatalog.WorkSlots)
        {
            if (IsUnlocked(slot.UnlockTID))
            {
                WorkStation.Unlock(slot.WorkSlotTID, now);
            }
        }
    }

    /// <summary>기본 캐릭터 지급을 요청한다. 완료는 <see cref="OnDefaultCharacterGranted"/>로 돌아온다.</summary>
    private void GrantDefaultCharacter()
    {
        var slots = ReserveCharacterSlots(1);
        PostDBTask(new GrantCharacterRepository(this, new[] { DefaultCharacterTid }, slots, CharacterGrantReason.Login));
    }

    /// <summary>기본 캐릭터 지급이 끝나면 불린다(로직 스레드). 적재 후 로그인을 마무리한다.</summary>
    public void OnDefaultCharacterGranted(long characterId, int slot, DateTime now)
    {
        // 테이블에 없으면 AddCharacter가 경고만 남긴다 — 없다고 로그인을 막지 않는다.
        _pendingCharacterSlots.Remove(slot);
        AddCharacter(characterId, DefaultCharacterTid, slot);

        FinishLogin(now);
    }

    /// <summary>적재·지급이 모두 끝난 뒤 속도를 확정하고 응답을 보낸다.</summary>
    private void FinishLogin(DateTime now)
    {
        foreach (var slot in WorkStation.Slots.OrderBy(s => s.SlotIndex))
        {
            RefillAutoUseAndSave(slot, notify: false);
        }

        // 배치된 캐릭터의 적성으로 각 슬롯의 속도를 맞춘다.
        // 접속마다 다시 계산하므로 그동안 밸런스가 바뀌었어도 반영된다.
        RefreshWorkStationSpeed(now, notify: false);

        InitializeRaid(now);
        Login(now);   // S_LoginResponse + 인벤·재화·슬롯 스냅샷 전송
    }
}
