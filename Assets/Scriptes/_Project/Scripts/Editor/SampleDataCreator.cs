#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// [역할]
/// 에디터 전용 도구입니다. (게임 빌드에는 포함되지 않음)
/// 메뉴 Tools → Astral → 샘플 데이터 생성 을 누르면
/// 캐릭터 4명 + 적 2종의 CharacterData와 SkillData 파일을 한 번에 만들어 줍니다.
///
/// - 이미 같은 이름의 파일이 있으면 덮어쓰지 않고 건너뜁니다. (직접 수정한 값 보호)
/// - 만들어진 뒤에는 각 파일을 클릭해서 Inspector에서 숫자를 자유롭게 바꾸면 됩니다.
/// - 이 스크립트는 반드시 이름이 "Editor"인 폴더 안에 있어야 합니다.
/// </summary>
public static class SampleDataCreator
{
    private const string CharacterFolder = "Assets/_Project/ScriptableObjects/Characters";
    private const string SkillFolder = "Assets/_Project/ScriptableObjects/Skills";

    [MenuItem("Tools/Astral/샘플 데이터 생성")]
    public static void CreateSampleData()
    {
        EnsureFolder("Assets/_Project");
        EnsureFolder("Assets/_Project/ScriptableObjects");
        EnsureFolder(CharacterFolder);
        EnsureFolder(SkillFolder);

        // ── 세레나 : 근접 공격형 ──
        CreateCharacter("Serena", "세레나", "근접 공격형", new Color(0.95f, 0.45f, 0.55f),
            1200, 110, 60, 100, 120,
            Skill("Serena_Basic", "검격", "적 1명에게 공격력 100% 피해", SkillKind.BasicAttack, SkillTarget.SingleEnemy, SkillEffect.Damage, 1.0f, 20),
            Skill("Serena_Skill", "섬광 베기", "적 1명에게 공격력 200% 피해", SkillKind.Skill, SkillTarget.SingleEnemy, SkillEffect.Damage, 2.0f, 30),
            Skill("Serena_Ult", "월광 참격", "적 1명에게 공격력 400% 피해", SkillKind.Ultimate, SkillTarget.SingleEnemy, SkillEffect.Damage, 4.0f, 5));

        // ── 카이론 : 마법 공격형 (광역) ──
        CreateCharacter("Kairon", "카이론", "마법 공격형", new Color(0.55f, 0.45f, 0.95f),
            900, 130, 40, 95, 120,
            Skill("Kairon_Basic", "마력탄", "적 1명에게 공격력 100% 피해", SkillKind.BasicAttack, SkillTarget.SingleEnemy, SkillEffect.Damage, 1.0f, 20),
            Skill("Kairon_Skill", "아케인 버스트", "적 전체에게 공격력 90% 피해", SkillKind.Skill, SkillTarget.AllEnemies, SkillEffect.Damage, 0.9f, 30),
            Skill("Kairon_Ult", "별의 낙하", "적 전체에게 공격력 200% 피해", SkillKind.Ultimate, SkillTarget.AllEnemies, SkillEffect.Damage, 2.0f, 5));

        // ── 루미나 : 지원형 (회복) ──
        CreateCharacter("Lumina", "루미나", "지원형", new Color(1f, 0.9f, 0.45f),
            1000, 90, 50, 110, 100,
            Skill("Lumina_Basic", "빛의 화살", "적 1명에게 공격력 100% 피해", SkillKind.BasicAttack, SkillTarget.SingleEnemy, SkillEffect.Damage, 1.0f, 20),
            Skill("Lumina_Skill", "치유의 빛", "아군 1명의 HP를 공격력 300%만큼 회복", SkillKind.Skill, SkillTarget.SingleAlly, SkillEffect.Heal, 3.0f, 30),
            Skill("Lumina_Ult", "성광의 축복", "아군 전체의 HP를 공격력 300%만큼 회복", SkillKind.Ultimate, SkillTarget.AllAllies, SkillEffect.Heal, 3.0f, 5));

        // ── 블레이즈 : 속도형 딜러 ──
        CreateCharacter("Blaze", "블레이즈", "속도형 딜러", new Color(1f, 0.55f, 0.2f),
            850, 120, 40, 134, 110,
            Skill("Blaze_Basic", "연속 찌르기", "적 1명에게 공격력 100% 피해", SkillKind.BasicAttack, SkillTarget.SingleEnemy, SkillEffect.Damage, 1.0f, 20),
            Skill("Blaze_Skill", "질풍 돌격", "적 1명에게 공격력 180% 피해", SkillKind.Skill, SkillTarget.SingleEnemy, SkillEffect.Damage, 1.8f, 30),
            Skill("Blaze_Ult", "블레이징 러시", "적 1명에게 공격력 350% 피해", SkillKind.Ultimate, SkillTarget.SingleEnemy, SkillEffect.Damage, 3.5f, 5));

        // ── 적 ──
        CreateCharacter("Enemy_ShadowSoldier", "그림자 병사", "적", new Color(0.35f, 0.35f, 0.4f),
            600, 110, 40, 90, 0,
            Skill("Enemy_Scratch", "할퀴기", "아군 1명에게 공격력 100% 피해", SkillKind.BasicAttack, SkillTarget.SingleEnemy, SkillEffect.Damage, 1.0f, 0),
            null, null);

        CreateCharacter("Enemy_ShadowKnight", "그림자 기사", "적", new Color(0.2f, 0.2f, 0.25f),
            1000, 130, 60, 80, 0,
            Skill("Enemy_Smash", "강타", "아군 1명에게 공격력 120% 피해", SkillKind.BasicAttack, SkillTarget.SingleEnemy, SkillEffect.Damage, 1.2f, 0),
            null, null);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SampleDataCreator] 샘플 데이터 생성 완료: " + CharacterFolder + ", " + SkillFolder);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        string name = path.Substring(slash + 1);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static SkillData Skill(string fileName, string skillName, string description,
                                   SkillKind kind, SkillTarget target, SkillEffect effect, float power, int energyGain)
    {
        string path = SkillFolder + "/" + fileName + ".asset";
        SkillData existing = AssetDatabase.LoadAssetAtPath<SkillData>(path);
        if (existing != null) return existing; // 이미 있으면 그대로 사용

        SkillData skill = ScriptableObject.CreateInstance<SkillData>();
        skill.skillName = skillName;
        skill.description = description;
        skill.kind = kind;
        skill.target = target;
        skill.effect = effect;
        skill.power = power;
        skill.energyGain = energyGain;

        AssetDatabase.CreateAsset(skill, path);
        return skill;
    }

    private static void CreateCharacter(string fileName, string displayName, string role, Color color,
                                        int hp, int atk, int def, int spd, int maxEnergy,
                                        SkillData basic, SkillData skill, SkillData ultimate)
    {
        string path = CharacterFolder + "/" + fileName + ".asset";
        if (AssetDatabase.LoadAssetAtPath<CharacterData>(path) != null)
        {
            Debug.Log("[SampleDataCreator] 이미 있어서 건너뜀: " + path);
            return;
        }

        CharacterData data = ScriptableObject.CreateInstance<CharacterData>();
        data.displayName = displayName;
        data.role = role;
        data.bodyColor = color;
        data.maxHp = hp;
        data.attack = atk;
        data.defense = def;
        data.speed = spd;
        data.maxEnergy = maxEnergy;
        data.basicAttack = basic;
        data.skill = skill;
        data.ultimate = ultimate;

        AssetDatabase.CreateAsset(data, path);
    }
}
#endif
