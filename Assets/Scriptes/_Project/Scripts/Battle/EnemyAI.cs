using System.Collections.Generic;

/// <summary>
/// [역할]
/// 적의 자동 행동을 결정하는 정적 클래스입니다. 오브젝트에 붙이지 않습니다.
/// 지금은 "살아있는 아군 중 무작위 1명에게 평타"라는 가장 단순한 규칙을 사용합니다.
/// 나중에 적 패턴을 바꾸고 싶으면 이 파일만 수정하면 됩니다.
/// </summary>
public static class EnemyAI
{
    /// <summary>적이 사용할 스킬을 고릅니다. (지금은 항상 평타)</summary>
    public static SkillData ChooseSkill(BattleUnit enemy)
    {
        return enemy.Data.basicAttack;
    }

    /// <summary>공격할 아군을 무작위로 고릅니다. 살아있는 아군이 없으면 null.</summary>
    public static BattleUnit ChooseTarget(List<BattleUnit> allies)
    {
        List<BattleUnit> alive = new List<BattleUnit>();
        foreach (BattleUnit ally in allies)
        {
            if (ally.IsAlive) alive.Add(ally);
        }

        if (alive.Count == 0) return null;

        int index = UnityEngine.Random.Range(0, alive.Count);
        return alive[index];
    }
}
