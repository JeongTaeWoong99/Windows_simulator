using GameData;
using MikaProtocol;

namespace WSGameServer;

public partial class User
{
    private ActiveBoostState _boost = ActiveBoostState.None;

    // 정산·속도가 지금 쓰는 부스트 노드. 끝난 부스트는 정산 뒤에 0으로 내린다 — 끝난 순간까지의 구간은 부스트로 센다.
    private int _appliedBoostTid;

    private static int ActiveBoostDailyUses => (int)Constants.ActiveBoostDailyUses;

    private static TimeSpan ActiveBoostDuration => TimeSpan.FromMinutes(Constants.ActiveBoostDurationMinutes);

    private void LoadActiveBoost(ActiveBoostState? state, DateTime now)
    {
        _boost          = state ?? ActiveBoostState.None;
        _appliedBoostTid = _boost.ActiveTid(Utc(now));
    }

    /// <summary>
    /// 관리소 부스트를 켠다(T-241). 노드 Lv1 이상 · 켜진 부스트 없음 · 오늘 횟수가 남아야 한다.
    /// 속도가 바뀌는 지점이라 켜기 전에 정산한다.
    /// </summary>
    public void TryActivateBoost(int userTraitTid, DateTime now)
    {
        if (!_traitCatalog.TryGet(userTraitTid, out var trait) || !IsBoostEffect(trait.EffectType))
        {
            Reject(EResultCode.InvalidActiveBoost, "부스트 노드가 아님");
            return;
        }

        if (GetTraitLevel(userTraitTid) <= trait.BaseLevel)
        {
            Reject(EResultCode.ActiveBoostLocked, "노드 Lv0");
            return;
        }

        SettleWorkStation(now);

        var code = _boost.CanActivate(Utc(now), ActiveBoostDailyUses);
        if (code != EResultCode.Ok)
        {
            Reject(code, "켤 수 없음");
            return;
        }

        _boost           = _boost.Activate(userTraitTid, Utc(now), ActiveBoostDuration);
        _appliedBoostTid = userTraitTid;
        PostDBTask(new SaveActiveBoostRepository(this, _boost));
        ServerLog.Info("부스트", $"켬 Uid={Uid} UserTraitTID={userTraitTid} 끝={_boost.ActiveUntil:O}");

        if (trait.EffectType == UserTraitEffect.BoostSpeedAdd)
        {
            ApplyWorkStationSpeed(notify: true);
        }

        SendBoostState(EResultCode.Ok, now);
        return;

        void Reject(EResultCode result, string reason)
        {
            ServerLog.Warn("부스트", $"거절 {result} — {reason}. Uid={Uid} UserTraitTID={userTraitTid}");
            SendBoostState(result, now);
        }
    }

    public void SendBoostState(EResultCode result, DateTime now)
    {
        var at     = Utc(now);
        var active = _boost.ActiveTid(at);
        Send(new S_ActiveBoostResponse
        {
            Result            = result,
            ActiveTraitTID    = active,
            ActiveUntilUnixMs = active != 0 ? _boost.ActiveUntil.ToUnixTimeMilliseconds() : 0,
            RemainingUses     = _boost.RemainingUses(at, ActiveBoostDailyUses),
            NextResetUnixMs   = ActiveBoostState.NextResetAt(at).ToUnixTimeMilliseconds(),
        });
    }

    /// <summary>켜져 있는 부스트의 효과(천분율). 그 종류가 아니면 0 — 정산 · 속도 · 즉시 판매가 읽는다.</summary>
    private int GetBoostEffect(UserTraitEffect effect)
    {
        if (_appliedBoostTid == 0 || !_traitCatalog.TryGet(_appliedBoostTid, out var trait) || trait.EffectType != effect)
        {
            return 0;
        }

        return GetTraitEffect(effect);
    }

    // 정산 뒤에 부른다 — 끝난 부스트를 내리고, 속도 부스트였으면 속도를 다시 매긴다.
    private void ExpireBoostIfDue(DateTime now, bool notify)
    {
        if (_appliedBoostTid == 0 || _boost.ActiveTid(Utc(now)) != 0)
        {
            return;
        }

        var wasSpeed = _traitCatalog.TryGet(_appliedBoostTid, out var trait) && trait.EffectType == UserTraitEffect.BoostSpeedAdd;
        ServerLog.Info("부스트", $"끝남 Uid={Uid} UserTraitTID={_appliedBoostTid}");
        _appliedBoostTid = 0;

        if (wasSpeed)
        {
            ApplyWorkStationSpeed(notify);
        }

        if (notify)
        {
            SendBoostState(EResultCode.Ok, now);
        }
    }

    private static bool IsBoostEffect(UserTraitEffect effect)
        => effect is UserTraitEffect.BoostSpeedAdd or UserTraitEffect.BoostYieldAdd
                  or UserTraitEffect.BoostExpAdd or UserTraitEffect.BoostGoldAdd;

    private static DateTimeOffset Utc(DateTime now) => new(DateTime.SpecifyKind(now, DateTimeKind.Utc));
}
