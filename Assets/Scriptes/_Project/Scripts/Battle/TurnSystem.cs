using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 턴 순서 미리보기 한 줄 (누가, 행동 수치 몇에 행동하는지)
/// </summary>
public struct TurnPreviewEntry
{
    public BattleUnit unit;
    public float actionValue;

    public TurnPreviewEntry(BattleUnit unit, float actionValue)
    {
        this.unit = unit;
        this.actionValue = actionValue;
    }
}

/// <summary>
/// [역할]
/// 스타레일 방식의 "행동 수치(Action Value)" 턴 순서를 계산합니다.
/// MonoBehaviour가 아닌 일반 C# 클래스라서 오브젝트에 붙이지 않습니다.
/// BattleController가 new TurnSystem(...)으로 만들어서 사용합니다.
///
/// [규칙]
/// 1. 각 유닛의 행동 수치 = 10000 ÷ 속도
///    (속도 100 → 100, 속도 134 → 약 74.6)
/// 2. 행동 수치가 가장 작은 유닛이 다음에 행동합니다.
/// 3. 그 유닛의 행동 수치만큼 "시간이 흐른 것"으로 보고,
///    모든 유닛의 행동 수치에서 그 값을 뺍니다. (행동하는 유닛은 0이 됨)
/// 4. 행동이 끝난 유닛은 행동 수치를 다시 10000 ÷ 속도로 채웁니다.
/// → 속도가 빠른 캐릭터는 느린 캐릭터보다 더 자주 행동하게 됩니다.
/// </summary>
public class TurnSystem
{
    /// <summary>행동 게이지 길이 (스타레일 기준 10000)</summary>
    public const float ActionGaugeLength = 10000f;

    private readonly List<BattleUnit> units;

    public TurnSystem(List<BattleUnit> allUnits)
    {
        units = new List<BattleUnit>(allUnits);

        // 전투 시작 시 모든 유닛의 행동 수치를 채웁니다.
        foreach (BattleUnit unit in units)
        {
            ResetActionValue(unit);
        }
    }

    /// <summary>속도로부터 기본 행동 수치를 계산합니다.</summary>
    public static float CalculateBaseActionValue(BattleUnit unit)
    {
        return ActionGaugeLength / Mathf.Max(1, unit.Speed);
    }

    /// <summary>행동을 마친 유닛의 행동 수치를 다시 채웁니다.</summary>
    public void ResetActionValue(BattleUnit unit)
    {
        unit.ActionValue = CalculateBaseActionValue(unit);
    }

    /// <summary>
    /// 다음에 행동할 유닛을 찾고, 그만큼 시간을 흘려보냅니다.
    /// 살아있는 유닛이 없으면 null을 반환합니다.
    /// </summary>
    public BattleUnit AdvanceToNextUnit()
    {
        BattleUnit next = null;

        // 행동 수치가 가장 작은 살아있는 유닛 찾기
        // (같으면 목록에서 앞에 있는 유닛 = 아군이 먼저)
        foreach (BattleUnit unit in units)
        {
            if (!unit.IsAlive) continue;
            if (next == null || unit.ActionValue < next.ActionValue)
            {
                next = unit;
            }
        }

        if (next == null) return null;

        // 흘러간 시간만큼 모두의 행동 수치를 줄입니다.
        float elapsed = next.ActionValue;
        foreach (BattleUnit unit in units)
        {
            if (!unit.IsAlive) continue;
            unit.ActionValue = Mathf.Max(0f, unit.ActionValue - elapsed);
        }

        return next;
    }

    /// <summary>
    /// 앞으로 count번의 행동 순서를 "미리 계산"해서 돌려줍니다.
    /// 실제 값은 바꾸지 않고 복사본으로만 계산합니다. (화면 왼쪽 턴 순서 표시용)
    /// </summary>
    public List<TurnPreviewEntry> GetPreview(int count)
    {
        List<TurnPreviewEntry> result = new List<TurnPreviewEntry>();

        // 살아있는 유닛의 현재 행동 수치를 복사
        List<BattleUnit> simUnits = new List<BattleUnit>();
        List<float> simValues = new List<float>();
        foreach (BattleUnit unit in units)
        {
            if (!unit.IsAlive) continue;
            simUnits.Add(unit);
            simValues.Add(unit.ActionValue);
        }

        if (simUnits.Count == 0) return result;

        float totalElapsed = 0f;

        for (int i = 0; i < count; i++)
        {
            // 가장 작은 값 찾기
            int nextIndex = 0;
            for (int j = 1; j < simValues.Count; j++)
            {
                if (simValues[j] < simValues[nextIndex]) nextIndex = j;
            }

            float elapsed = simValues[nextIndex];
            totalElapsed += elapsed;

            // 지금부터 몇 만큼 뒤에 행동하는지 기록
            result.Add(new TurnPreviewEntry(simUnits[nextIndex], totalElapsed));

            // 시간 흘려보내기
            for (int j = 0; j < simValues.Count; j++)
            {
                simValues[j] -= elapsed;
            }

            // 행동한 유닛은 다시 채움
            simValues[nextIndex] = CalculateBaseActionValue(simUnits[nextIndex]);
        }

        return result;
    }
}
