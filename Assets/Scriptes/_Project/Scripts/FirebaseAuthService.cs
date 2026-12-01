using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// [역할]
/// Firebase 익명 로그인만 담당합니다. (REST API 방식, Web 빌드에서도 동작)
/// - LoginUI가 SignIn()을 호출해서 로그인
/// - AdStatsLogger가 IdToken, Uid를 가져다 Firebase에 기록할 때 사용
/// - 로그인 토큰은 1시간마다 만료되므로, EnsureValidToken()이 자동으로 갱신
/// - 로그인 정보(refresh token)를 저장해서, 다시 접속하면 같은 게스트 계정으로 이어짐
///
/// [왜 씬이 바뀌어도 유지되나]
/// Login 씬에서 로그인한 정보를 Title, Battle 씬에서도 써야 하므로 DontDestroyOnLoad로 유지합니다.
/// 다른 스크립트는 FirebaseAuthService.Instance로 접근합니다.
/// (Title이나 Battle 씬에서 바로 Play하면 Instance가 null일 수 있음)
///
/// [붙이는 곳]
/// Login 씬의 최상위 빈 오브젝트 "FirebaseAuthService"에 붙이고 Web Api Key를 입력합니다.
/// </summary>
public class FirebaseAuthService : MonoBehaviour
{
    public static FirebaseAuthService Instance { get; private set; }

    [Header("Firebase 설정")]
    [Tooltip("Firebase 콘솔 → 프로젝트 설정 → 일반 → 웹 앱의 firebaseConfig 안 apiKey 값 (AIzaSy...로 시작)")]
    [SerializeField] private string webApiKey = "";

    [Tooltip("체크하면 로그인 과정을 Console에 출력합니다.")]
    [SerializeField] private bool verboseLog = true;

    // 저장 키
    private const string KeyRefreshToken = "astral_fb_refresh_token";

    // 로그인 상태
    private string idToken;
    private string uid;
    private float tokenExpireTime;
    private bool signedIn;        // 이번 실행에서 로그인에 성공했는지 (로그인 없이 시작하면 false)
    private bool busy;            // 로그인/갱신 진행 중

    // ─────────────────────────────────────────────
    // 다른 스크립트가 읽는 값
    // ─────────────────────────────────────────────

    /// <summary>웹 API 키가 입력되어 있는지</summary>
    public bool IsConfigured { get { return !string.IsNullOrWhiteSpace(webApiKey); } }

    /// <summary>이번 실행에서 로그인했는지</summary>
    public bool IsSignedIn { get { return signedIn; } }

    /// <summary>지금 바로 쓸 수 있는 토큰이 있는지</summary>
    public bool HasValidToken { get { return signedIn && !string.IsNullOrEmpty(idToken) && Time.realtimeSinceStartup < tokenExpireTime; } }

    /// <summary>예전에 로그인한 적이 있는 브라우저/기기인지 (이어하기 표시용)</summary>
    public bool HasSavedAccount { get { return !string.IsNullOrEmpty(PlayerPrefs.GetString(KeyRefreshToken, "")); } }

    public string IdToken { get { return idToken; } }
    public string Uid { get { return uid; } }

    /// <summary>마지막 실패 이유 (화면 표시용)</summary>
    public string LastError { get; private set; }

    // ── Firebase Auth REST 응답 형식 (JsonUtility로 읽기 위한 클래스) ──
    // JsonUtility가 값을 채우므로 "값이 할당되지 않음" 경고를 끕니다.
#pragma warning disable 0649
    [Serializable]
    private class SignUpResponse
    {
        public string idToken;
        public string refreshToken;
        public string localId;
        public string expiresIn;
    }

    [Serializable]
    private class RefreshResponse
    {
        public string id_token;
        public string refresh_token;
        public string user_id;
        public string expires_in;
    }
#pragma warning restore 0649

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ─────────────────────────────────────────────
    // 로그인
    // ─────────────────────────────────────────────

    /// <summary>
    /// 익명 로그인을 시작합니다. 끝나면 onFinished(성공 여부)를 호출합니다.
    /// 예전에 로그인한 기록이 있으면 같은 계정으로 이어서 로그인합니다.
    /// </summary>
    public void SignIn(Action<bool> onFinished)
    {
        StartCoroutine(SignInRoutine(onFinished));
    }

    private IEnumerator SignInRoutine(Action<bool> onFinished)
    {
        LastError = "";

        if (!IsConfigured)
        {
            LastError = "웹 API 키가 비어 있습니다.";
            Debug.LogWarning("[FirebaseAuthService] " + LastError);
            if (onFinished != null) onFinished(false);
            yield break;
        }

        while (busy) yield return null;
        busy = true;

        // 1) 예전 계정으로 이어서 로그인 시도
        string savedRefreshToken = PlayerPrefs.GetString(KeyRefreshToken, "");
        if (!string.IsNullOrEmpty(savedRefreshToken))
        {
            yield return RefreshRoutine(savedRefreshToken);
        }

        // 2) 실패했거나 처음이면 새 익명 계정 만들기
        if (!HasValidTokenIgnoringSignedIn())
        {
            yield return SignUpRoutine();
        }

        busy = false;

        signedIn = HasValidTokenIgnoringSignedIn();
        if (signedIn)
        {
            LastError = ""; // 이어하기는 실패했어도 새 계정으로 성공했으면 오류 아님
            if (verboseLog) Debug.Log("[FirebaseAuthService] 로그인 완료 UID: " + uid);
        }

        if (onFinished != null) onFinished(signedIn);
    }

    /// <summary>
    /// 기록 직전에 호출합니다. 토큰이 만료됐으면 자동으로 갱신합니다.
    /// "로그인 없이 시작"을 선택한 경우에는 아무것도 하지 않습니다.
    /// </summary>
    public IEnumerator EnsureValidToken()
    {
        if (!signedIn) yield break;

        while (busy) yield return null;
        if (HasValidToken) yield break;

        busy = true;
        string savedRefreshToken = PlayerPrefs.GetString(KeyRefreshToken, "");
        if (!string.IsNullOrEmpty(savedRefreshToken))
        {
            yield return RefreshRoutine(savedRefreshToken);
        }
        busy = false;
    }

    private bool HasValidTokenIgnoringSignedIn()
    {
        return !string.IsNullOrEmpty(idToken) && Time.realtimeSinceStartup < tokenExpireTime;
    }

    private IEnumerator SignUpRoutine()
    {
        string url = "https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=" + webApiKey.Trim();
        string response = null;

        yield return Post(url, "{\"returnSecureToken\":true}", "application/json", "익명 계정 생성",
                          text => response = text);
        if (response == null) yield break;

        SignUpResponse data = JsonUtility.FromJson<SignUpResponse>(response);
        SaveToken(data.idToken, data.refreshToken, data.localId, data.expiresIn);
    }

    private IEnumerator RefreshRoutine(string refreshToken)
    {
        string url = "https://securetoken.googleapis.com/v1/token?key=" + webApiKey.Trim();
        string body = "grant_type=refresh_token&refresh_token=" + UnityWebRequest.EscapeURL(refreshToken);
        string response = null;

        yield return Post(url, body, "application/x-www-form-urlencoded", "로그인 갱신",
                          text => response = text);

        if (response == null)
        {
            // 저장된 정보가 만료/삭제된 경우 → 지워서 다음엔 새 계정으로 로그인
            PlayerPrefs.DeleteKey(KeyRefreshToken);
            yield break;
        }

        RefreshResponse data = JsonUtility.FromJson<RefreshResponse>(response);
        SaveToken(data.id_token, data.refresh_token, data.user_id, data.expires_in);
    }

    private void SaveToken(string newIdToken, string newRefreshToken, string newUid, string expiresIn)
    {
        idToken = newIdToken;
        uid = newUid;

        int seconds;
        if (!int.TryParse(expiresIn, out seconds)) seconds = 3600;
        tokenExpireTime = Time.realtimeSinceStartup + seconds - 60f; // 만료 1분 전에 미리 갱신

        if (!string.IsNullOrEmpty(newRefreshToken))
        {
            PlayerPrefs.SetString(KeyRefreshToken, newRefreshToken);
            PlayerPrefs.Save();
        }
    }

    private IEnumerator Post(string url, string body, string contentType, string label, Action<string> onSuccess)
    {
        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", contentType);
            request.timeout = 10;

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                if (verboseLog) Debug.Log("[FirebaseAuthService] 성공: " + label);
                if (onSuccess != null) onSuccess(request.downloadHandler.text);
            }
            else
            {
                LastError = label + " 실패 (" + request.responseCode + ")";
                Debug.LogWarning("[FirebaseAuthService] " + LastError + " " + request.error +
                                 "\n응답: " + request.downloadHandler.text);
            }
        }
    }
}
