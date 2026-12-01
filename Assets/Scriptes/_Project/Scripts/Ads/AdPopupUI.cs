using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// [역할]
/// 광고 재생을 "흉내 내는" 전체 화면 팝업입니다. (실제 광고 SDK 아님)
/// - 보상형: 처음부터 [건너뛰기] 가능하지만, 끝까지 보지 않으면 보상 없음
/// - 전면: 끝날 때까지 닫을 수 없고, 끝나면 [닫기]가 나타남
///
/// [중도 이탈 방지]
/// 브라우저 탭을 다른 곳으로 돌리면 게임이 멈췄다가 돌아올 때 한 번에 시간이 크게 흐를 수 있습니다.
/// 한 프레임에 최대 0.1초만 진행되도록 막아서, 실제로 15초를 보고 있어야 완료되도록 했습니다.
///
/// [붙이는 곳]
/// AdService 오브젝트 아래의 AdCanvas에 붙입니다. 이 오브젝트는 항상 켜져 있어야 하고,
/// 실제로 보였다 숨겨지는 것은 popupRoot(패널)입니다.
/// </summary>
public class AdPopupUI : MonoBehaviour
{
    public enum AdType
    {
        Interstitial, // 전면 광고
        Rewarded      // 보상형 광고
    }

    [Header("연결")]
    [Tooltip("보였다 숨겨지는 전체 화면 패널")]
    [SerializeField] private GameObject popupRoot;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private TextMeshProUGUI infoText;

    [Tooltip("진행 막대. Pivot X를 0으로 설정하세요.")]
    [SerializeField] private RectTransform progressFill;

    [SerializeField] private Button closeButton;
    [SerializeField] private TextMeshProUGUI closeButtonLabel;

    private AdType currentType;
    private float duration;
    private float elapsed;
    private bool isPlaying;
    private bool canCloseEarly;
    private Action<bool> onFinished; // true = 끝까지 봄

    public bool IsPlaying { get { return isPlaying; } }

    private void Awake()
    {
        popupRoot.SetActive(false);
        closeButton.onClick.AddListener(HandleCloseClicked);
    }

    /// <summary>
    /// 광고 재생 시작
    /// </summary>
    /// <param name="type">광고 종류</param>
    /// <param name="seconds">재생 시간</param>
    /// <param name="allowCloseEarly">끝나기 전에 닫기 버튼을 보여줄지</param>
    /// <param name="finished">끝났을 때 호출 (true = 끝까지 시청)</param>
    public void Play(AdType type, float seconds, bool allowCloseEarly, Action<bool> finished)
    {
        currentType = type;
        duration = Mathf.Max(0.1f, seconds);
        elapsed = 0f;
        canCloseEarly = allowCloseEarly;
        onFinished = finished;
        isPlaying = true;

        titleText.text = type == AdType.Rewarded ? "보상형 광고 (시뮬레이션)" : "전면 광고 (시뮬레이션)";
        infoText.text = type == AdType.Rewarded
            ? "끝까지 시청하면 보상이 지급됩니다."
            : "광고가 끝나면 닫을 수 있습니다.";

        popupRoot.SetActive(true);
        UpdateView();
    }

    private void Update()
    {
        if (!isPlaying) return;

        // 탭 전환 등으로 시간이 한 번에 크게 흐르는 것을 막기 위해 프레임당 최대 0.1초
        elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        UpdateView();
    }

    private void UpdateView()
    {
        bool done = elapsed >= duration;
        float ratio = Mathf.Clamp01(elapsed / duration);

        if (progressFill != null) progressFill.localScale = new Vector3(ratio, 1f, 1f);

        int remain = Mathf.CeilToInt(Mathf.Max(0f, duration - elapsed));
        timeText.text = done ? "시청 완료" : remain + "초";

        // 닫기 버튼 표시 / 문구
        closeButton.gameObject.SetActive(done || canCloseEarly);
        if (closeButtonLabel != null)
        {
            if (done)
            {
                closeButtonLabel.text = currentType == AdType.Rewarded ? "보상 받고 닫기" : "닫기";
            }
            else
            {
                closeButtonLabel.text = "건너뛰기 (보상 없음)";
            }
        }
    }

    private void HandleCloseClicked()
    {
        if (!isPlaying) return;

        bool completed = elapsed >= duration;
        isPlaying = false;
        popupRoot.SetActive(false);

        // 콜백을 먼저 비워둔 뒤 호출 (콜백 안에서 다시 Play를 불러도 안전하도록)
        Action<bool> callback = onFinished;
        onFinished = null;
        if (callback != null) callback(completed);
    }
}
