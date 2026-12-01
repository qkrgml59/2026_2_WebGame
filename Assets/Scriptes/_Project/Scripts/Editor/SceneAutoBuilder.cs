#if UNITY_EDITOR
using PlasticPipe;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [역할]
/// [메뉴 1] Tools → Astral → 프로토타입 씬 자동 생성
///   Login / Title / Battle 씬과 프리팹을 전부 새로 만듭니다. (아래 목록)
/// [메뉴 2] Tools → Astral → Login 씬만 자동 생성
///   Login 씬만 만들고 Scene List 0번에 등록합니다. Title / Battle은 건드리지 않습니다.
///
/// [메뉴 1이 하는 일]
///   - 샘플 데이터 생성 (없을 때만)
///   - Unit 프리팹, UnitHud 프리팹 생성
///   - Title 씬 (시작 화면 + AdService + 광고 팝업) 생성
///   - Battle 씬 (카메라, 바닥, 배치 위치, BattleController, 전투 UI) 생성
///   - 모든 Inspector 연결
///   - Login 씬 (게스트 로그인 화면 + FirebaseAuthService) 생성
///   - Build Profiles의 Scene List에 Login(0), Title(1), Battle(2) 등록
///
/// [언제 누르나]
/// 처음 한 번만 누르면 됩니다. 결과물은 씬/프리팹 파일로 저장되므로 빌드할 때 다시 누를 필요가 없습니다.
/// 다시 누르면 씬과 프리팹을 "덮어쓰기" 합니다. (직접 수정한 내용이 사라지므로 확인 창이 뜹니다)
///
/// [미리 해야 할 것]
/// 1. TMP Essentials 임포트 (Window → TextMeshPro → Import TMP Essential Resources)
/// 2. 한글 폰트 에셋을 TextMesh Pro Settings의 Default Font Asset으로 지정
///
/// 에디터 전용 스크립트로, 빌드에는 포함되지 않습니다.
/// </summary>
public static class SceneAutoBuilder
{
    // ── 저장 경로 ──
    private const string ScenesFolder = "Assets/_Project/Scenes";
    private const string PrefabsFolder = "Assets/_Project/Prefabs";
    private const string UIPrefabsFolder = "Assets/_Project/Prefabs/UI";
    private const string CharactersFolder = "Assets/_Project/ScriptableObjects/Characters";

    private const string LoginScenePath = ScenesFolder + "/Login.unity";
    private const string TitleScenePath = ScenesFolder + "/Title.unity";
    private const string BattleScenePath = ScenesFolder + "/Battle.unity";
    private const string UnitPrefabPath = PrefabsFolder + "/Unit.prefab";
    private const string UnitHudPrefabPath = UIPrefabsFolder + "/UnitHud.prefab";

    // ── 색상 ──
    private static readonly Color PanelDark = new Color(0f, 0f, 0f, 0.45f);
    private static readonly Color ButtonBlue = new Color(0.2f, 0.35f, 0.65f);
    private static readonly Color ButtonGreen = new Color(0.2f, 0.55f, 0.35f);
    private static readonly Color ButtonOrange = new Color(0.75f, 0.45f, 0.15f);
    private static readonly Color BarBg = new Color(0.15f, 0.15f, 0.18f, 0.9f);

    private static Sprite uiSprite; // Unity 기본 둥근 사각형 스프라이트

    [MenuItem("Tools/Astral/프로토타입 씬 자동 생성")]
    public static void BuildAll()
    {
        // 1) TMP / 한글 폰트 준비 확인
        if (!CheckTmpReady()) return;

        // 2) 덮어쓰기 확인
        bool exists = AssetExists(LoginScenePath) || AssetExists(TitleScenePath) || AssetExists(BattleScenePath);
        if (exists)
        {
            bool overwrite = EditorUtility.DisplayDialog("덮어쓰기 확인",
                "Login / Title / Battle 씬 중 이미 있는 것이 있습니다.\n다시 생성하면 세 씬과 Unit/UnitHud 프리팹을 덮어쓰며, 직접 수정한 내용(Database Url, Web Api Key 등)은 사라집니다.\n\n계속할까요?",
                "덮어쓰기", "취소");
            if (!overwrite) return;
        }

        // 3) 현재 씬 저장 여부 묻기
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

        EnsureFolder(ScenesFolder);
        EnsureFolder(PrefabsFolder);
        EnsureFolder(UIPrefabsFolder);

        // 4) 데이터 (없을 때만 생성)
        SampleDataCreator.CreateSampleData();

        // 5) 프리팹 (빈 씬에서 임시로 만들고 저장)
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        BuildUnitPrefab();
        BuildUnitHudPrefab();
        AssetDatabase.SaveAssets();

        // 6) 씬
        BuildTitleScene();

        BuildBattleScene();
        BuildLoginScene();

        // 7) Scene List 등록
        RegisterScenes();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 완료 후 Login 씬 열기
        EditorSceneManager.OpenScene(LoginScenePath);

        EditorUtility.DisplayDialog("완료",
            "Login / Title / Battle 씬과 프리팹을 생성했습니다.\n\n" +
            "남은 작업:\n" +
            "1. Login 씬 → FirebaseAuthService → Web Api Key 입력 후 저장\n" +
            "2. Title 씬 → AdService → AdStatsLogger → Database Url 입력 후 저장\n" +
            "3. Login 씬에서 Play로 확인", "확인");
    }

    /// <summary>
    /// Login 씬만 새로 만듭니다. Title / Battle 씬과 프리팹은 건드리지 않습니다.
    /// </summary>
    [MenuItem("Tools/Astral/Login 씬만 자동 생성")]
    public static void BuildLoginOnly()
    {
        if (!CheckTmpReady()) return;

        if (AssetExists(LoginScenePath))
        {
            bool overwrite = EditorUtility.DisplayDialog("덮어쓰기 확인",
                "Login 씬이 이미 있습니다. 다시 생성하면 직접 수정한 내용(Web Api Key 등)은 사라집니다.\n\n계속할까요?",
                "덮어쓰기", "취소");
            if (!overwrite) return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        EnsureFolder(ScenesFolder);

        BuildLoginScene();
        RegisterScenes();
        AssetDatabase.SaveAssets();

        EditorSceneManager.OpenScene(LoginScenePath);

        EditorUtility.DisplayDialog("완료",
            "Login 씬을 생성하고 Scene List 0번으로 등록했습니다.\n\n" +
            "남은 작업:\n" +
            "1. FirebaseAuthService 오브젝트 → Web Api Key 입력\n" +
            "2. Ctrl+S로 저장\n" +
            "3. Login 씬에서 Play로 확인", "확인");
    }

    /// <summary>TMP Essentials와 한글 기본 폰트가 준비됐는지 확인합니다.</summary>
    private static bool CheckTmpReady()
    {
        if (TMP_Settings.instance == null)
        {
            EditorUtility.DisplayDialog("TextMeshPro 준비 필요",
                "TMP Essentials가 임포트되지 않았습니다.\nWindow → TextMeshPro → Import TMP Essential Resources 를 먼저 실행하세요.", "확인");
            return false;
        }

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null || font.name.Contains("LiberationSans"))
        {
            return EditorUtility.DisplayDialog("한글 폰트 확인",
                "기본 폰트가 한글 폰트가 아닌 것 같습니다. 이대로 만들면 한글이 □로 보입니다.\n\n" +
                "Project Settings → TextMesh Pro → Settings → Default Font Asset에 한글 폰트를 지정한 뒤 실행하는 것을 권장합니다.",
                "그래도 계속", "취소");
        }
        return true;
    }

    // ═════════════════════════════════════════════
    // 프리팹
    // ═════════════════════════════════════════════

    /// <summary>저장된 프리팹 파일을 불러와 루트의 컴포넌트를 돌려줍니다.</summary>
    private static T LoadPrefabComponent<T>(string path) where T : Component
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        T component = prefab != null ? prefab.GetComponent<T>() : null;
        if (component == null) Debug.LogError("[SceneAutoBuilder] 프리팹을 불러오지 못했습니다: " + path);
        return component;
    }

    private static BattleUnit BuildUnitPrefab()
    {
        // Capsule에는 Capsule Collider와 Mesh Renderer가 기본으로 들어 있습니다.
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = "Unit";
        BattleUnit unit = go.AddComponent<BattleUnit>();

        GameObject anchor = new GameObject("HudAnchor");
        anchor.transform.SetParent(go.transform, false);
        anchor.transform.localPosition = new Vector3(0f, 1.3f, 0f);

        SetRef(unit, "bodyRenderer", go.GetComponent<MeshRenderer>());
        SetRef(unit, "hudAnchor", anchor.transform);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, UnitPrefabPath);
        Object.DestroyImmediate(go);
        return saved.GetComponent<BattleUnit>();
    }

    private static UnitHud BuildUnitHudPrefab()
    {
        // 머리 위 HUD. Pivot을 아래 가운데로 두어 머리 위 지점 "위쪽"에 그려지게 합니다.
        GameObject root = new GameObject("UnitHud", typeof(RectTransform));
        root.layer = LayerMask.NameToLayer("UI");
        RectTransform rootRt = root.GetComponent<RectTransform>();
        rootRt.pivot = new Vector2(0.5f, 0f);
        rootRt.sizeDelta = new Vector2(120f, 56f);
        UnitHud hud = root.AddComponent<UnitHud>();

        TextMeshProUGUI target = CreateText(root.transform, "Txt_Target", "▼", 18, TextAlignmentOptions.Center, Color.red);
        Place(target.gameObject, Center, Center, new Vector2(0f, 30f), new Vector2(30f, 22f));

        TextMeshProUGUI nameText = CreateText(root.transform, "Txt_Name", "이름", 14, TextAlignmentOptions.Center, Color.white);
        Place(nameText.gameObject, Center, Center, new Vector2(0f, 14f), new Vector2(140f, 20f));

        RectTransform hpFill;
        GameObject hpBg = CreateBar(root.transform, "HpBg", new Vector2(100f, 10f), new Color(0.3f, 0.85f, 0.4f), out hpFill);
        Place(hpBg, Center, Center, new Vector2(0f, 2f), new Vector2(100f, 10f));

        TextMeshProUGUI hpText = CreateText(root.transform, "Txt_Hp", "0 / 0", 10, TextAlignmentOptions.Center, Color.white);
        Place(hpText.gameObject, Center, Center, new Vector2(0f, -10f), new Vector2(120f, 14f));

        RectTransform energyFill;
        GameObject energyBg = CreateBar(root.transform, "EnergyBg", new Vector2(100f, 5f), new Color(0.35f, 0.8f, 1f), out energyFill);
        Place(energyBg, Center, Center, new Vector2(0f, -20f), new Vector2(100f, 5f));

        SetRef(hud, "nameText", nameText);
        SetRef(hud, "hpFill", hpFill);
        SetRef(hud, "hpText", hpText);
        SetRef(hud, "energyBarRoot", energyBg);
        SetRef(hud, "energyFill", energyFill);
        SetRef(hud, "targetMarker", target);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, UnitHudPrefabPath);
        Object.DestroyImmediate(root);
        return saved.GetComponent<UnitHud>();
    }

    // ═════════════════════════════════════════════
    // Login 씬
    // ═════════════════════════════════════════════

    private static void BuildLoginScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        CreateEventSystem();

        // ── FirebaseAuthService (최상위, 씬 이동해도 유지) ──
        GameObject authGo = new GameObject("FirebaseAuthService");
        authGo.AddComponent<FirebaseAuthService>();

        // ── 로그인 화면 UI ──
        GameObject uiCanvas = CreateCanvas("UICanvas", 0);
        Image background = CreateImage(uiCanvas.transform, "Background", new Color(0.07f, 0.08f, 0.16f), false, null);
        Stretch(background.gameObject);
        GameObject safeArea = CreateSafeArea(uiCanvas.transform);

        TextMeshProUGUI gameTitle = CreateText(safeArea.transform, "Txt_GameTitle", "PROJECT : ASTRAL", 40, TextAlignmentOptions.Center, Color.white);
        Place(gameTitle.gameObject, TopCenter, TopCenter, new Vector2(0f, -60f), new Vector2(600f, 60f));

        TextMeshProUGUI status = CreateText(safeArea.transform, "Txt_Status", "", 18, TextAlignmentOptions.Center, new Color(0.85f, 0.85f, 0.9f));
        Place(status.gameObject, Center, Center, new Vector2(0f, 40f), new Vector2(600f, 80f));

        TextMeshProUGUI guestLabel;
        Button guestButton = CreateButton(safeArea.transform, "Btn_GuestStart", "게스트로 시작", 24, ButtonBlue, out guestLabel);
        Place(guestButton.gameObject, Center, Center, new Vector2(0f, -45f), new Vector2(240f, 72f));

        TextMeshProUGUI offlineLabel;
        Button offlineButton = CreateButton(safeArea.transform, "Btn_OfflineStart", "로그인 없이 시작", 16, new Color(0.3f, 0.3f, 0.35f), out offlineLabel);
        Place(offlineButton.gameObject, Center, Center, new Vector2(0f, -120f), new Vector2(200f, 50f));

        LoginUI loginUI = uiCanvas.AddComponent<LoginUI>();
        SetRef(loginUI, "guestStartButton", guestButton);
        SetRef(loginUI, "guestStartLabel", guestLabel);
        SetRef(loginUI, "statusText", status);
        SetRef(loginUI, "offlineStartButton", offlineButton);

        EditorSceneManager.SaveScene(scene, LoginScenePath);
    }

    // ═════════════════════════════════════════════
    // Title 씬
    // ═════════════════════════════════════════════

    private static void BuildTitleScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        CreateEventSystem();

        // ── AdService (최상위, 씬 이동해도 유지) ──
        GameObject adServiceGo = new GameObject("AdService");
        AdService adService = adServiceGo.AddComponent<AdService>();
        AdStatsLogger logger = adServiceGo.AddComponent<AdStatsLogger>();

        GameObject adCanvas = CreateCanvas("AdCanvas", 100);
        adCanvas.transform.SetParent(adServiceGo.transform, false);
        AdPopupUI popup = adCanvas.AddComponent<AdPopupUI>();

        Image popupPanel = CreateImage(adCanvas.transform, "AdPopup", new Color(0f, 0f, 0f, 0.92f), true, null);
        Stretch(popupPanel.gameObject);

        TextMeshProUGUI adTitle = CreateText(popupPanel.transform, "Txt_AdTitle", "광고", 28, TextAlignmentOptions.Center, Color.white);
        Place(adTitle.gameObject, TopCenter, TopCenter, new Vector2(0f, -50f), new Vector2(600f, 40f));

        TextMeshProUGUI adTime = CreateText(popupPanel.transform, "Txt_AdTime", "15초", 48, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.3f));
        Place(adTime.gameObject, Center, Center, new Vector2(0f, 30f), new Vector2(300f, 70f));

        TextMeshProUGUI adInfo = CreateText(popupPanel.transform, "Txt_AdInfo", "", 18, TextAlignmentOptions.Center, new Color(0.85f, 0.85f, 0.85f));
        Place(adInfo.gameObject, Center, Center, new Vector2(0f, -25f), new Vector2(600f, 30f));

        RectTransform progressFill;
        GameObject progressBg = CreateBar(popupPanel.transform, "ProgressBg", new Vector2(500f, 16f), new Color(1f, 0.85f, 0.3f), out progressFill);
        Place(progressBg, Center, Center, new Vector2(0f, -65f), new Vector2(500f, 16f));

        TextMeshProUGUI closeLabel;
        Button closeButton = CreateButton(popupPanel.transform, "Btn_AdClose", "닫기", 18, ButtonBlue, out closeLabel);
        Place(closeButton.gameObject, BottomRight, BottomRight, new Vector2(-30f, 30f), new Vector2(230f, 56f));

        SetRef(popup, "popupRoot", popupPanel.gameObject);
        SetRef(popup, "titleText", adTitle);
        SetRef(popup, "timeText", adTime);
        SetRef(popup, "infoText", adInfo);
        SetRef(popup, "progressFill", progressFill);
        SetRef(popup, "closeButton", closeButton);
        SetRef(popup, "closeButtonLabel", closeLabel);

        SetRef(adService, "popup", popup);
        SetRef(adService, "statsLogger", logger);

        // ── 시작 화면 UI ──
        GameObject uiCanvas = CreateCanvas("UICanvas", 0);
        Image background = CreateImage(uiCanvas.transform, "Background", new Color(0.07f, 0.08f, 0.16f), false, null);
        Stretch(background.gameObject);
        GameObject safeArea = CreateSafeArea(uiCanvas.transform);

        TextMeshProUGUI gameTitle = CreateText(safeArea.transform, "Txt_GameTitle", "PROJECT : ASTRAL", 40, TextAlignmentOptions.Center, Color.white);
        Place(gameTitle.gameObject, TopCenter, TopCenter, new Vector2(0f, -40f), new Vector2(600f, 60f));

        TextMeshProUGUI message = CreateText(safeArea.transform, "Txt_Message", "", 18, TextAlignmentOptions.Center, Color.white);
        Place(message.gameObject, TopCenter, TopCenter, new Vector2(0f, -105f), new Vector2(700f, 30f));

        TextMeshProUGUI currency = CreateText(safeArea.transform, "Txt_Currency", "보유 재화  0", 20, TextAlignmentOptions.Right, new Color(1f, 0.85f, 0.3f));
        Place(currency.gameObject, TopRight, TopRight, new Vector2(-20f, -15f), new Vector2(260f, 30f));

        TextMeshProUGUI startLabel;
        Button startButton = CreateButton(safeArea.transform, "Btn_StartBattle", "전투 시작", 26, ButtonBlue, out startLabel);
        Place(startButton.gameObject, Center, Center, new Vector2(0f, 10f), new Vector2(240f, 72f));

        TextMeshProUGUI rewardedLabel;
        Button rewardedButton = CreateButton(safeArea.transform, "Btn_RewardedAd", "광고 보고 +100", 20, ButtonGreen, out rewardedLabel);
        Place(rewardedButton.gameObject, Center, Center, new Vector2(0f, -80f), new Vector2(240f, 60f));

        TextMeshProUGUI rewardedStatus = CreateText(safeArea.transform, "Txt_RewardedStatus", "", 16, TextAlignmentOptions.Center, new Color(0.8f, 0.8f, 0.85f));
        Place(rewardedStatus.gameObject, Center, Center, new Vector2(0f, -130f), new Vector2(500f, 28f));

        TextMeshProUGUI interstitialStatus = CreateText(safeArea.transform, "Txt_InterstitialStatus", "", 14, TextAlignmentOptions.Left, new Color(0.65f, 0.65f, 0.7f));
        Place(interstitialStatus.gameObject, BottomLeft, BottomLeft, new Vector2(20f, 15f), new Vector2(500f, 24f));

        TitleUI titleUI = uiCanvas.AddComponent<TitleUI>();
        SetRef(titleUI, "currencyText", currency);
        SetRef(titleUI, "startBattleButton", startButton);
        SetRef(titleUI, "rewardedAdButton", rewardedButton);
        SetRef(titleUI, "rewardedAdButtonLabel", rewardedLabel);
        SetRef(titleUI, "rewardedStatusText", rewardedStatus);
        SetRef(titleUI, "interstitialStatusText", interstitialStatus);
        SetRef(titleUI, "messageText", message);

        EditorSceneManager.SaveScene(scene, TitleScenePath);
    }

    // ═════════════════════════════════════════════
    // Battle 씬
    // ═════════════════════════════════════════════

    private static void BuildBattleScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        CreateEventSystem();

        // 새 씬을 열면 메모리에 있던 프리팹 참조가 정리될 수 있으므로,
        // 씬을 연 "뒤에" 저장된 프리팹 파일에서 다시 불러옵니다.
        BattleUnit unitPrefab = LoadPrefabComponent<BattleUnit>(UnitPrefabPath);
        UnitHud hudPrefab = LoadPrefabComponent<UnitHud>(UnitHudPrefabPath);

        // ── 카메라: 아군 뒤쪽 위에서 적을 바라봄 + 3D 터치용 Physics Raycaster ──
        Camera cam = Camera.main;
        cam.transform.position = new Vector3(0f, 4f, -8f);
        cam.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
        cam.gameObject.AddComponent<PhysicsRaycaster>();

        // ── 바닥 ──
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(3f, 1f, 3f);

        // ── 배치 위치 ──
        GameObject spawnRoot = new GameObject("SpawnPoints");
        Transform[] allySpawns = new Transform[3];
        Transform[] enemySpawns = new Transform[3];
        float[] xs = { -2.5f, 0f, 2.5f };
        for (int i = 0; i < 3; i++)
        {
            allySpawns[i] = CreatePoint(spawnRoot.transform, "Ally_" + i, new Vector3(xs[i], 1f, -2f));
            enemySpawns[i] = CreatePoint(spawnRoot.transform, "Enemy_" + i, new Vector3(xs[i], 1f, 3f));
        }

        // ── 전투 UI ──
        GameObject uiCanvas = CreateCanvas("UICanvas", 0);

        // HUD는 SafeArea보다 먼저(뒤에 그려지도록) 만듭니다.
        GameObject hudRoot = CreateUIObject(uiCanvas.transform, "HudRoot");
        Stretch(hudRoot);

        GameObject safeArea = CreateSafeArea(uiCanvas.transform);

        TextMeshProUGUI currentTurn = CreateText(safeArea.transform, "Txt_CurrentTurn", "", 22, TextAlignmentOptions.Center, Color.white);
        Place(currentTurn.gameObject, TopCenter, TopCenter, new Vector2(0f, -12f), new Vector2(400f, 32f));

        TextMeshProUGUI battleLog = CreateText(safeArea.transform, "Txt_BattleLog", "", 13, TextAlignmentOptions.Top, new Color(0.88f, 0.88f, 0.9f));
        Place(battleLog.gameObject, TopCenter, TopCenter, new Vector2(0f, -46f), new Vector2(620f, 64f));

        Image turnPanel = CreateImage(safeArea.transform, "TurnOrderPanel", PanelDark, false, uiSprite);
        Place(turnPanel.gameObject, TopLeft, TopLeft, new Vector2(12f, -12f), new Vector2(190f, 230f));
        TextMeshProUGUI turnOrder = CreateText(turnPanel.transform, "Txt_TurnOrder", "", 15, TextAlignmentOptions.TopLeft, Color.white);
        Stretch(turnOrder.gameObject);
        turnOrder.margin = new Vector4(10f, 8f, 8f, 8f);

        // 필살기 버튼 3개 (왼쪽 아래)
        UltimateButton[] ultButtons = new UltimateButton[3];
        for (int i = 0; i < 3; i++)
        {
            ultButtons[i] = CreateUltimateButton(safeArea.transform, "Ult_" + i);
            Place(ultButtons[i].gameObject, BottomLeft, BottomLeft, new Vector2(12f + i * 138f, 12f), new Vector2(130f, 72f));
        }

        // 평타 / 스킬 (오른쪽 아래)
        GameObject commandPanel = CreateUIObject(safeArea.transform, "CommandPanel");
        Place(commandPanel, BottomRight, BottomRight, new Vector2(-12f, 12f), new Vector2(240f, 84f));

        TextMeshProUGUI basicLabel;
        Button basicButton = CreateButton(commandPanel.transform, "Btn_Basic", "평타", 18, ButtonBlue, out basicLabel);
        Place(basicButton.gameObject, BottomLeft, BottomLeft, Vector2.zero, new Vector2(115f, 84f));

        TextMeshProUGUI skillLabel;
        Button skillButton = CreateButton(commandPanel.transform, "Btn_Skill", "스킬", 18, ButtonOrange, out skillLabel);
        Place(skillButton.gameObject, BottomRight, BottomRight, Vector2.zero, new Vector2(115f, 84f));

        // 결과창
        Image resultPanel = CreateImage(safeArea.transform, "ResultPanel", new Color(0f, 0f, 0f, 0.7f), true, null);
        Stretch(resultPanel.gameObject);
        TextMeshProUGUI resultText = CreateText(resultPanel.transform, "Txt_Result", "승리!", 48, TextAlignmentOptions.Center, Color.white);
        Place(resultText.gameObject, Center, Center, new Vector2(0f, 40f), new Vector2(400f, 80f));
        TextMeshProUGUI returnLabel;
        Button returnButton = CreateButton(resultPanel.transform, "Btn_Return", "타이틀로", 22, ButtonBlue, out returnLabel);
        Place(returnButton.gameObject, Center, Center, new Vector2(0f, -50f), new Vector2(220f, 64f));

        BattleUI battleUI = uiCanvas.AddComponent<BattleUI>();
        SetRef(battleUI, "currentTurnText", currentTurn);
        SetRef(battleUI, "turnOrderText", turnOrder);
        SetRef(battleUI, "battleLogText", battleLog);
        SetRef(battleUI, "commandPanel", commandPanel);
        SetRef(battleUI, "basicAttackButton", basicButton);
        SetRef(battleUI, "basicAttackLabel", basicLabel);
        SetRef(battleUI, "skillButton", skillButton);
        SetRef(battleUI, "skillLabel", skillLabel);
        SetArray(battleUI, "ultimateButtons", ultButtons);
        SetRef(battleUI, "hudPrefab", hudPrefab);
        SetRef(battleUI, "hudRoot", hudRoot.GetComponent<RectTransform>());
        SetRef(battleUI, "resultPanel", resultPanel.gameObject);
        SetRef(battleUI, "resultText", resultText);
        SetRef(battleUI, "returnButton", returnButton);

        // ── BattleController ──
        GameObject controllerGo = new GameObject("BattleController");
        BattleController controller = controllerGo.AddComponent<BattleController>();

        // 기본 파티: 세레나, 블레이즈(속도형 → 턴 시스템 시연용), 루미나
        SetArray(controller, "partyData", new Object[]
        {
            LoadCharacter("Serena"), LoadCharacter("Blaze"), LoadCharacter("Lumina")
        });
        SetArray(controller, "enemyData", new Object[]
        {
            LoadCharacter("Enemy_ShadowSoldier"), LoadCharacter("Enemy_ShadowKnight"), LoadCharacter("Enemy_ShadowSoldier")
        });
        SetArray(controller, "allySpawnPoints", allySpawns);
        SetArray(controller, "enemySpawnPoints", enemySpawns);
        SetRef(controller, "unitPrefab", unitPrefab);
        SetRef(controller, "battleUI", battleUI);
        SetRef(controller, "battleCamera", cam);

        EditorSceneManager.SaveScene(scene, BattleScenePath);
    }

    private static UltimateButton CreateUltimateButton(Transform parent, string name)
    {
        TextMeshProUGUI nameLabel;
        Button button = CreateButton(parent, name, "이름", 16, new Color(0.18f, 0.2f, 0.3f), out nameLabel);

        // 버튼이 만든 기본 라벨을 "이름" 표시용으로 위쪽에 배치
        Place(nameLabel.gameObject, TopCenter, TopCenter, new Vector2(0f, -6f), new Vector2(120f, 22f));

        Image glow = CreateImage(button.transform, "ReadyGlow", new Color(1f, 0.85f, 0.2f, 0.35f), false, uiSprite);
        Stretch(glow.gameObject);
        glow.transform.SetAsFirstSibling(); // 글자 뒤에 그려지도록

        RectTransform energyFill;
        GameObject energyBg = CreateBar(button.transform, "EnergyBg", new Vector2(110f, 8f), new Color(0.35f, 0.8f, 1f), out energyFill);
        Place(energyBg, BottomCenter, BottomCenter, new Vector2(0f, 10f), new Vector2(110f, 8f));

        TextMeshProUGUI energyText = CreateText(button.transform, "Txt_Energy", "0/0", 12, TextAlignmentOptions.Center, Color.white);
        Place(energyText.gameObject, Center, Center, new Vector2(0f, -6f), new Vector2(120f, 20f));

        UltimateButton ult = button.gameObject.AddComponent<UltimateButton>();
        SetRef(ult, "button", button);
        SetRef(ult, "nameText", nameLabel);
        SetRef(ult, "energyFill", energyFill);
        SetRef(ult, "energyText", energyText);
        SetRef(ult, "readyGlow", glow.gameObject);
        return ult;
    }

    // ═════════════════════════════════════════════
    // 공통 도우미
    // ═════════════════════════════════════════════

    // 자주 쓰는 앵커 위치
    private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    private static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
    private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
    private static readonly Vector2 TopRight = new Vector2(1f, 1f);
    private static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
    private static readonly Vector2 BottomRight = new Vector2(1f, 0f);
    private static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);

    private static GameObject CreateCanvas(string name, int sortingOrder)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(854f, 480f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        go.AddComponent<GraphicRaycaster>();
        return go;
    }

    private static GameObject CreateSafeArea(Transform canvas)
    {
        GameObject safeArea = CreateUIObject(canvas, "SafeArea");
        Stretch(safeArea);
        safeArea.AddComponent<SafeAreaFitter>();
        return safeArea;
    }

    private static void CreateEventSystem()
    {
        GameObject go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        // 새 Input System을 쓰는 프로젝트 (Unity 6 기본)
        System.Type module = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        if (module != null)
        {
            go.AddComponent(module);
            return;
        }
#endif
        go.AddComponent<StandaloneInputModule>();
    }

    private static GameObject CreateUIObject(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return go;
    }

    private static Image CreateImage(Transform parent, string name, Color color, bool raycastTarget, Sprite sprite)
    {
        GameObject go = CreateUIObject(parent, name);
        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        if (sprite != null)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
        }
        return image;
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size,
                                              TextAlignmentOptions alignment, Color color)
    {
        GameObject go = CreateUIObject(parent, name);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.raycastTarget = false; // 글자가 터치를 가로채지 않도록
        return tmp;
    }

    private static Button CreateButton(Transform parent, string name, string label, float fontSize, Color color,
                                       out TextMeshProUGUI labelText)
    {
        Image image = CreateImage(parent, name, color, true, uiSprite);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        labelText = CreateText(image.transform, "Text", label, fontSize, TextAlignmentOptions.Center, Color.white);
        Stretch(labelText.gameObject);
        return button;
    }

    /// <summary>배경 + 채움 막대. 채움 막대는 Pivot X = 0 (왼쪽부터 채워짐)</summary>
    private static GameObject CreateBar(Transform parent, string name, Vector2 size, Color fillColor, out RectTransform fill)
    {
        Image bg = CreateImage(parent, name, BarBg, false, null);
        bg.GetComponent<RectTransform>().sizeDelta = size;

        Image fillImage = CreateImage(bg.transform, name.Replace("Bg", "") + "Fill", fillColor, false, null);
        fill = fillImage.GetComponent<RectTransform>();
        fill.pivot = new Vector2(0f, 0.5f);
        Stretch(fillImage.gameObject);
        return bg.gameObject;
    }

    private static Transform CreatePoint(Transform parent, string name, Vector3 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        return go.transform;
    }

    /// <summary>앵커/피벗/위치/크기를 한 번에 지정</summary>
    private static void Place(GameObject go, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    /// <summary>부모 크기에 꽉 차게 늘리기 (피벗은 유지)</summary>
    private static void Stretch(GameObject go)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
    }

    private static CharacterData LoadCharacter(string fileName)
    {
        string path = CharactersFolder + "/" + fileName + ".asset";
        CharacterData data = AssetDatabase.LoadAssetAtPath<CharacterData>(path);
        if (data == null) Debug.LogError("[SceneAutoBuilder] 캐릭터 데이터를 찾을 수 없습니다: " + path);
        return data;
    }

    /// <summary>private [SerializeField] 칸에 오브젝트를 연결합니다. (Inspector에서 드래그하는 것과 같음)</summary>
    private static void SetRef(Object target, string fieldName, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(fieldName);
        if (property == null)
        {
            Debug.LogError("[SceneAutoBuilder] " + target.GetType().Name + " 에 '" + fieldName + "' 칸이 없습니다. 스크립트가 바뀌었는지 확인하세요.");
            return;
        }
        property.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>배열/리스트 칸에 여러 오브젝트를 순서대로 연결합니다.</summary>
    private static void SetArray(Object target, string fieldName, IList<Object> values)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(fieldName);
        if (property == null || !property.isArray)
        {
            Debug.LogError("[SceneAutoBuilder] " + target.GetType().Name + " 에 배열 '" + fieldName + "' 칸이 없습니다.");
            return;
        }
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void RegisterScenes()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();

        // Login 씬이 있으면 항상 0번(첫 화면)으로 유지
        if (AssetExists(LoginScenePath)) scenes.Add(new EditorBuildSettingsScene(LoginScenePath, true));
        scenes.Add(new EditorBuildSettingsScene(TitleScenePath, true));
        scenes.Add(new EditorBuildSettingsScene(BattleScenePath, true));

        // 기존에 등록된 다른 씬은 뒤에 그대로 유지
        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            if (existing.path != LoginScenePath && existing.path != TitleScenePath && existing.path != BattleScenePath)
            {
                scenes.Add(existing);
            }
        }
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private static bool AssetExists(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Object>(path) != null;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
#endif
