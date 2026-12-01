using UnityEngine;

/// <summary>
/// [역할]
/// 모바일 기기의 노치(카메라 홈), 펀치홀, 둥근 모서리 때문에
/// UI가 가려지지 않도록, 이 오브젝트의 RectTransform을
/// 화면의 "안전 영역(Safe Area)" 안으로 맞춰주는 스크립트입니다.
///
/// [사용 방법]
/// 1. Canvas 아래에 빈 UI 오브젝트(예: "SafeArea")를 만듭니다.
/// 2. 이 스크립트를 그 오브젝트에 붙입니다.
/// 3. 버튼, 텍스트 등 "가려지면 안 되는 UI"는 모두 SafeArea의 자식으로 넣습니다.
/// 4. 배경 이미지처럼 화면 끝까지 꽉 채워야 하는 것은 SafeArea 밖(Canvas 바로 아래)에 둡니다.
///
/// [참고]
/// - 게임 실행 중(Play 모드)에만 동작합니다. 편집 모드에서는 앵커를 바꾸지 않습니다.
/// - 에디터의 일반 Game 뷰에는 노치가 없으므로 변화가 보이지 않는 것이 정상입니다.
///   Game 뷰 상단의 "Simulator" 탭에서 노치가 있는 기기를 골라 테스트하세요.
/// </summary>
[RequireComponent(typeof(RectTransform))] // RectTransform이 없는 오브젝트에는 붙일 수 없도록 막습니다.
public class SafeAreaFitter : MonoBehaviour
{
    // ─────────────────────────────────────────────
    // Inspector에서 설정하는 값
    // ─────────────────────────────────────────────

    [Tooltip("체크하면 화면 왼쪽/오른쪽의 노치 영역을 피합니다.\n가로 모드 게임에서는 노치가 주로 좌우에 있으므로 켜두는 것을 권장합니다.")]
    [SerializeField] private bool applyLeftRight = true;

    [Tooltip("체크하면 화면 위/아래의 안전 영역(제스처 바 등)을 피합니다.")]
    [SerializeField] private bool applyTopBottom = true;

    [Tooltip("체크하면 Safe Area가 적용될 때마다 Console 창에 값을 출력합니다. 테스트할 때만 켜세요.")]
    [SerializeField] private bool logChanges = false;

    // ─────────────────────────────────────────────
    // 내부에서 사용하는 값 (Inspector에 보이지 않음)
    // ─────────────────────────────────────────────

    // 이 오브젝트의 RectTransform (UI 위치와 크기를 담당하는 컴포넌트)
    private RectTransform rectTransform;

    // 마지막으로 적용한 값들. 값이 바뀌었을 때만 다시 계산하기 위해 저장해 둡니다.
    private Rect lastSafeArea = new Rect(0, 0, 0, 0);
    private Vector2Int lastScreenSize = Vector2Int.zero;
    private ScreenOrientation lastOrientation = ScreenOrientation.AutoRotation;

    private void Awake()
    {
        // 같은 오브젝트에 있는 RectTransform을 가져옵니다.
        rectTransform = GetComponent<RectTransform>();

        // 시작하자마자 한 번 적용합니다.
        ApplySafeArea();
    }

    private void Update()
    {
        // 화면을 Landscape Left ↔ Right로 돌리면 노치 위치가 반대쪽으로 바뀝니다.
        // 그래서 매 프레임 "바뀌었는지"만 가볍게 확인하고, 바뀌었을 때만 다시 계산합니다.
        bool safeAreaChanged = Screen.safeArea != lastSafeArea;
        bool screenSizeChanged = Screen.width != lastScreenSize.x || Screen.height != lastScreenSize.y;
        bool orientationChanged = Screen.orientation != lastOrientation;

        if (safeAreaChanged || screenSizeChanged || orientationChanged)
        {
            ApplySafeArea();
        }
    }

    /// <summary>
    /// 현재 화면의 Safe Area를 읽어서 RectTransform의 앵커(Anchor)에 적용합니다.
    /// </summary>
    private void ApplySafeArea()
    {
        // 현재 값을 기억해 둡니다. (다음 Update에서 비교용)
        Rect safeArea = Screen.safeArea;
        lastSafeArea = safeArea;
        lastScreenSize = new Vector2Int(Screen.width, Screen.height);
        lastOrientation = Screen.orientation;

        // 화면 크기가 0이면 계산할 수 없으므로 중단합니다. (드물게 시작 직후 발생)
        if (Screen.width <= 0 || Screen.height <= 0)
        {
            return;
        }

        // 좌우를 적용하지 않는 경우: 가로 방향은 화면 전체를 사용합니다.
        if (!applyLeftRight)
        {
            safeArea.x = 0;
            safeArea.width = Screen.width;
        }

        // 위아래를 적용하지 않는 경우: 세로 방향은 화면 전체를 사용합니다.
        if (!applyTopBottom)
        {
            safeArea.y = 0;
            safeArea.height = Screen.height;
        }

        // Safe Area는 "픽셀" 단위입니다.
        // 앵커는 0~1 사이의 "비율" 단위이므로 화면 크기로 나눠서 변환합니다.
        Vector2 anchorMin = safeArea.position;                   // 안전 영역의 왼쪽 아래 모서리
        Vector2 anchorMax = safeArea.position + safeArea.size;   // 안전 영역의 오른쪽 위 모서리

        anchorMin.x /= Screen.width;
        anchorMin.y /= Screen.height;
        anchorMax.x /= Screen.width;
        anchorMax.y /= Screen.height;

        // 앵커를 안전 영역에 맞추고, 여백(Offset)은 0으로 만들어 영역을 꽉 채웁니다.
        rectTransform.anchorMin = anchorMin;
        rectTransform.anchorMax = anchorMax;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        if (logChanges)
        {
            Debug.Log($"[SafeAreaFitter] 화면 {Screen.width}x{Screen.height}, 방향 {Screen.orientation}, " +
                      $"SafeArea {safeArea}, 앵커 Min {anchorMin} / Max {anchorMax}");
        }
    }
}
