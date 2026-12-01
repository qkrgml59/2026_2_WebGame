using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [역할]
/// 게임 시작 화면(타이틀/로비)입니다.
/// - 보유 재화 표시
/// - [전투 시작] → Battle 씬으로 이동
/// - [광고 보고 보상 받기] 버튼: 광고가 준비됐을 때만 보이고, 없으면 숨겨짐
/// - 보상형 광고 남은 횟수 / 전면 광고 빈도 제한 상태 표시
///
/// [연결]
/// 버튼의 OnClick은 코드에서 연결합니다. Inspector의 OnClick 목록은 비워두세요.
/// </summary>
public class TitleUI : MonoBehaviour
{
    [Header("재화")]
    [SerializeField] private TextMeshProUGUI currencyText;

    [Header("전투 시작")]
    [SerializeField] private Button startBattleButton;
    [SerializeField] private string battleSceneName = "Battle";

    [Header("보상형 광고")]
    [Tooltip("광고가 없으면 이 버튼 오브젝트 전체가 숨겨집니다.")]
    [SerializeField] private Button rewardedAdButton;
    [SerializeField] private TextMeshProUGUI rewardedAdButtonLabel;

    [Tooltip("광고 상태 안내 문구 (남은 횟수, 준비 중, 광고 없음 등)")]
    [SerializeField] private TextMeshProUGUI rewardedStatusText;

    [Header("기타 표시")]
    [Tooltip("전면 광고 빈도 제한 상태 (발표 시 빈도 제한을 보여주기 위한 표시, 비워도 됨)")]
    [SerializeField] private TextMeshProUGUI interstitialStatusText;

    [Tooltip("보상 지급/미지급 결과 메시지")]
    [SerializeField] private TextMeshProUGUI messageText;

    private void Start()
    {
        startBattleButton.onClick.AddListener(HandleStartBattleClicked);
        rewardedAdButton.onClick.AddListener(HandleRewardedAdClicked);
        if (messageText != null) messageText.text = "";
        Refresh();
    }

    private void Update()
    {
        // 광고 로딩 상태가 계속 바뀌므로 매 프레임 갱신합니다. (가벼운 작업)
        Refresh();
    }

    private void Refresh()
    {
        if (currencyText != null) currencyText.text = "보유 재화  " + GameSave.Currency.ToString("N0");

        AdService ad = AdService.Instance;

        if (ad == null)
        {
            rewardedAdButton.gameObject.SetActive(false);
            if (rewardedStatusText != null) rewardedStatusText.text = "광고 서비스 없음 (AdService 확인)";
            if (interstitialStatusText != null) interstitialStatusText.text = "";
            return;
        }

        // ★ 핵심: 보여줄 광고가 없으면 버튼 자체를 숨깁니다.
        bool canShow = ad.CanShowRewarded;
        rewardedAdButton.gameObject.SetActive(canShow);

        if (rewardedAdButtonLabel != null)
        {
            rewardedAdButtonLabel.text = "광고 보고 +" + ad.RewardAmount;
        }

        if (rewardedStatusText != null)
        {
            int remain = ad.RewardedRemainingToday;
            int limit = ad.RewardedDailyLimit;

            if (remain <= 0) rewardedStatusText.text = "오늘 광고 보상 한도 도달 (" + limit + "/" + limit + ")";
            else if (ad.IsShowingAd) rewardedStatusText.text = "광고 재생 중...";
            else if (ad.IsRewardedNoFill) rewardedStatusText.text = "지금은 시청 가능한 광고가 없습니다";
            else if (!canShow) rewardedStatusText.text = "광고 불러오는 중...";
            else rewardedStatusText.text = "오늘 남은 광고 보상 " + remain + "/" + limit;
        }

        if (interstitialStatusText != null) interstitialStatusText.text = ad.GetInterstitialStatusText();

        // 광고가 재생 중이면 전투 시작 버튼도 잠급니다.
        startBattleButton.interactable = !ad.IsShowingAd;
    }

    private void HandleStartBattleClicked()
    {
        SceneManager.LoadScene(battleSceneName);
    }

    private void HandleRewardedAdClicked()
    {
        AdService ad = AdService.Instance;
        if (ad == null) return;

        ad.ShowRewarded(
            amount =>
            {
                if (messageText != null) messageText.text = "<color=#FFD966>보상 " + amount + " 지급 완료!</color>";
            },
            () =>
            {
                if (messageText != null) messageText.text = "<color=#FF8888>광고를 끝까지 보지 않아 보상이 지급되지 않았습니다.</color>";
            });
    }
}
