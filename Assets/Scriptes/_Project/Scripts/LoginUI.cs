using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// [역할]
/// 게임 첫 화면(Login 씬)입니다.
/// - [게스트로 시작] → Firebase 익명 로그인 → 성공하면 UID를 잠깐 보여주고 Title 씬으로 이동
/// - 예전에 로그인한 브라우저면 버튼 문구가 [게스트로 이어하기]로 바뀜 (같은 계정)
/// - 로그인 실패 시 버튼이 [다시 시도]로 바뀌고, [로그인 없이 시작] 버튼이 나타남
///   (로그인 없이 시작하면 광고 기록이 Firebase에 남지 않음)
///
/// [연결]
/// 버튼의 OnClick은 코드에서 연결합니다. Inspector의 OnClick 목록은 비워두세요.
/// Offline Start Button은 비워두면 "로그인 없이 시작" 기능 없이 동작합니다.
/// </summary>
public class LoginUI : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private Button guestStartButton;
    [SerializeField] private TextMeshProUGUI guestStartLabel;
    [SerializeField] private TextMeshProUGUI statusText;

    [Tooltip("로그인 실패 시에만 나타나는 버튼 (선택 사항)")]
    [SerializeField] private Button offlineStartButton;

    [Header("이동")]
    [SerializeField] private string titleSceneName = "Title";

    [Tooltip("로그인 성공 후 UID를 보여주는 시간(초)")]
    [SerializeField] private float delayAfterLogin = 1.2f;

    private void Start()
    {
        guestStartButton.onClick.AddListener(HandleGuestStartClicked);
        if (offlineStartButton != null)
        {
            offlineStartButton.onClick.AddListener(HandleOfflineStartClicked);
            offlineStartButton.gameObject.SetActive(false);
        }

        FirebaseAuthService auth = FirebaseAuthService.Instance;
        if (auth == null)
        {
            SetStatus("<color=#FF8888>FirebaseAuthService가 씬에 없습니다.</color>");
            ShowOfflineButton();
            return;
        }

        guestStartLabel.text = auth.HasSavedAccount ? "게스트로 이어하기" : "게스트로 시작";
        SetStatus(auth.HasSavedAccount ? "이전 게스트 계정으로 이어서 시작합니다." : "");
    }

    private void HandleGuestStartClicked()
    {
        FirebaseAuthService auth = FirebaseAuthService.Instance;
        if (auth == null) return;

        guestStartButton.interactable = false;
        if (offlineStartButton != null) offlineStartButton.interactable = false;
        SetStatus("로그인 중...");

        auth.SignIn(success =>
        {
            if (success)
            {
                StartCoroutine(GoToTitleAfterDelay(auth.Uid));
            }
            else
            {
                SetStatus("<color=#FF8888>로그인 실패: " + auth.LastError + "</color>\n인터넷 연결과 Firebase 설정을 확인하세요.");
                guestStartLabel.text = "다시 시도";
                guestStartButton.interactable = true;
                ShowOfflineButton();
            }
        });
    }

    private IEnumerator GoToTitleAfterDelay(string uid)
    {
        SetStatus("<color=#88FF99>로그인 성공</color>\n<size=70%>게스트 ID: " + uid + "</size>");
        yield return new WaitForSeconds(delayAfterLogin);
        SceneManager.LoadScene(titleSceneName);
    }

    private void HandleOfflineStartClicked()
    {
        SceneManager.LoadScene(titleSceneName);
    }

    private void ShowOfflineButton()
    {
        if (offlineStartButton == null) return;
        offlineStartButton.gameObject.SetActive(true);
        offlineStartButton.interactable = true;
    }

    private void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }
}
