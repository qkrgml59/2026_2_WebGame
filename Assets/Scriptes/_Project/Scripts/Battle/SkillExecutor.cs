using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// [역할]
/// 스킬의 "계산"만 담당하는 정적(static) 클래스입니다. 오브젝트에 붙이지 않습니다.
/// - 스킬 대상이 누구인지 계산
/// - 피해량 / 회복량 계산 및 적용
/// - 에너지 지급
/// 연출(이동)은 BattleController와 BattleUnit이 담당하고, 여기서는 숫자만 처리합니다.
/// </summary>
public static class SkillExecutor
{
    /// <summary>
    /// 방어력 계산에 쓰는 상수. 피해 = 공격력 × 배율 × (K ÷ (K + 방어력))
    /// 방어력 50이면 피해가 80%로, 방어력 200이면 50%로 줄어듭니다.
    /// </summary>
    private const float DefenseConstant = 200f;

    /// <summary>
    /// 스킬의 실제 대상 목록을 만듭니다.
    /// </summary>
    /// <param name="skill">사용할 스킬</param>
    /// <param name="user">스킬 사용자</param>
    /// <param name="mainTarget">선택된 대상 (단일 대상 스킬일 때 사용)</param>
    /// <param name="userTeam">사용자 편 (사용자가 아군이면 아군 목록)</param>
    /// <param name="opponentTeam">상대 편</param>
    public static List<BattleUnit> GetTargets(SkillData skill, BattleUnit user, BattleUnit mainTarget,
                                              List<BattleUnit> userTeam, List<BattleUnit> opponentTeam)
    {
        List<BattleUnit> targets = new List<BattleUnit>();

        switch (skill.target)
        {
            case SkillTarget.SingleEnemy:
            case SkillTarget.SingleAlly:
                if (mainTarget != null && mainTarget.IsAlive) targets.Add(mainTarget);
                break;

            case SkillTarget.AllEnemies:
                AddAlive(opponentTeam, targets);
                break;

            case SkillTarget.AllAllies:
                AddAlive(userTeam, targets);
                break;

            case SkillTarget.Self:
                if (user.IsAlive) targets.Add(user);
                break;
        }

        return targets;
    }

    private static void AddAlive(List<BattleUnit> source, List<BattleUnit> destination)
    {
        foreach (BattleUnit unit in source)
        {
            if (unit.IsAlive) destination.Add(unit);
        }
    }

    /// <summary>
    /// 피해량을 계산합니다. 최소 1의 피해를 줍니다.
    /// </summary>
    public static int CalculateDamage(BattleUnit user, BattleUnit target, float power)
    {
        float raw = user.Attack * power;
        float reduction = DefenseConstant / (DefenseConstant + Mathf.Max(0, target.Defense));
        return Mathf.Max(1, Mathf.RoundToInt(raw * reduction));
    }

    /// <summary>
    /// 회복량을 계산합니다. (공격력 × 배율)
    /// </summary>
    public static int CalculateHeal(BattleUnit user, float power)
    {
        return Mathf.Max(1, Mathf.RoundToInt(user.Attack * power));
    }

    /// <summary>
    /// 스킬 효과를 대상들에게 적용하고, 전투 기록에 표시할 문장을 돌려줍니다.
    /// </summary>
    /// <param name="energyOnHit">아군이 피격당했을 때 얻는 에너지</param>
    public static string Apply(SkillData skill, BattleUnit user, List<BattleUnit> targets, int energyOnHit)
    {
        StringBuilder log = new StringBuilder();
        log.Append(user.DisplayName).Append("의 [").Append(skill.skillName).Append("]! ");

        foreach (BattleUnit target in targets)
        {
            if (skill.effect == SkillEffect.Damage)
            {
                int damage = CalculateDamage(user, target, skill.power);
                target.TakeDamage(damage);

                // 스타레일처럼 아군은 맞으면 에너지를 조금 얻습니다. (적은 에너지 없음)
                if (!target.IsEnemy) target.GainEnergy(energyOnHit);

                log.Append(target.DisplayName).Append(" ").Append(damage).Append(" 피해");
                if (!target.IsAlive) log.Append("(쓰러짐)");
                log.Append("  ");
            }
            else
            {
                int heal = CalculateHeal(user, skill.power);
                target.Heal(heal);
                log.Append(target.DisplayName).Append(" ").Append(heal).Append(" 회복  ");
            }
        }

        // 스킬을 쓴 캐릭터가 에너지를 얻습니다. (필살기는 보통 0)
        user.GainEnergy(skill.energyGain);

        return log.ToString().TrimEnd();
    }
}
