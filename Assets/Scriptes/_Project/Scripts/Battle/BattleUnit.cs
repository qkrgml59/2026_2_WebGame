using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// [역할]
/// 전투 중인 캐릭터 한 명(아군 또는 적)입니다.
/// CharacterData를 읽어 HP, 에너지, 행동 수치 같은 "전투 중에 변하는 값"을 관리합니다.
///
/// [하는 일]
/// - 피해 받기 / 회복 / 에너지 획득
/// - 공격할 때 앞으로 나갔다 돌아오는 간단한 동작
/// - 맞았을 때 흔들림, 쓰러졌을 때 사라지는 연출
/// - 터치(클릭)되면 BattleController에 알림 → 공격 대상 선택
///
/// [붙이는 곳]
/// Unit 프리팹(Capsule)에 붙입니다. Collider가 반드시 있어야 터치가 인식됩니다.
/// Main Camera에 Physics Raycaster 컴포넌트가 있어야 3D 오브젝트 터치가 동작합니다.
/// </summary>
[RequireComponent(typeof(Collider))]
public class BattleUnit : MonoBehaviour, IPointerClickHandler
{
    [Header("연결 (Unit 프리팹 안에서 연결)")]
    [Tooltip("색을 바꿀 몸체 Renderer. 비워두면 자기 자신의 Renderer를 찾습니다.")]
    [SerializeField] private Renderer bodyRenderer;

    [Tooltip("HP바가 표시될 머리 위 위치. 비워두면 유닛 위치 + 위로 1.6m를 사용합니다.")]
    [SerializeField] private Transform hudAnchor;

    [Header("동작 연출")]
    [Tooltip("공격할 때 앞으로 나가는/돌아오는 데 걸리는 시간(초)")]
    [SerializeField] private float stepDuration = 0.15f;

    // ─────────────────────────────────────────────
    // 전투 중 사용하는 값 (다른 스크립트는 읽기만 가능)
    // ─────────────────────────────────────────────
    public CharacterData Data { get; private set; }
    public string DisplayName { get; private set; }
    public bool IsEnemy { get; private set; }

    public int MaxHp { get; private set; }
    public int CurrentHp { get; private set; }
    public int Attack { get; private set; }
    public int Defense { get; private set; }
    public int Speed { get; private set; }

    public int MaxEnergy { get; private set; }
    public int CurrentEnergy { get; private set; }

    /// <summary>
    /// 행동 수치(Action Value). 0이 되는 순서대로 행동합니다.
    /// TurnSystem이 값을 계산하고 바꿉니다.
    /// </summary>
    public float ActionValue { get; set; }

    public bool IsAlive { get { return CurrentHp > 0; } }
    public bool IsEnergyFull { get { return MaxEnergy > 0 && CurrentEnergy >= MaxEnergy; } }

    /// <summary>HP바 등이 붙을 머리 위 월드 좌표</summary>
    public Vector3 HudWorldPosition
    {
        get { return hudAnchor != null ? hudAnchor.position : transform.position + Vector3.up * 1.6f; }
    }

    /// <summary>HP나 에너지가 바뀌면 호출됩니다. (UnitHud, 필살기 버튼이 구독)</summary>
    public event Action<BattleUnit> Changed;

    /// <summary>이 유닛이 터치(클릭)되면 호출됩니다. (BattleController가 구독)</summary>
    public event Action<BattleUnit> Clicked;

    private Vector3 homePosition;   // 원래 서 있던 위치 (공격 후 돌아올 곳)
    private Collider unitCollider;

    /// <summary>
    /// BattleController가 유닛을 만든 직후 호출합니다.
    /// 데이터를 읽어서 전투 수치를 설정합니다.
    /// </summary>
    public void Init(CharacterData data, bool isEnemy, string displayName)
    {
        Data = data;
        IsEnemy = isEnemy;
        DisplayName = displayName;

        MaxHp = Mathf.Max(1, data.maxHp);
        CurrentHp = MaxHp;
        Attack = data.attack;
        Defense = data.defense;
        Speed = Mathf.Max(1, data.speed);

        MaxEnergy = isEnemy ? 0 : Mathf.Max(0, data.maxEnergy);
        CurrentEnergy = 0;

        homePosition = transform.position;
        unitCollider = GetComponent<Collider>();
        gameObject.name = (isEnemy ? "Enemy_" : "Ally_") + displayName;

        // 몸 색 적용 (URP Lit 머티리얼도 material.color로 Base Color가 바뀝니다)
        if (bodyRenderer == null)
        {
            bodyRenderer = GetComponentInChildren<Renderer>();
        }
        if (bodyRenderer != null)
        {
            bodyRenderer.material.color = data.bodyColor;
        }

        if (data.basicAttack == null)
        {
            Debug.LogError("[BattleUnit] " + data.name + " 에 basicAttack 스킬이 연결되지 않았습니다.");
        }

        NotifyChanged();
    }

    // ─────────────────────────────────────────────
    // HP / 에너지
    // ─────────────────────────────────────────────

    public void TakeDamage(int amount)
    {
        if (!IsAlive) return;

        CurrentHp = Mathf.Max(0, CurrentHp - Mathf.Max(0, amount));
        NotifyChanged();

        if (IsAlive)
        {
            StartCoroutine(HitShakeRoutine());
        }
        else
        {
            StartCoroutine(DeathRoutine());
        }
    }

    public void Heal(int amount)
    {
        if (!IsAlive) return;

        CurrentHp = Mathf.Min(MaxHp, CurrentHp + Mathf.Max(0, amount));
        NotifyChanged();
    }

    public void GainEnergy(int amount)
    {
        if (!IsAlive || MaxEnergy <= 0) return;

        CurrentEnergy = Mathf.Clamp(CurrentEnergy + amount, 0, MaxEnergy);
        NotifyChanged();
    }

    /// <summary>필살기를 쓰면 에너지를 모두 소모합니다.</summary>
    public void ConsumeAllEnergy()
    {
        CurrentEnergy = 0;
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        if (Changed != null) Changed(this);
    }

    // ─────────────────────────────────────────────
    // 터치(클릭) 처리
    // ─────────────────────────────────────────────

    /// <summary>
    /// EventSystem이 이 오브젝트가 터치되었을 때 자동으로 호출합니다.
    /// (Main Camera에 Physics Raycaster가 있어야 동작)
    /// </summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (Clicked != null) Clicked(this);
    }

    // ─────────────────────────────────────────────
    // 연출 (코루틴)
    // ─────────────────────────────────────────────

    /// <summary>
    /// 행동할 때 앞으로 나갑니다.
    /// 적을 노리면 적 쪽으로 절반쯤 다가가고, 아군/자신이 대상이면 살짝 위로 뜹니다.
    /// </summary>
    public IEnumerator StepForward(BattleUnit target)
    {
        Vector3 destination;
        bool targetIsOpponent = target != null && target != this && target.IsEnemy != IsEnemy;

        if (targetIsOpponent)
        {
            destination = Vector3.Lerp(homePosition, target.transform.position, 0.5f);
            destination.y = homePosition.y;
        }
        else
        {
            destination = homePosition + Vector3.up * 0.5f;
        }

        yield return MoveTo(destination, stepDuration);
    }

    /// <summary>원래 위치로 돌아옵니다.</summary>
    public IEnumerator StepBack()
    {
        yield return MoveTo(homePosition, stepDuration);
    }

    private IEnumerator MoveTo(Vector3 destination, float duration)
    {
        Vector3 start = transform.position;
        float time = 0f;

        while (time < duration)
        {
            time += Time.deltaTime;
            transform.position = Vector3.Lerp(start, destination, time / duration);
            yield return null;
        }

        transform.position = destination;
    }

    private IEnumerator HitShakeRoutine()
    {
        // 짧게 좌우로 흔들림
        float time = 0f;
        while (time < 0.2f)
        {
            time += Time.deltaTime;
            float offset = Mathf.Sin(time * 60f) * 0.08f;
            transform.position = homePosition + new Vector3(offset, 0f, 0f);
            yield return null;
        }
        transform.position = homePosition;
    }

    private IEnumerator DeathRoutine()
    {
        // 더 이상 터치되지 않도록 Collider 끄기
        if (unitCollider != null) unitCollider.enabled = false;

        // 0.4초 동안 작아지며 사라짐
        Vector3 startScale = transform.localScale;
        float time = 0f;
        while (time < 0.4f)
        {
            time += Time.deltaTime;
            transform.localScale = Vector3.Lerp(startScale, Vector3.zero, time / 0.4f);
            yield return null;
        }

        if (bodyRenderer != null) bodyRenderer.enabled = false;
    }
}
