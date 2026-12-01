using TMPro;
using UnityEngine;

/// <summary>
/// [역할]
/// 유닛 머리 위를 따라다니는 이름 / HP바 / 에너지바 / 대상 표시(▼)입니다.
/// BattleUI가 유닛 수만큼 프리팹으로 생성해서 Bind()로 유닛과 연결합니다.
///
/// [게이지 방식]
/// Image의 Filled 타입 대신, 채움 막대(Fill)의 가로 크기(Scale X)를 0~1로 바꿉니다.
/// 그래서 Fill 오브젝트의 Pivot X를 반드시 0(왼쪽)으로 설정해야 왼쪽부터 채워집니다.
///
/// [주의]
/// Canvas의 Render Mode가 Screen Space - Overlay일 때를 기준으로 작성했습니다.
/// </summary>
public class UnitHud : MonoBehaviour
{
    [Header("연결 (UnitHud 프리팹 안의 자식 오브젝트)")]
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private RectTransform hpFill;
    [SerializeField] private TextMeshProUGUI hpText;

    [Tooltip("에너지바 전체(배경 포함). 적은 에너지가 없으므로 자동으로 숨깁니다.")]
    [SerializeField] private GameObject energyBarRoot;
    [SerializeField] private RectTransform energyFill;

    [Tooltip("대상으로 선택되면 보이는 ▼ 표시")]
    [SerializeField] private TextMeshProUGUI targetMarker;

    [Header("색상")]
    [SerializeField] private Color normalNameColor = Color.white;
    [SerializeField] private Color currentTurnNameColor = new Color(1f, 0.85f, 0.2f);

    private BattleUnit unit;
    private Camera targetCamera;
    private RectTransform rectTransform;

    public BattleUnit Unit { get { return unit; } }

    /// <summary>이 HUD가 보여줄 유닛을 연결합니다.</summary>
    public void Bind(BattleUnit battleUnit, Camera cam)
    {
        unit = battleUnit;
        targetCamera = cam;
        rectTransform = GetComponent<RectTransform>();

        unit.Changed += HandleUnitChanged;

        if (energyBarRoot != null) energyBarRoot.SetActive(!unit.IsEnemy && unit.MaxEnergy > 0);
        if (nameText != null) nameText.text = unit.DisplayName;

        SetTargetMarker(false, Color.white);
        SetCurrentTurn(false);
        HandleUnitChanged(unit);
    }

    private void OnDestroy()
    {
        if (unit != null) unit.Changed -= HandleUnitChanged;
    }

    /// <summary>HP/에너지가 바뀔 때마다 게이지를 갱신합니다.</summary>
    private void HandleUnitChanged(BattleUnit changedUnit)
    {
        if (hpFill != null)
        {
            float hpRatio = (float)changedUnit.CurrentHp / changedUnit.MaxHp;
            hpFill.localScale = new Vector3(hpRatio, 1f, 1f);
        }

        if (hpText != null) hpText.text = changedUnit.CurrentHp + " / " + changedUnit.MaxHp;

        if (energyFill != null && changedUnit.MaxEnergy > 0)
        {
            float energyRatio = (float)changedUnit.CurrentEnergy / changedUnit.MaxEnergy;
            energyFill.localScale = new Vector3(energyRatio, 1f, 1f);
        }

        // 쓰러지면 HUD를 숨깁니다.
        if (!changedUnit.IsAlive) gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (unit == null || targetCamera == null) return;

        // 유닛의 머리 위 월드 좌표 → 화면 좌표로 변환해서 HUD를 그 위치로 옮깁니다.
        Vector3 screenPoint = targetCamera.WorldToScreenPoint(unit.HudWorldPosition);

        // 카메라 뒤쪽에 있으면 화면에 그리지 않습니다.
        bool visible = screenPoint.z > 0f;
        rectTransform.localScale = visible ? Vector3.one : Vector3.zero;

        rectTransform.position = new Vector3(screenPoint.x, screenPoint.y, 0f);
    }

    /// <summary>대상 표시(▼)를 켜고 끕니다.</summary>
    public void SetTargetMarker(bool visible, Color color)
    {
        if (targetMarker == null) return;
        targetMarker.gameObject.SetActive(visible);
        targetMarker.color = color;
    }

    /// <summary>지금 차례인 유닛이면 이름을 노란색으로 표시합니다.</summary>
    public void SetCurrentTurn(bool isCurrent)
    {
        if (nameText == null) return;
        nameText.color = isCurrent ? currentTurnNameColor : normalNameColor;
    }
}
