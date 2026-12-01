using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// [역할]
/// 광고 기능을 한곳에서 관리합니다. (실제 광고 SDK 대신 시뮬레이션)
///
/// 1) 보상형 광고
///    - 15초 시청 완료 시 재화 100 지급, 하루 최대 5회
///    - 중간에 건너뛰면 보상 없음
///    - 광고가 "로딩 중"이거나 "재고 없음(No Fill)"이거나 "오늘 한도 도달"이면
///      CanShowRewarded가 false → 타이틀 화면의 보상 버튼이 숨겨집니다.
///
/// 2) 전면 광고 (빈도 제한)
///    - 전투가 끝나고 타이틀로 돌아갈 때 노출 시도
///    - "전투 N판마다 1회" 그리고 "마지막 노출 후 최소 M초" 두 조건을 모두 만족해야 노출
///
/// 3) 모든 광고 이벤트를 AdStatsLogger를 통해 Firebase adstats에 기록
///
/// [왜 한 개만 존재하고 씬이 바뀌어도 유지되나]
/// 전면 광고의 "몇 판마다", "몇 초마다"를 세려면 타이틀 ↔ 전투 씬을 오가도 값이 유지되어야 합니다.
/// 그래서 Title 씬에 하나만 두고 DontDestroyOnLoad로 유지합니다.
/// 다른 스크립트는 AdService.Instance로 접근합니다. (전투 씬에서 바로 실행하면 null일 수 있음)
///
/// [왜 실제 광고가 아닌가]
/// AdMob, Unity Ads 등 광고 SDK는 Web 빌드를 지원하지 않습니다.
/// 발표는 Cloudflare 웹 주소로 실행하므로, 광고 SDK와 같은 흐름(로드 → 표시 → 완료/취소 콜백)을 시뮬레이션합니다.
/// </summary>
public class AdService : MonoBehaviour
{
    /// <summary>어디서든 접근할 수 있는 단 하나의 AdService</summary>
    public static AdService Instance { get; private set; }

    [Header("연결")]
    [SerializeField] private AdPopupUI popup;
    [SerializeField] private AdStatsLogger statsLogger;

    [Header("보상형 광고")]
    [SerializeField] private float rewardedDuration = 15f;
    [SerializeField] private int rewardAmount = 100;
    [SerializeField] private int rewardedDailyLimit = 5;

    [Header("전면 광고 (빈도 제한)")]
    [SerializeField] private float interstitialDuration = 5f;

    [Tooltip("전투 몇 판마다 1번 노출할지")]
    [SerializeField] private int interstitialEveryNBattles = 2;

    [Tooltip("마지막 전면 광고 후 최소 몇 초가 지나야 다시 노출할지")]
    [SerializeField] private float interstitialMinIntervalSeconds = 60f;

    [Header("광고 로딩 시뮬레이션")]
    [Tooltip("광고를 불러오는 데 걸리는 시간(초). 이 동안 보상 버튼이 숨겨집니다.")]
    [SerializeField] private float loadSeconds = 3f;

    [Tooltip("광고를 불러오는 데 성공할 확률 (0~1). 실패하면 '광고 없음' 상태가 되어 버튼이 숨겨집니다.")]
    [Range(0f, 1f)]
    [SerializeField] private float fillRate = 0.8f;

    [Tooltip("광고 불러오기에 실패했을 때 다시 시도하기까지의 시간(초)")]
    [SerializeField] private float retrySeconds = 5f;

    // 상태
    private bool rewardedLoaded;
    private bool rewardedLoading;
    private bool rewardedNoFill;
    private bool isShowingAd;
    private int battlesSinceInterstitial;
    private float lastInterstitialTime = -99999f;

    // ─────────────────────────────────────────────
    // 다른 스크립트가 읽는 값
    // ─────────────────────────────────────────────
    public int RewardAmount { get { return rewardAmount; } }
    public int RewardedDailyLimit { get { return rewardedDailyLimit; } }
    public int RewardedRemainingToday { get { return Mathf.Max(0, rewardedDailyLimit - GameSave.GetRewardedCountToday()); } }
    public bool IsRewardedLoading { get { return rewardedLoading; } }
    public bool IsRewardedNoFill { get { return rewardedNoFill; } }
    public bool IsShowingAd { get { return isShowingAd; } }

    /// <summary>보상 버튼을 보여줘도 되는가 (광고 준비됨 + 오늘 남은 횟수 있음 + 다른 광고 재생 중 아님)</summary>
    public bool CanShowRewarded
    {
        get { return rewardedLoaded && !isShowingAd && RewardedRemainingToday > 0; }
    }

    private void Awake()
    {
        // 이미 AdService가 있으면(타이틀 씬에 다시 들어온 경우) 새로 생긴 것을 지웁니다.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (popup == null) Debug.LogError("[AdService] Popup(AdPopupUI)이 연결되지 않았습니다.");

        StartCoroutine(LoadRewardedRoutine());
    }

    // ─────────────────────────────────────────────
    // 보상형 광고
    // ─────────────────────────────────────────────

    /// <summary>보상형 광고를 "불러오는" 과정을 흉내 냅니다.</summary>
    private IEnumerator LoadRewardedRoutine()
    {
        rewardedLoading = true;
        rewardedLoaded = false;
        rewardedNoFill = false;

        while (true)
        {
            yield return new WaitForSecondsRealtime(loadSeconds);

            if (UnityEngine.Random.value <= fillRate)
            {
                rewardedLoaded = true;
                rewardedNoFill = false;
                Debug.Log("[AdService] 보상형 광고 준비 완료");
                break;
            }

            // 불러오기 실패 = 보여줄 광고가 없음 → 버튼 숨김 상태로 잠시 대기 후 재시도
            rewardedNoFill = true;
            Debug.Log("[AdService] 보상형 광고 없음(No Fill). " + retrySeconds + "초 후 다시 시도");
            yield return new WaitForSecondsRealtime(retrySeconds);
            rewardedNoFill = false;
        }

        rewardedLoading = false;
    }

    /// <summary>
    /// 보상형 광고를 보여줍니다.
    /// onRewarded: 끝까지 봤을 때 (지급된 보상 수량 전달)
    /// onCanceled: 건너뛰었거나 보여줄 수 없을 때
    /// </summary>
    public void ShowRewarded(Action<int> onRewarded, Action onCanceled)
    {
        if (!CanShowRewarded || popup == null)
        {
            if (onCanceled != null) onCanceled();
            return;
        }

        isShowingAd = true;
        rewardedLoaded = false; // 한 번 본 광고는 소모됨
        Log("rewarded_started");

        popup.Play(AdPopupUI.AdType.Rewarded, rewardedDuration, true, completed =>
        {
            isShowingAd = false;

            if (completed)
            {
                GameSave.AddCurrency(rewardAmount);
                GameSave.IncreaseRewardedCountToday();
                Log("rewarded_completed");
                if (onRewarded != null) onRewarded(rewardAmount);
            }
            else
            {
                Log("rewarded_canceled");
                if (onCanceled != null) onCanceled();
            }

            // 다음 광고 미리 불러오기
            StartCoroutine(LoadRewardedRoutine());
        });
    }

    // ─────────────────────────────────────────────
    // 전면 광고
    // ─────────────────────────────────────────────

    /// <summary>BattleController가 전투가 끝날 때 호출합니다.</summary>
    public void NotifyBattleFinished()
    {
        battlesSinceInterstitial++;
    }

    /// <summary>빈도 제한 조건을 만족하는지</summary>
    public bool CanShowInterstitial
    {
        get
        {
            if (isShowingAd || popup == null) return false;
            bool enoughBattles = battlesSinceInterstitial >= interstitialEveryNBattles;
            bool enoughTime = Time.realtimeSinceStartup - lastInterstitialTime >= interstitialMinIntervalSeconds;
            return enoughBattles && enoughTime;
        }
    }

    /// <summary>
    /// 조건을 만족하면 전면 광고를 보여주고, 아니면 바로 다음으로 넘어갑니다.
    /// 어느 경우든 마지막에 onClosed가 반드시 한 번 호출됩니다.
    /// </summary>
    public void ShowInterstitialIfAllowed(Action onClosed)
    {
        if (!CanShowInterstitial)
        {
            Debug.Log("[AdService] 전면 광고 건너뜀 (빈도 제한): " + GetInterstitialStatusText());
            if (onClosed != null) onClosed();
            return;
        }

        isShowingAd = true;
        battlesSinceInterstitial = 0;
        lastInterstitialTime = Time.realtimeSinceStartup;
        Log("interstitial_shown");

        popup.Play(AdPopupUI.AdType.Interstitial, interstitialDuration, false, completed =>
        {
            isShowingAd = false;
            if (onClosed != null) onClosed();
        });
    }

    /// <summary>타이틀 화면에 표시할 전면 광고 빈도 제한 상태 문구</summary>
    public string GetInterstitialStatusText()
    {
        int battlesLeft = Mathf.Max(0, interstitialEveryNBattles - battlesSinceInterstitial);
        int secondsLeft = Mathf.Max(0, Mathf.CeilToInt(interstitialMinIntervalSeconds - (Time.realtimeSinceStartup - lastInterstitialTime)));

        if (battlesLeft == 0 && secondsLeft == 0) return "전면 광고: 다음 전투 종료 시 노출";
        return "전면 광고: 전투 " + battlesLeft + "판 / " + secondsLeft + "초 후 노출 가능";
    }

    // ─────────────────────────────────────────────

    private void Log(string eventName)
    {
        Debug.Log("[AdService] " + eventName);
        if (statsLogger != null) statsLogger.LogEvent(eventName);
    }
}
