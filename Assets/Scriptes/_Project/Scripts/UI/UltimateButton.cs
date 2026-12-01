using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [역할]
/// 화면 하단의 아군 1명당 1개씩 있는 필살기 버튼입니다.
/// 에너지 게이지를 보여주고, 에너지가 가득 차면 눌러서 필살기를 사용합니다.
///
/// [연결]
/// BattleUI의 Ultimate Buttons 배열에 3개를 순서대로 넣습니다.
/// 버튼의 OnClick은 코드에서 연결하므로 Inspector의 OnClick 목록은 비워두세요.
///
/// [게이지 방식]
/// Energy Fill 오브젝트의 Pivot X를 0으로 설정해야 왼쪽부터 채워집니다.
/// </summary>
public class UltimateButton : MonoBehaviour
{
    [Header("연결 (자식 오브젝트)")]
    [SerializeField] private Button button;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private RectTransform energyFill;
    [SerializeField] private TextMeshProUGUI energyText;

    [Tooltip("에너지가 가득 찼을 때 켜지는 강조 표시 (선택 사항, 비워도 됨)")]
    [SerializeField] private GameObject readyGlow;

    private BattleUnit unit;
    private Action<BattleUnit> onPressed;

    /// <summary>버튼과 아군 유닛을 연결합니다.</summary>
    public void Bind(BattleUnit battleUnit, Action<BattleUnit> pressedCallback)
    {
        unit = battleUnit;
        onPressed = pressedCallback;

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(HandleClick);

        if (nameText != null) nameText.text = unit.DisplayName;
        gameObject.SetActive(true);
    }

    private void HandleClick()
    {
        if (unit != null && onPressed != null) onPressed(unit);
    }

    /// <summary>
    /// 매 프레임 BattleUI가 호출합니다.
    /// inputAllowed: 지금 필살기를 쓸 수 있는 타이밍인지 (BattleController.CanUseUltimate)
    /// </summary>
    public void Refresh(bool inputAllowed)
    {
        if (unit == null) return;

        float ratio = unit.MaxEnergy > 0 ? (float)unit.CurrentEnergy / unit.MaxEnergy : 0f;
        if (energyFill != null) energyFill.localScale = new Vector3(ratio, 1f, 1f);
        if (energyText != null) energyText.text = unit.IsAlive ? unit.CurrentEnergy + "/" + unit.MaxEnergy : "전투 불능";

        bool ready = unit.IsAlive && unit.IsEnergyFull;
        if (readyGlow != null) readyGlow.SetActive(ready);
        button.interactable = ready && inputAllowed;
    }
}
