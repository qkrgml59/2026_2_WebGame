using UnityEngine;

/// <summary>
/// 스킬의 종류 (스타레일의 평타 / 전투 스킬 / 필살기)
/// </summary>
public enum SkillKind
{
    BasicAttack, // 평타: 에너지를 조금 얻음
    Skill,       // 전투 스킬: 평타보다 강하고 에너지를 더 얻음
    Ultimate     // 필살기: 에너지가 가득 찼을 때만 사용, 사용하면 에너지 0
}

/// <summary>
/// 스킬이 누구를 대상으로 하는지
/// </summary>
public enum SkillTarget
{
    SingleEnemy, // 적 1명
    AllEnemies,  // 적 전체
    SingleAlly,  // 아군 1명
    AllAllies,   // 아군 전체
    Self         // 자기 자신
}

/// <summary>
/// 스킬의 효과
/// </summary>
public enum SkillEffect
{
    Damage, // 피해
    Heal    // 회복
}

/// <summary>
/// [역할]
/// 스킬 하나의 정보를 담는 데이터 파일(ScriptableObject)입니다.
/// 코드를 고치지 않고 Project 창에서 숫자만 바꿔서 밸런스를 조절할 수 있습니다.
///
/// [만드는 법]
/// Project 창 우클릭 → Create → Astral → Skill Data
/// (또는 Tools → Astral → 샘플 데이터 생성 메뉴로 한 번에 생성)
/// </summary>
[CreateAssetMenu(fileName = "NewSkill", menuName = "Astral/Skill Data")]
public class SkillData : ScriptableObject
{
    [Header("기본 정보")]
    [Tooltip("화면에 표시될 스킬 이름")]
    public string skillName = "새 스킬";

    [Tooltip("스킬 설명 (발표나 UI 표시용)")]
    [TextArea] public string description = "";

    [Header("분류")]
    public SkillKind kind = SkillKind.BasicAttack;
    public SkillTarget target = SkillTarget.SingleEnemy;
    public SkillEffect effect = SkillEffect.Damage;

    [Header("수치")]
    [Tooltip("공격력 배율. 피해 = 공격력 × power (방어력으로 감소), 회복 = 공격력 × power")]
    public float power = 1f;

    [Tooltip("이 스킬을 사용한 캐릭터가 얻는 에너지 (스타레일 기준: 평타 20, 스킬 30)")]
    public int energyGain = 20;

    /// <summary>
    /// 이 스킬이 아군 쪽(아군 1명, 아군 전체, 자신)을 대상으로 하는지 여부
    /// </summary>
    public bool TargetsAllies
    {
        get
        {
            return target == SkillTarget.SingleAlly
                || target == SkillTarget.AllAllies
                || target == SkillTarget.Self;
        }
    }

    /// <summary>
    /// 버튼에 표시할 짧은 대상 설명. 예: "(적 전체)"
    /// </summary>
    public string TargetLabel
    {
        get
        {
            switch (target)
            {
                case SkillTarget.SingleEnemy: return "적 1명";
                case SkillTarget.AllEnemies: return "적 전체";
                case SkillTarget.SingleAlly: return "아군 1명";
                case SkillTarget.AllAllies: return "아군 전체";
                case SkillTarget.Self: return "자신";
                default: return "";
            }
        }
    }
}
