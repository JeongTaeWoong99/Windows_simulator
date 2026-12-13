using System;
using System.Collections.Generic;
using System.Linq;
using MikaProtocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CharacterInfo = MikaProtocol.CharacterInfo; // UnityEngine에도 같은 이름이 있다

// 편성 창 — 위에 자리 3개, 아래에 보유 캐릭터. 캐릭터를 누르면 들어가고, 다시 누르거나 자리를 누르면 빠진다.
//
// ■ 고치는 것은 사본이다
//   서버에 저장된 편성('RaidModel.Party')은 [확인]을 눌러야 바뀐다. [X]·창 밖은 버리고 닫는다.
//
// ■ 작업 중인 캐릭터
//   작업슬롯에 있으면 서버가 거절한다('RaidCharacterBusy') — 흐리게 두고, 누르면 이유를 알린다.
//   저장한 뒤 슬롯에 넣은 사람은 편성에 그대로 남아 있다 — 그 사람을 빼거나 슬롯에서 내려야 [확인]이 통한다.
public class RaidPartyEditPresenter : MonoBehaviour
{
    [CenterHeader("자리")]
    [SerializeField, Tooltip("자리 3개 — 왼쪽이 1번(맨 앞에서 보스의 공격을 받는다)")]
    private RaidPartyEditSlotView[] slots = null!;

    [SerializeField, Tooltip("편성 전체의 합")]
    private TMP_Text summaryText = null!;

    [CenterHeader("보유 캐릭터")]
    [SerializeField, Tooltip("캐릭터 칸 프리팹 (RaidRosterRowView)")]
    private RaidRosterRowView rowPrefab = null!;

    [SerializeField, Tooltip("칸이 들어가는 부모 — 스크롤 Content(GridLayoutGroup)")]
    private Transform rowParent = null!;

    [SerializeField, Tooltip("보유 캐릭터 스크롤 — 열 때 맨 위로")]
    private ScrollRect scroll = null!;

    [CenterHeader("창")]
    [SerializeField, Tooltip("[확인]. OnClick은 코드가 연결한다")]
    private Button confirmButton = null!;

    [SerializeField, Tooltip("[X]. OnClick은 코드가 연결한다")]
    private Button closeButton = null!;

    [SerializeField, Tooltip("어두운 바탕 위의 창 판 — 열릴 때 튀어나온다")]
    private RectTransform panel = null!;

    private readonly List<long> _draft  = new List<long>(); // 고치는 중인 편성
    private readonly List<long> _roster = new List<long>(); // 목록에 보이는 순서 — 열 때 한 번 정한다(누를 때마다 자리가 바뀌면 못 누른다)

    private UIRowList<RaidRosterRowView> _rows = null!;

    private RaidModel         _raid = null!;
    private PlayerDataModel   _data = null!;
    private ServerWaitManager _wait = null!;

    // 보낸 저장의 대기. null이면 기다리는 요청이 없다.
    private ServerWaitHandle? _saveWait;

    private bool _isWired;
    private bool _isSubscribed;

    public bool IsOpen => PanelTransition.IsShown(gameObject);

    // 저장된 편성으로 창을 연다 (RaidPartyPanelPresenter의 [편성])
    public void Open()
    {
        Wire();

        _draft.Clear();
        // 저장된 뒤 사라진 캐릭터(판매 · 합성)는 빼고 시작한다 — 남겨 두면 빈 자리로 보이는데 [확인]만 거절된다
        _draft.AddRange(_raid.Party.Where(id => _data.FindCharacter(id) != null));

        SortRoster();

        PanelTransition.SetActive(gameObject, true, panel);
        Subscribe();
        Redraw();

        scroll.verticalNormalizedPosition = 1f;
    }

    // 고친 것을 버리고 닫는다 ([X] · 창 밖 · RaidCanvasView)
    public void Close()
    {
        if (gameObject.activeInHierarchy)
        {
            PanelTransition.SetActive(gameObject, false, panel);
        }
        else
        {
            gameObject.SetActive(false); // 화면째 꺼진 사이 — 연출할 것이 없다
        }
    }

    // 참조 확보 → 배선 (Open에서 한 번). 평소 꺼져 있어 'Start'를 기다리면 첫 표시에 늦는다.
    private void Wire()
    {
        if (_isWired)
        {
            return;
        }

        _isWired = true;

        this.RequireRef(summaryText,   nameof(summaryText));
        this.RequireRef(rowPrefab,     nameof(rowPrefab));
        this.RequireRef(rowParent,     nameof(rowParent));
        this.RequireRef(scroll,        nameof(scroll));
        this.RequireRef(confirmButton, nameof(confirmButton));
        this.RequireRef(closeButton,   nameof(closeButton));
        this.RequireRef(panel,         nameof(panel));

        _raid = Services.Get<RaidModel>();
        _data = Services.Get<PlayerDataModel>();
        _wait = Services.Get<ServerWaitManager>();
        _rows = new UIRowList<RaidRosterRowView>(rowPrefab, rowParent, row => row.Clicked += OnRosterClicked);

        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;

            slots[i].ForwardClicked += () => MoveForward(index);
            slots[i].RemoveClicked  += () => RemoveAt(index);
        }

        confirmButton.onClick.AddListener(Confirm);
        closeButton.onClick.AddListener(Close);
        BackdropClose.Bind(gameObject, Close);
    }

    // 구독 해제 (Unity 메시지)
    private void OnDisable()
    {
        Unsubscribe();
    }

    // 저장 결과 · 배치 변화 구독 (Open에서 호출)
    private void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        _isSubscribed = true;

        _raid.PartySaveCompleted      += OnSaveCompleted;
        _data.WorkStationSlotsChanged += Redraw;
        _data.CharactersChanged       += OnCharactersChanged;
        Lang.Changed                  += Redraw;
    }

    // 구독 해제 (OnDisable에서 호출)
    private void Unsubscribe()
    {
        if (!_isSubscribed)
        {
            return;
        }

        _isSubscribed = false;

        _raid.PartySaveCompleted      -= OnSaveCompleted;
        _data.WorkStationSlotsChanged -= Redraw;
        _data.CharactersChanged       -= OnCharactersChanged;
        Lang.Changed                  -= Redraw;
    }

    #region 편성 고치기

    // 캐릭터를 누름 — 들어 있으면 빼고, 없으면 뒤에 넣는다 (RaidRosterRowView.Clicked)
    private void OnRosterClicked(long characterId)
    {
        int index = _draft.IndexOf(characterId);

        if (index >= 0)
        {
            RemoveAt(index);

            return;
        }

        if (_data.FindSlotIndexOf(characterId) >= 0)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Raid.PartyMemberWorking", _data.GetCharacterName(characterId)));

            return;
        }

        if (_draft.Count >= RaidModel.PartySize)
        {
            _wait.RaiseRefusal(Lang.Format("UI.Raid.PartyFull", RaidModel.PartySize));

            return;
        }

        _draft.Add(characterId);
        Redraw();
    }

    private void RemoveAt(int index)
    {
        if (index < _draft.Count)
        {
            _draft.RemoveAt(index);
            Redraw();
        }
    }

    // 한 자리 앞사람과 바꾼다 ([◀])
    private void MoveForward(int index)
    {
        if (index <= 0 || index >= _draft.Count)
        {
            return;
        }

        (_draft[index - 1], _draft[index]) = (_draft[index], _draft[index - 1]);
        Redraw();
    }

    #endregion

    #region 저장

    // [확인] — 바뀐 것이 없으면 보내지 않고 닫는다
    private void Confirm()
    {
        if (_saveWait != null)
        {
            return;
        }

        if (_draft.SequenceEqual(_raid.Party))
        {
            Close();

            return;
        }

        if (!_raid.SaveParty(_draft))
        {
            return;
        }

        _saveWait = _wait.Begin(Lang.Get("UI.Raid.WaitSave"), onClosed: OnSaveWaitClosed);
        Redraw();
    }

    // 저장 결과 — 거절이면 고친 것을 그대로 둔 채 이유를 알린다 (RaidModel.PartySaveCompleted 구독)
    private void OnSaveCompleted(EResultCode result)
    {
        if (result != EResultCode.Ok)
        {
            _saveWait?.Fail(ResultMessages.ToText(result));

            return;
        }

        _saveWait?.Succeed();
        Close();
    }

    // 대기가 닫힘 — 성공 · 실패 · 시간 초과 공통
    private void OnSaveWaitClosed()
    {
        _saveWait = null;

        if (_isSubscribed)
        {
            Redraw();
        }
    }

    #endregion

    // 창이 떠 있는 동안 캐릭터가 늘거나 사라지거나 자람 (PlayerDataModel.CharactersChanged 구독)
    // ★ 인원이 그대로면 순서는 두고 능력치만 다시 그린다 — 레벨업마다 자리가 바뀌면 못 누른다.
    private void OnCharactersChanged()
    {
        _draft.RemoveAll(id => _data.FindCharacter(id) == null);

        if (_roster.Count != _data.Characters.Count || _roster.Exists(id => _data.FindCharacter(id) == null))
        {
            SortRoster();
        }

        Redraw();
    }

    #region 그리기

    // 목록 순서 — 편성된 사람 → 쉬는 사람 → 작업 중, 그 안에서는 초당 피해가 큰 순 (Open에서 호출)
    private void SortRoster()
    {
        _roster.Clear();
        _roster.AddRange(_data.Characters
            .Select(character => character.CharacterId)
            .OrderBy(id => _draft.Contains(id) ? 0 : _data.FindSlotIndexOf(id) < 0 ? 1 : 2)
            .ThenByDescending(id => RaidStats.Of(_data, id).DamagePerSecond));
    }

    private void Redraw()
    {
        DrawSlots();
        DrawRoster();

        confirmButton.interactable = _draft.Count > 0 && _saveWait == null;
    }

    private void DrawSlots()
    {
        int   attack = 0;
        int   health = 0;
        float dps    = 0f;

        for (int i = 0; i < slots.Length; i++)
        {
            if (i >= _draft.Count)
            {
                slots[i].BindEmpty();

                continue;
            }

            long     id   = _draft[i];
            RaidStat stat = RaidStats.Of(_data, id);

            attack += stat.Attack;
            health += stat.Health;
            dps    += stat.DamagePerSecond;

            slots[i].Bind(ItemIconContent.ForCharacter(_data.GetCharacterTid(id)), _data.GetCharacterName(id), RaidText.StatLine(stat), canMoveForward: i > 0);
        }

        summaryText.text = _draft.Count > 0 ? RaidText.PartySummary(attack, health, dps) : Lang.Get("UI.Raid.PartyEmpty");
    }

    private void DrawRoster()
    {
        int used = 0;

        foreach (long id in _roster)
        {
            CharacterInfo? character = _data.FindCharacter(id);

            if (character == null)
            {
                continue;
            }

            int slotIndex = _data.FindSlotIndexOf(id);

            _rows.Get(used++).Bind(id,
                ItemIconContent.ForCharacter(character.CharacterTid).WithWarehouse(_data.IsCharacterInWarehouse(id)),
                $"{_data.GetCharacterName(id)}  Lv {character.Level}",
                slotIndex >= 0 ? Lang.Format("UI.Raid.Working", slotIndex + 1) : RaidText.StatLine(RaidStats.Of(_data, id)),
                _draft.IndexOf(id) + 1,
                slotIndex >= 0);
        }

        _rows.HideFrom(used);
    }

    #endregion
}
