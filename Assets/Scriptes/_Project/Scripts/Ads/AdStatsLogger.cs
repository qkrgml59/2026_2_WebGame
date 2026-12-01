using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// [역할]
/// 광고 이벤트(전면 노출, 보상형 시작/완료/취소)를
/// Firebase Realtime Database의 "adstats" 경로에 기록합니다.
///
/// [로그인]
/// 로그인은 FirebaseAuthService(Login 씬)가 담당합니다.
/// - 로그인한 상태: 로그인 토큰을 붙여서 기록, 플레이어 ID는 익명 사용자 UID
/// - "로그인 없이 시작"을 선택한 상태: 기록하지 않음 (규칙상 거부되므로)
/// - FirebaseAuthService가 아예 없는 경우(Title 씬에서 바로 Play 등):
///   로그인 없이 기록을 시도합니다. 규칙이 잠겨 있으면 실패(401)하는 것이 정상입니다.
///
/// [왜 Firebase SDK가 아니라 REST API인가]
/// Firebase Unity SDK는 Web(WebGL) 빌드를 지원하지 않습니다.
///
/// [기록되는 구조]
/// adstats
///  ├─ totals / interstitial_shown, rewarded_started, rewarded_completed, rewarded_canceled
///  ├─ daily / 2026-12-02 / (같은 항목)
///  ├─ players / (UID) / (같은 항목)
///  └─ logs / (자동 ID) / { event, playerId, date, time }
///
/// [붙이는 곳]
/// Title 씬의 AdService 오브젝트에 함께 붙이고, AdService의 Stats Logger 칸에 연결합니다.
/// </summary>
public class AdStatsLogger : MonoBehaviour
{
    [Header("Firebase 설정")]
    [Tooltip("Realtime Database 주소. firebaseConfig의 databaseURL 값을 그대로 복사하세요.\n" +
             "예: https://프로젝트-default-rtdb.asia-southeast1.firebasedatabase.app")]
    [SerializeField] private string databaseUrl = "";

    [Tooltip("체크를 끄면 Firebase에 기록하지 않습니다. (오프라인 테스트용)")]
    [SerializeField] private bool enableLogging = true;

    [Tooltip("체크하면 전송 결과를 Console에 출력합니다.")]
    [SerializeField] private bool verboseLog = true;

    // Firebase 서버에서 값을 1 증가시키는 특수 값
    private const string IncrementOne = "{\".sv\":{\"increment\":1}}";
    // Firebase 서버 시간을 넣는 특수 값
    private const string ServerTimestamp = "{\".sv\":\"timestamp\"}";

    /// <summary>
    /// 광고 이벤트를 기록합니다.
    /// eventName 예: interstitial_shown, rewarded_started, rewarded_completed, rewarded_canceled
    /// </summary>
    public void LogEvent(string eventName)
    {
        if (!enableLogging) return;

        if (string.IsNullOrWhiteSpace(databaseUrl))
        {
            Debug.LogWarning("[AdStatsLogger] Database Url이 비어 있어 Firebase에 기록하지 않았습니다. (" + eventName + ")");
            return;
        }

        StartCoroutine(SendEventRoutine(eventName));
    }

    private IEnumerator SendEventRoutine(string eventName)
    {
        string authQuery = "";
        string playerId = GameSave.PlayerId;

        FirebaseAuthService auth = FirebaseAuthService.Instance;
        if (auth != null && auth.IsConfigured)
        {
            if (!auth.IsSignedIn)
            {
                Debug.Log("[AdStatsLogger] 로그인 없이 시작한 상태라 기록하지 않습니다. (" + eventName + ")");
                yield break;
            }

            // 토큰이 만료됐으면 자동 갱신
            yield return auth.EnsureValidToken();
            if (!auth.HasValidToken)
            {
                Debug.LogWarning("[AdStatsLogger] 로그인 토큰 갱신에 실패해서 기록하지 못했습니다. (" + eventName + ")");
                yield break;
            }

            authQuery = "?auth=" + auth.IdToken;
            playerId = auth.Uid;
        }

        string baseUrl = databaseUrl.Trim().TrimEnd('/');
        string today = GameSave.Today;

        // 1) 누적 횟수 올리기 (한 번의 요청으로 세 곳을 동시에 +1)
        string countersJson =
            "{" +
            "\"totals/" + eventName + "\":" + IncrementOne + "," +
            "\"daily/" + today + "/" + eventName + "\":" + IncrementOne + "," +
            "\"players/" + playerId + "/" + eventName + "\":" + IncrementOne +
            "}";
        yield return Send(baseUrl + "/adstats.json" + authQuery, "PATCH", countersJson, eventName + " 횟수");

        // 2) 이벤트 기록 한 줄 추가 (POST는 자동 ID로 새 항목을 만듭니다)
        string logJson =
            "{" +
            "\"event\":\"" + eventName + "\"," +
            "\"playerId\":\"" + playerId + "\"," +
            "\"date\":\"" + today + "\"," +
            "\"time\":" + ServerTimestamp +
            "}";
        yield return Send(baseUrl + "/adstats/logs.json" + authQuery, "POST", logJson, eventName + " 로그");
    }

    private IEnumerator Send(string url, string method, string json, string label)
    {
        using (UnityWebRequest request = new UnityWebRequest(url, method))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 10;

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                if (verboseLog) Debug.Log("[AdStatsLogger] 기록 성공: " + label);
            }
            else
            {
                Debug.LogWarning("[AdStatsLogger] 기록 실패: " + label + " / " + request.responseCode + " " + request.error +
                                 "\n응답: " + request.downloadHandler.text);
            }
        }
    }
}
