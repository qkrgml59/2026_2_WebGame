using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [역할]
/// 전투 화면의 UI를 담당합니다. 전투 "판단"은 하지 않고 보여주기와 버튼 전달만 합니다.
/// - 현재 차례, 턴 순서(행동 수치), 전투 기록 표시
/// - 평타 / 스킬 버튼 → BattleController에 전달
/// - 필살기 버튼 3개 관리
/// - 유닛 머리 위 HUD 생성
/// - 승리/패배 결과창, 타이틀로 돌아가기 (전면 광고 빈도 제한 적용)
///
/// [연결]
/// 버튼의 OnClick은 이 스크립트가 코드로 연결합니다. Inspector의 OnClick 목록은 비워두세요.
/// </summary>
public class BattleUI : MonoBehaviour
{
    [Header("턴 정보")]
    [SerializeField] private TextMeshProUGUI currentTurnText;
    [SerializeField] private TextMeshProUGUI turnOrderText;
    [SerializeField] private TextMeshProUGUI battleLogText;

    [Tooltip("전투 기록에 남길 최대 줄 수")]
    [SerializeField] private int maxLogLines = 3;

    [Header("명령 버튼 (아군 차례에만 표시)")]
    [SerializeField] private GameObject commandPanel;
    [SerializeField] private Button basicAttackButton;
    [SerializeField] private TextMeshProUGUI basicAttackLabel;
    [SerializeField] private Button skillButton;
    [SerializeField] private TextMeshProUGUI skillLabel;

    [Header("필살기 버튼 (아군 수만큼, 왼쪽부터 순서대로)")]
    [SerializeField] private UltimateButton[] ultimateButtons;

    [Header("머리 위 HUD")]
    [SerializeField] private UnitHud hudPrefab;
    [Tooltip("HUD들이 생성될 부모 오브젝트 (Canvas 아래 빈 오브젝트)")]
    [SerializeField] private RectTransform hudRoot;

    [Header("대상 표시 색")]
    [SerializeField] private Color enemyTargetColor = new Color(1f, 0.35f, 0.35f);
    [SerializeField] private Color allyTargetColor = new Color(0.4f, 1f, 0.5f);

    [Header("결과창")]
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TextMeshProUGUI resultText;
    [SerializeField] private Button returnButton;
    [SerializeField] private string titleSceneName = "Title";

    private BattleController controller;
    private readonly List<UnitHud> huds = new List<UnitHud>();
    private readonly Queue<string> logLines = new Queue<string>();

    private void Awake()
    {
        // 시작할 때는 명령 버튼과 결과창을 숨깁니다.
        if (commandPanel != null) commandPanel.SetActive(false);
        if (resultPanel != null) resultPanel.SetActive(false);

        basicAttackButton.onClick.AddListener(HandleBasicAttackClicked);
        skillButton.onClick.AddListener(HandleSkillClicked);
        returnButton.onClick.AddListener(HandleReturnClicked);
    }

    /// <summary>BattleController가 유닛 생성 후 한 번 호출합니다.</summary>
    public void Setup(BattleController battleController, List<BattleUnit> allies, List<BattleUnit> enemies, Camera cam)
    {
        controller = battleController;

        // 머리 위 HUD 생성
        foreach (BattleUnit unit in allies) CreateHud(unit, cam);
        foreach (BattleUnit unit in enemies) CreateHud(unit, cam);

        // 필살기 버튼 연결 (아군 수보다 버튼이 많으면 남는 버튼은 숨김)
        for (int i = 0; i < ultimateButtons.Length; i++)
        {
            if (i < allies.Count) ultimateButtons[i].Bind(allies[i], controller.OnUltimatePressed);
            else ultimateButtons[i].gameObject.SetActive(false);
        }
    }

    private void CreateHud(BattleUnit unit, Camera cam)
    {
        if (hudPrefab == null || hudRoot == null) return;
        UnitHud hud = Instantiate(hudPrefab, hudRoot);
        hud.Bind(unit, cam);
        huds.Add(hud);
    }

    private void Update()
    {
        // 필살기 버튼의 게이지와 눌림 가능 여부를 매 프레임 갱신
        if (controller == null) return;
        bool canUse = controller.CanUseUltimate;
        foreach (UltimateButton button in ultimateButtons)
        {
            if (button.gameObject.activeSelf) button.Refresh(canUse);
        }
    }

    // ─────────────────────────────────────────────
    // 표시
    // ─────────────────────────────────────────────

    /// <summary>현재 차례 유닛 표시 + 해당 HUD 이름 강조</summary>
    public void ShowCurrentUnit(BattleUnit unit)
    {
        if (currentTurnText != null)
        {
            string side = unit.IsEnemy ? "<color=#FF6666>적</color>" : "<color=#66CCFF>아군</color>";
            currentTurnText.text = side + " " + unit.DisplayName + "의 차례";
        }

        foreach (UnitHud hud in huds)
        {
            if (hud != null) hud.SetCurrentTurn(hud.Unit == unit);
        }
    }

    /// <summary>앞으로의 턴 순서를 행동 수치와 함께 표시</summary>
    public void ShowTurnOrder(List<TurnPreviewEntry> order)
    {
        if (turnOrderText == null) return;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("<b>행동 순서</b>");
        for (int i = 0; i < order.Count; i++)
        {
            TurnPreviewEntry entry = order[i];
            string color = entry.unit.IsEnemy ? "#FF8888" : "#88DDFF";
            string marker = i == 0 ? "▶ " : "   ";
            sb.Append(marker)
              .Append("<color=").Append(color).Append(">")
              .Append(entry.unit.DisplayName)
              .Append("</color> <size=70%>AV ")
              .Append(Mathf.RoundToInt(entry.actionValue))
              .AppendLine("</size>");
        }
        turnOrderText.text = sb.ToString();
    }

    /// <summary>전투 기록 한 줄 추가 (오래된 줄은 지움)</summary>
    public void AddLog(string message)
    {
        logLines.Enqueue(message);
        while (logLines.Count > maxLogLines) logLines.Dequeue();
        if (battleLogText != null) battleLogText.text = string.Join("\n", logLines.ToArray());
    }

    /// <summary>아군 차례: 평타/스킬 버튼에 그 캐릭터의 스킬 이름을 넣고 표시</summary>
    public void ShowCommands(BattleUnit unit)
    {
        if (commandPanel == null) return;

        CharacterData data = unit.Data;
        if (basicAttackLabel != null && data.basicAttack != null)
        {
            basicAttackLabel.text = "평타\n<size=70%>" + data.basicAttack.skillName + " (" + data.basicAttack.TargetLabel + ")</size>";
        }
        if (skillLabel != null && data.skill != null)
        {
            skillLabel.text = "스킬\n<size=70%>" + data.skill.skillName + " (" + data.skill.TargetLabel + ")</size>";
        }
        skillButton.interactable = data.skill != null;

        commandPanel.SetActive(true);
    }

    public void HideCommands()
    {
        if (commandPanel != null) commandPanel.SetActive(false);
    }

    /// <summary>선택된 적(빨간 ▼)과 아군(초록 ▼) 표시</summary>
    public void UpdateTargetMarkers(BattleUnit enemyTarget, BattleUnit allyTarget)
    {
        foreach (UnitHud hud in huds)
        {
            if (hud == null) continue;
            if (hud.Unit == enemyTarget) hud.SetTargetMarker(true, enemyTargetColor);
            else if (hud.Unit == allyTarget) hud.SetTargetMarker(true, allyTargetColor);
            else hud.SetTargetMarker(false, Color.white);
        }
    }

    public void ClearTargetMarkers()
    {
        foreach (UnitHud hud in huds)
        {
            if (hud != null) hud.SetTargetMarker(false, Color.white);
        }
    }

    /// <summary>승리/패배 결과창 표시</summary>
    public void ShowResult(bool victory)
    {
        if (resultPanel != null) resultPanel.SetActive(true);
        if (resultText != null)
        {
            resultText.text = victory ? "<color=#FFD966>승리!</color>" : "<color=#FF6666>패배...</color>";
        }
        AddLog(victory ? "모든 적을 처치했습니다." : "아군이 모두 쓰러졌습니다.");
    }

    // ─────────────────────────────────────────────
    // 버튼
    // ─────────────────────────────────────────────

    private void HandleBasicAttackClicked()
    {
        if (controller != null) controller.OnBasicAttackPressed();
    }

    private void HandleSkillClicked()
    {
        if (controller != null) controller.OnSkillPressed();
    }

    /// <summary>
    /// 타이틀로 돌아가기.
    /// AdService가 있으면 전면 광고 조건(빈도 제한)을 확인하고,
    /// 조건을 만족하면 광고를 보여준 뒤, 아니면 바로 타이틀로 이동합니다.
    /// </summary>
    private void HandleReturnClicked()
    {
        returnButton.interactable = false; // 중복 클릭 방지

        if (AdService.Instance != null)
        {
            AdService.Instance.ShowInterstitialIfAllowed(LoadTitleScene);
        }
        else
        {
            LoadTitleScene();
        }
    }

    private void LoadTitleScene()
    {
        SceneManager.LoadScene(titleSceneName);
    }
}
