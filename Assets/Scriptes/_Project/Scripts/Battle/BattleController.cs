using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// [역할]
/// 전투 한 판의 흐름을 진행합니다. 전투 씬에 하나만 둡니다.
///
/// [흐름]
/// 1. 아군 3명, 적 2~3명을 배치 위치에 생성
/// 2. TurnSystem으로 다음 행동할 유닛 결정 (행동 수치 방식)
/// 3. 적 차례 → EnemyAI가 자동 행동
///    아군 차례 → 플레이어가 평타/스킬 버튼을 누를 때까지 대기
///    (기다리는 동안 에너지가 가득 찬 아군은 필살기 사용 가능)
/// 4. 적 전멸 → 승리 / 아군 전멸 → 패배
///
/// [연결되는 스크립트]
/// - BattleUnit : 생성하는 유닛 (unitPrefab)
/// - TurnSystem : 턴 순서 계산 (코드 안에서 생성)
/// - SkillExecutor, EnemyAI : 계산용 정적 클래스
/// - BattleUI : 화면 표시와 버튼 입력
/// - AdService : 전투가 끝났음을 알림 (전면 광고 빈도 계산용, 없어도 동작)
/// </summary>
public class BattleController : MonoBehaviour
{
    [Header("파티 / 적 데이터")]
    [Tooltip("아군 3명의 CharacterData")]
    [SerializeField] private List<CharacterData> partyData = new List<CharacterData>();

    [Tooltip("적 2~3명의 CharacterData. 같은 데이터를 여러 번 넣어도 됩니다.")]
    [SerializeField] private List<CharacterData> enemyData = new List<CharacterData>();

    [Header("배치 위치 (빈 오브젝트)")]
    [SerializeField] private Transform[] allySpawnPoints;
    [SerializeField] private Transform[] enemySpawnPoints;

    [Header("프리팹 / 연결")]
    [Tooltip("BattleUnit이 붙은 유닛 프리팹 (Capsule)")]
    [SerializeField] private BattleUnit unitPrefab;

    [SerializeField] private BattleUI battleUI;

    [Tooltip("HP바 위치 계산에 사용할 카메라. 비워두면 Main Camera를 사용합니다.")]
    [SerializeField] private Camera battleCamera;

    [Header("전투 규칙")]
    [Tooltip("아군이 피격당할 때 얻는 에너지")]
    [SerializeField] private int energyOnHit = 10;

    [Tooltip("턴 순서 미리보기 개수")]
    [SerializeField] private int turnPreviewCount = 6;

    [Header("연출 시간(초)")]
    [SerializeField] private float startDelay = 0.6f;
    [SerializeField] private float enemyThinkDelay = 0.6f;
    [SerializeField] private float afterActionDelay = 0.35f;

    // ─────────────────────────────────────────────
    // 내부 상태
    // ─────────────────────────────────────────────
    private readonly List<BattleUnit> allies = new List<BattleUnit>();
    private readonly List<BattleUnit> enemies = new List<BattleUnit>();
    private TurnSystem turnSystem;

    private BattleUnit currentUnit;     // 지금 차례인 유닛
    private BattleUnit selectedEnemy;   // 플레이어가 고른 적 대상
    private BattleUnit selectedAlly;    // 플레이어가 고른 아군 대상 (회복 스킬용)

    private bool waitingForPlayer;      // 플레이어 입력을 기다리는 중인가
    private bool isBusy;                // 행동 연출이 진행 중인가
    private bool battleOver;            // 전투가 끝났는가
    private SkillData chosenSkill;      // 플레이어가 고른 스킬

    /// <summary>지금 필살기를 쓸 수 있는 타이밍인가 (플레이어 입력 대기 중일 때만)</summary>
    public bool CanUseUltimate
    {
        get { return waitingForPlayer && !isBusy && !battleOver; }
    }

    private IEnumerator Start()
    {
        if (!ValidateSetup()) yield break;

        if (battleCamera == null) battleCamera = Camera.main;

        SpawnUnits();

        List<BattleUnit> everyone = new List<BattleUnit>();
        everyone.AddRange(allies);
        everyone.AddRange(enemies);
        turnSystem = new TurnSystem(everyone);

        battleUI.Setup(this, allies, enemies, battleCamera);
        battleUI.AddLog("전투 시작!");

        yield return new WaitForSeconds(startDelay);
        yield return BattleLoop();
    }

    /// <summary>Inspector 연결이 빠졌는지 검사합니다. 빠졌으면 Console에 알려줍니다.</summary>
    private bool ValidateSetup()
    {
        bool ok = true;
        if (unitPrefab == null) { Debug.LogError("[BattleController] Unit Prefab이 비어 있습니다."); ok = false; }
        if (battleUI == null) { Debug.LogError("[BattleController] Battle UI가 비어 있습니다."); ok = false; }
        if (partyData.Count == 0) { Debug.LogError("[BattleController] Party Data가 비어 있습니다."); ok = false; }
        if (enemyData.Count == 0) { Debug.LogError("[BattleController] Enemy Data가 비어 있습니다."); ok = false; }
        if (allySpawnPoints == null || allySpawnPoints.Length < partyData.Count)
        {
            Debug.LogError("[BattleController] Ally Spawn Points 개수가 파티 인원보다 적습니다."); ok = false;
        }
        if (enemySpawnPoints == null || enemySpawnPoints.Length < enemyData.Count)
        {
            Debug.LogError("[BattleController] Enemy Spawn Points 개수가 적 인원보다 적습니다."); ok = false;
        }
        return ok;
    }

    // ─────────────────────────────────────────────
    // 유닛 생성
    // ─────────────────────────────────────────────

    private void SpawnUnits()
    {
        for (int i = 0; i < partyData.Count; i++)
        {
            if (partyData[i] == null) continue;
            BattleUnit unit = CreateUnit(partyData[i], allySpawnPoints[i], false, partyData[i].displayName);
            allies.Add(unit);
        }

        for (int i = 0; i < enemyData.Count; i++)
        {
            if (enemyData[i] == null) continue;

            // 같은 적이 여러 명이면 이름 뒤에 A, B, C를 붙입니다.
            string displayName = enemyData[i].displayName;
            if (CountSameData(enemyData, enemyData[i]) > 1)
            {
                displayName += " " + (char)('A' + CountSameDataBefore(enemyData, i));
            }

            BattleUnit unit = CreateUnit(enemyData[i], enemySpawnPoints[i], true, displayName);
            enemies.Add(unit);
        }
    }

    private BattleUnit CreateUnit(CharacterData data, Transform spawnPoint, bool isEnemy, string displayName)
    {
        BattleUnit unit = Instantiate(unitPrefab, spawnPoint.position, spawnPoint.rotation);
        unit.Init(data, isEnemy, displayName);
        unit.Clicked += HandleUnitClicked;
        return unit;
    }

    private static int CountSameData(List<CharacterData> list, CharacterData data)
    {
        int count = 0;
        foreach (CharacterData d in list) if (d == data) count++;
        return count;
    }

    private static int CountSameDataBefore(List<CharacterData> list, int index)
    {
        int count = 0;
        for (int i = 0; i < index; i++) if (list[i] == list[index]) count++;
        return count;
    }

    // ─────────────────────────────────────────────
    // 전투 루프
    // ─────────────────────────────────────────────

    private IEnumerator BattleLoop()
    {
        while (!battleOver)
        {
            // 1) 다음 차례 유닛 결정
            currentUnit = turnSystem.AdvanceToNextUnit();
            if (currentUnit == null) break;

            battleUI.ShowTurnOrder(turnSystem.GetPreview(turnPreviewCount));
            battleUI.ShowCurrentUnit(currentUnit);

            if (currentUnit.IsEnemy)
            {
                // 2-A) 적 차례: 자동 행동
                yield return new WaitForSeconds(enemyThinkDelay);

                SkillData enemySkill = EnemyAI.ChooseSkill(currentUnit);
                BattleUnit target = EnemyAI.ChooseTarget(allies);
                if (enemySkill != null && target != null)
                {
                    yield return PerformAction(currentUnit, enemySkill, target);
                }
            }
            else
            {
                // 2-B) 아군 차례: 플레이어 입력 대기
                chosenSkill = null;
                RefreshDefaultTargets();
                waitingForPlayer = true;
                battleUI.ShowCommands(currentUnit);
                UpdateTargetMarkers();

                // 평타/스킬 버튼을 누르면 waitingForPlayer가 false가 됩니다.
                // 기다리는 동안 필살기로 적이 전멸하면 battleOver가 true가 됩니다.
                while (waitingForPlayer && !battleOver)
                {
                    yield return null;
                }

                if (battleOver) break;

                BattleUnit mainTarget = chosenSkill.TargetsAllies ? selectedAlly : selectedEnemy;
                yield return PerformAction(currentUnit, chosenSkill, mainTarget);
            }

            // 3) 행동한 유닛의 행동 수치를 다시 채움
            turnSystem.ResetActionValue(currentUnit);

            // 4) 승패 확인
            CheckBattleEnd();

            yield return new WaitForSeconds(afterActionDelay);
        }
    }

    /// <summary>
    /// 실제 행동(이동 연출 → 효과 적용 → 복귀)을 진행합니다.
    /// 평타, 스킬, 필살기, 적의 공격 모두 이 함수를 사용합니다.
    /// </summary>
    private IEnumerator PerformAction(BattleUnit user, SkillData skill, BattleUnit mainTarget)
    {
        isBusy = true;
        battleUI.HideCommands();
        battleUI.ClearTargetMarkers();

        List<BattleUnit> userTeam = user.IsEnemy ? enemies : allies;
        List<BattleUnit> opponentTeam = user.IsEnemy ? allies : enemies;
        List<BattleUnit> targets = SkillExecutor.GetTargets(skill, user, mainTarget, userTeam, opponentTeam);

        if (targets.Count > 0)
        {
            // 필살기는 사용 즉시 에너지를 모두 소모합니다.
            if (skill.kind == SkillKind.Ultimate) user.ConsumeAllEnergy();

            yield return user.StepForward(targets[0]);

            string log = SkillExecutor.Apply(skill, user, targets, energyOnHit);
            battleUI.AddLog(log);

            yield return new WaitForSeconds(0.25f);
            yield return user.StepBack();
        }

        isBusy = false;
    }

    // ─────────────────────────────────────────────
    // 플레이어 입력 (BattleUI 버튼이 호출)
    // ─────────────────────────────────────────────

    /// <summary>평타 버튼</summary>
    public void OnBasicAttackPressed()
    {
        if (currentUnit == null) return;
        ChooseSkill(currentUnit.Data.basicAttack);
    }

    /// <summary>전투 스킬 버튼</summary>
    public void OnSkillPressed()
    {
        if (currentUnit == null) return;
        ChooseSkill(currentUnit.Data.skill);
    }

    private void ChooseSkill(SkillData skill)
    {
        if (!waitingForPlayer || isBusy || battleOver) return;
        if (skill == null)
        {
            Debug.LogWarning("[BattleController] " + currentUnit.DisplayName + " 에 해당 스킬이 연결되지 않았습니다.");
            return;
        }

        chosenSkill = skill;
        waitingForPlayer = false; // BattleLoop의 대기가 풀리고 행동이 진행됩니다.
    }

    /// <summary>
    /// 필살기 버튼. 플레이어 입력을 기다리는 중이라면
    /// 지금 차례가 아닌 아군이라도 에너지가 가득 차 있으면 사용할 수 있습니다. (스타레일 방식)
    /// 필살기를 써도 현재 차례는 그대로 유지됩니다.
    /// </summary>
    public void OnUltimatePressed(BattleUnit unit)
    {
        if (!CanUseUltimate) return;
        if (unit == null || !unit.IsAlive || !unit.IsEnergyFull) return;
        if (unit.Data.ultimate == null)
        {
            Debug.LogWarning("[BattleController] " + unit.DisplayName + " 에 필살기가 연결되지 않았습니다.");
            return;
        }

        StartCoroutine(UltimateRoutine(unit));
    }

    private IEnumerator UltimateRoutine(BattleUnit unit)
    {
        SkillData ultimate = unit.Data.ultimate;
        RefreshInvalidTargets();
        BattleUnit mainTarget = ultimate.TargetsAllies ? selectedAlly : selectedEnemy;

        yield return PerformAction(unit, ultimate, mainTarget);

        CheckBattleEnd();

        // 전투가 계속되면 원래 차례였던 아군의 명령 버튼을 다시 보여줍니다.
        if (!battleOver && waitingForPlayer)
        {
            RefreshInvalidTargets();
            battleUI.ShowCommands(currentUnit);
            UpdateTargetMarkers();
        }
    }

    /// <summary>유닛이 터치되면 대상으로 선택합니다.</summary>
    private void HandleUnitClicked(BattleUnit unit)
    {
        if (!waitingForPlayer || isBusy || battleOver) return;
        if (!unit.IsAlive) return;

        if (unit.IsEnemy) selectedEnemy = unit;
        else selectedAlly = unit;

        UpdateTargetMarkers();
    }

    // ─────────────────────────────────────────────
    // 대상 선택 보조
    // ─────────────────────────────────────────────

    /// <summary>
    /// 아군 차례가 시작될 때 기본 대상을 정합니다.
    /// 적: 이전에 고른 적이 살아있으면 유지, 아니면 첫 번째 살아있는 적
    /// 아군: HP 비율이 가장 낮은 아군 (회복 스킬이 자연스럽게 위급한 아군을 향하도록)
    /// </summary>
    private void RefreshDefaultTargets()
    {
        if (selectedEnemy == null || !selectedEnemy.IsAlive) selectedEnemy = FirstAlive(enemies);
        selectedAlly = LowestHpAlly();
    }

    /// <summary>선택된 대상이 쓰러졌을 때만 다른 대상으로 바꿉니다.</summary>
    private void RefreshInvalidTargets()
    {
        if (selectedEnemy == null || !selectedEnemy.IsAlive) selectedEnemy = FirstAlive(enemies);
        if (selectedAlly == null || !selectedAlly.IsAlive) selectedAlly = LowestHpAlly();
    }

    private void UpdateTargetMarkers()
    {
        // 지금 차례 캐릭터의 전투 스킬이 아군 대상이면(루미나 등) 아군 표시도 보여줍니다.
        bool showAllyMarker = currentUnit != null && currentUnit.Data.skill != null && currentUnit.Data.skill.TargetsAllies;
        battleUI.UpdateTargetMarkers(selectedEnemy, showAllyMarker ? selectedAlly : null);
    }

    private static BattleUnit FirstAlive(List<BattleUnit> list)
    {
        foreach (BattleUnit unit in list)
        {
            if (unit.IsAlive) return unit;
        }
        return null;
    }

    private BattleUnit LowestHpAlly()
    {
        BattleUnit lowest = null;
        foreach (BattleUnit ally in allies)
        {
            if (!ally.IsAlive) continue;
            float ratio = (float)ally.CurrentHp / ally.MaxHp;
            if (lowest == null || ratio < (float)lowest.CurrentHp / lowest.MaxHp) lowest = ally;
        }
        return lowest;
    }

    // ─────────────────────────────────────────────
    // 승패
    // ─────────────────────────────────────────────

    private void CheckBattleEnd()
    {
        if (battleOver) return;

        bool enemiesAlive = FirstAlive(enemies) != null;
        bool alliesAlive = FirstAlive(allies) != null;

        if (enemiesAlive && alliesAlive) return;

        battleOver = true;
        waitingForPlayer = false;
        battleUI.HideCommands();
        battleUI.ClearTargetMarkers();
        battleUI.ShowResult(!enemiesAlive);

        // 전면 광고 빈도 계산을 위해 전투 종료를 알립니다. (타이틀 없이 바로 실행하면 AdService가 없음)
        if (AdService.Instance != null) AdService.Instance.NotifyBattleFinished();
    }
}
