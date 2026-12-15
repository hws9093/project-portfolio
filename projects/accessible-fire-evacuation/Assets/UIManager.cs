using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 모든 UI 패널의 표시/숨김과 데이터 바인딩을 담당한다.
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    // ─── 패널 ────────────────────────────────────────────────
    [Header("패널")]
    [SerializeField] private GameObject titlePanel;
    [SerializeField] private GameObject typeSelectPanel;
    [SerializeField] private GameObject briefingPanel;
    [SerializeField] private GameObject hudPanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject warningPanel;

    // ─── HUD ─────────────────────────────────────────────────
    [Header("HUD")]
    [SerializeField] private Slider hpBar;
    [SerializeField] private Slider smokeBar;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text disabilityLabel;
    [SerializeField] private TMP_Text objectiveText;
    [SerializeField] private TMP_Text warningText;

    // ─── 청각장애 시각 경고 ───────────────────────────────────
    [Header("청각장애 시각 경고")]
    [SerializeField] private GameObject flashAlertIcon;
    [SerializeField] private GameObject exitBlockedIcon;
    [SerializeField] private Image screenFlashImage;
    [SerializeField] private float flashDuration = 0.4f;

    // ─── 결과 UI ─────────────────────────────────────────────
    [Header("결과 UI")]
    [SerializeField] private TMP_Text resultTitleText;
    [SerializeField] private TMP_Text survivalTimeText;
    [SerializeField] private TMP_Text distanceText;
    [SerializeField] private TMP_Text zoneCountText;
    [SerializeField] private TMP_Text exitUsedText;
    [SerializeField] private TMP_Text disabilityResultText;
    [SerializeField] private TMP_Text saveStatusText;

    // ─── 브리핑 텍스트 ───────────────────────────────────────
    [Header("브리핑 텍스트")]
    [SerializeField] private TMP_Text briefingBodyText;
    [SerializeField]
    private string visualBriefing =
        "시야가 제한됩니다.\n연기가 짙어질수록 시야가 더 좁아집니다.\n벽을 따라 이동하고 바닥 유도선을 확인하세요.";
    [SerializeField]
    private string hearingBriefing =
        "경보음과 안내 방송이 들리지 않습니다.\n화면의 시각 경고 아이콘에 집중하세요.";
    [SerializeField]
    private string physicalBriefing =
        "이동이 느립니다. 계단보다 경사로를 이용하세요.\n문을 열 때는 E키를 길게 누르세요.";

    // ─── 내부 ────────────────────────────────────────────────
    private Coroutine warningCoroutine;
    private Coroutine flashCoroutine;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        HideAllPanels();

        if (AudioManager.Instance != null)
            AudioManager.Instance.OnMissedAudioWarning += HandleMissedAudioWarning;
    }

    private void OnDestroy()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.OnMissedAudioWarning -= HandleMissedAudioWarning;
    }

    private void Update()
    {
        UpdateHUD();

        if (Input.GetKeyDown(KeyCode.Escape) &&
            GameManager.Instance?.CurrentState == GameState.Playing)
            GameManager.Instance.ChangeState(GameState.Paused);
    }

    // ════════════════════════════════════════════════════════
    // 패널 전환 API
    // ════════════════════════════════════════════════════════

    public void ShowTitle()
    {
        HideAllPanels();
        titlePanel?.SetActive(true);
    }

    public void ShowTypeSelect()
    {
        HideAllPanels();
        typeSelectPanel?.SetActive(true);
    }

    public void ShowBriefing(DisabilityType type)
    {
        HideAllPanels();
        briefingPanel?.SetActive(true);

        if (briefingBodyText == null) return;

        if (type == DisabilityType.Visual)
            briefingBodyText.text = visualBriefing;
        else if (type == DisabilityType.Hearing)
            briefingBodyText.text = hearingBriefing;
        else if (type == DisabilityType.Physical)
            briefingBodyText.text = physicalBriefing;
        else
            briefingBodyText.text = "";
    }

    public void ShowHUD()
    {
        HideAllPanels();
        hudPanel?.SetActive(true);

        if (disabilityLabel != null && GameManager.Instance != null)
        {
            DisabilityType t = GameManager.Instance.Session.SelectedType;
            if (t == DisabilityType.Visual) disabilityLabel.text = "시각장애";
            else if (t == DisabilityType.Hearing) disabilityLabel.text = "청각장애";
            else if (t == DisabilityType.Physical) disabilityLabel.text = "지체장애";
        }

        if (objectiveText != null)
            objectiveText.text = "목표: 비상구로 탈출하세요";
    }

    public void ShowResult(GameSessionData session)
    {
        HideAllPanels();
        resultPanel?.SetActive(true);
        BindResultData(session);
    }

    public void ShowPause()
    {
        pausePanel?.SetActive(true);
    }

    // ════════════════════════════════════════════════════════
    // HUD 갱신
    // ════════════════════════════════════════════════════════

    private void UpdateHUD()
    {
        if (hudPanel == null || !hudPanel.activeSelf) return;

        PlayerManager pm = FindObjectOfType<PlayerManager>();
        if (pm == null) return;

        if (hpBar != null) hpBar.value = pm.GetCurrentHP() / 100f;
        if (smokeBar != null) smokeBar.value = Mathf.Clamp01(pm.GetSmokeExposure() / 100f);

        if (timerText != null)
        {
            float t = GameManager.Instance?.PlayTime ?? 0f;
            timerText.text = string.Format("{0:D2}:{1:D2}", (int)(t / 60), (int)(t % 60));
        }
    }

    // ════════════════════════════════════════════════════════
    // 경고 메시지
    // ════════════════════════════════════════════════════════

    public void ShowWarningMessage(string msg, float duration = 2.5f)
    {
        if (warningText == null) return;
        if (warningCoroutine != null) StopCoroutine(warningCoroutine);
        warningCoroutine = StartCoroutine(ShowWarningRoutine(msg, duration));
    }

    private IEnumerator ShowWarningRoutine(string msg, float duration)
    {
        warningPanel?.SetActive(true);
        warningText.text = msg;
        yield return new WaitForSecondsRealtime(duration);
        warningPanel?.SetActive(false);
        warningText.text = "";
    }

    // ════════════════════════════════════════════════════════
    // 청각장애 시각 경고
    // ════════════════════════════════════════════════════════

    private void HandleMissedAudioWarning(WarningType type)
    {
        float m = AudioManager.Instance?.GetVisualWarningMultiplier() ?? 1f;

        if (type == WarningType.FireAlarm)
        {
            TriggerScreenFlash(new Color(1f, 0.3f, 0f, 0.35f * m));
            ShowIconBriefly(flashAlertIcon);
            ShowWarningMessage("화재 경보 발생!", 3f);
        }
        else if (type == WarningType.ExitBlocked)
        {
            TriggerScreenFlash(new Color(1f, 0f, 0f, 0.3f * m));
            ShowIconBriefly(exitBlockedIcon);
            ShowWarningMessage("일부 출구가 막혔습니다!", 3f);
        }
        else if (type == WarningType.FireSpread)
        {
            TriggerScreenFlash(new Color(1f, 0.5f, 0f, 0.25f * m));
            ShowWarningMessage("화재가 번지고 있습니다!", 2f);
        }
        else
        {
            TriggerScreenFlash(new Color(1f, 1f, 0f, 0.2f * m));
        }
    }

    private void TriggerScreenFlash(Color color)
    {
        if (screenFlashImage == null) return;
        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashRoutine(color));
    }

    private IEnumerator FlashRoutine(Color color)
    {
        screenFlashImage.color = color;
        screenFlashImage.gameObject.SetActive(true);

        float elapsed = 0f;
        while (elapsed < flashDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            Color c = screenFlashImage.color;
            c.a = Mathf.Lerp(color.a, 0f, elapsed / flashDuration);
            screenFlashImage.color = c;
            yield return null;
        }

        screenFlashImage.gameObject.SetActive(false);
    }

    private void ShowIconBriefly(GameObject icon, float duration = 2.5f)
    {
        if (icon == null) return;
        StartCoroutine(IconRoutine(icon, duration));
    }

    private IEnumerator IconRoutine(GameObject icon, float duration)
    {
        icon.SetActive(true);
        yield return new WaitForSecondsRealtime(duration);
        icon.SetActive(false);
    }

    // ════════════════════════════════════════════════════════
    // 결과 UI 데이터 바인딩
    // ════════════════════════════════════════════════════════

    private void BindResultData(GameSessionData s)
    {
        if (resultTitleText != null)
            resultTitleText.text = s.EscapeSuccess ? "탈출 성공!" : "탈출 실패";

        if (survivalTimeText != null)
            survivalTimeText.text = "생존 시간: " + s.PlayTime.ToString("F1") + "초";

        if (distanceText != null)
            distanceText.text = "이동 거리: " + s.TotalDistance.ToString("F1") + "m";

        if (zoneCountText != null)
            zoneCountText.text = "진입 위험 구역: " + s.DangerZoneEntries + "회";

        if (exitUsedText != null)
            exitUsedText.text = "사용 출구: " + (s.EscapeSuccess ? s.ExitUsed : "없음");

        if (disabilityResultText != null)
        {
            string typeName = "알 수 없음";
            if (s.SelectedType == DisabilityType.Visual) typeName = "시각장애";
            else if (s.SelectedType == DisabilityType.Hearing) typeName = "청각장애";
            else if (s.SelectedType == DisabilityType.Physical) typeName = "지체장애";
            disabilityResultText.text = "장애 유형: " + typeName;
        }

        if (saveStatusText != null)
            saveStatusText.text = "결과 저장 완료";
    }

    // ════════════════════════════════════════════════════════
    // 저장 상태 외부 갱신
    // ════════════════════════════════════════════════════════

    public void SetSaveStatus(string msg)
    {
        if (saveStatusText != null)
            saveStatusText.text = msg;
    }

    // ─── 헬퍼 ────────────────────────────────────────────────

    private void HideAllPanels()
    {
        titlePanel?.SetActive(false);
        typeSelectPanel?.SetActive(false);
        briefingPanel?.SetActive(false);
        hudPanel?.SetActive(false);
        resultPanel?.SetActive(false);
        pausePanel?.SetActive(false);
        warningPanel?.SetActive(false);
    }
}
