using UnityEngine;

/// <summary>
/// [역할]
/// 캐릭터(아군/적) 한 명의 기본 능력치와 스킬 3종을 담는 데이터 파일입니다.
/// 전투가 시작되면 BattleUnit이 이 데이터를 읽어서 실제 전투용 수치를 만듭니다.
///
/// [만드는 법]
/// Project 창 우클릭 → Create → Astral → Character Data
/// (또는 Tools → Astral → 샘플 데이터 생성 메뉴로 한 번에 생성)
///
/// [적 캐릭터]
/// 적은 basicAttack만 사용합니다. skill / ultimate는 비워둬도 되고,
/// maxEnergy는 0으로 두세요.
/// </summary>
[CreateAssetMenu(fileName = "NewCharacter", menuName = "Astral/Character Data")]
public class CharacterData : ScriptableObject
{
    [Header("기본 정보")]
    public string displayName = "새 캐릭터";

    [Tooltip("역할 설명. 예: 근접 공격형")]
    public string role = "";

    [Tooltip("프로토타입에서는 캡슐 모델의 색으로 캐릭터를 구분합니다.")]
    public Color bodyColor = Color.white;

    [Header("능력치")]
    public int maxHp = 1000;
    public int attack = 100;
    public int defense = 50;

    [Tooltip("속도. 높을수록 턴이 빨리, 자주 돌아옵니다. (행동 수치 = 10000 ÷ 속도)")]
    public int speed = 100;

    [Tooltip("필살기에 필요한 에너지. 적은 0으로 두세요.")]
    public int maxEnergy = 120;

    [Header("스킬")]
    public SkillData basicAttack;
    public SkillData skill;
    public SkillData ultimate;
}
