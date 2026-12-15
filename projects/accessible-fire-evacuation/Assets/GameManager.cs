using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("현재 게임 상태")]
    [SerializeField] private GameState currentState = GameState.Title;
    public GameState CurrentState => currentState;

    public GameSessionData Session { get; private set; } = new GameSessionData();

    public event System.Action<GameState> OnStateChanged;

    [Header("매니저 참조")]
    [SerializeField] private PlayerManager playerManager;
    [SerializeField] private UIManager uiManager;
    [SerializeField] private FireManager fireManager;
    [SerializeField] private DataManager dataManager;

    private float playTimer = 0f;
    public float PlayTime => playTimer;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        currentState = GameState.Title;
        OnStateChanged?.Invoke(GameState.Title);
        EnterTitle();
    }

    private void Update()
    {
        if (currentState == GameState.Playing)
            playTimer += Time.deltaTime;
    }

    // ════════════════════════════════════════════════════════
    // 상태 전환
    // ════════════════════════════════════════════════════════

    public void ChangeState(GameState newState)
    {
        if (currentState == newState) return;

        currentState = newState;
        OnStateChanged?.Invoke(newState);

        switch (newState)
        {
            case GameState.Title: EnterTitle(); break;
            case GameState.TypeSelect: EnterTypeSelect(); break;
            case GameState.Briefing: EnterBriefing(); break;
            case GameState.Playing: EnterPlaying(false); break;
            case GameState.Result: EnterResult(); break;
            case GameState.Paused: EnterPaused(); break;
        }
    }

    // ─── 각 상태 진입 ────────────────────────────────────────

    private void EnterTitle()
    {
        Time.timeScale = 1f;
        playerManager?.SetMovementEnabled(false);
        uiManager?.ShowTitle();
    }

    private void EnterTypeSelect()
    {
        uiManager?.ShowTypeSelect();
    }

    private void EnterBriefing()
    {
        uiManager?.ShowBriefing(Session.SelectedType);
    }

    private void EnterPlaying(bool isResume)
    {
        Time.timeScale = 1f;

        if (!isResume)
        {
            playTimer = 0f;
            Session.StartTime = System.DateTime.Now;

            // 플레이어 스폰 위치로 복귀 (재시작 버그 수정)
            playerManager?.ResetToSpawn();
            playerManager?.ApplyDisabilityPreset(Session.SelectedType);

            // 화재 시작
            fireManager?.BeginFireSequence();

            // 화재 비네트 + 라이팅 효과 시작은 FireManager에서 3초 후 호출
        }

        playerManager?.SetMovementEnabled(true);
        uiManager?.ShowHUD();
    }

    private void EnterResult()
    {
        Time.timeScale = 0f;
        playerManager?.SetMovementEnabled(false);

        Session.PlayTime = playTimer;
        dataManager?.SaveResult(Session);

        uiManager?.ShowResult(Session);
    }

    private void EnterPaused()
    {
        Time.timeScale = 0f;
        uiManager?.ShowPause();
    }

    // ════════════════════════════════════════════════════════
    // 외부 호출 API
    // ════════════════════════════════════════════════════════

    public void OnTypeSelected(DisabilityType type)
    {
        Session.SelectedType = type;
        ChangeState(GameState.Briefing);
    }

    public void OnBriefingConfirmed()
    {
        ChangeState(GameState.Playing);
    }

    public void OnPlayerEscaped(string exitName)
    {
        Session.EscapeSuccess = true;
        Session.ExitUsed = exitName;
        ChangeState(GameState.Result);
    }

    public void OnPlayerDead()
    {
        Session.EscapeSuccess = false;
        Session.IsDead = true;
        Session.DeathTime = playTimer;
        ChangeState(GameState.Result);
    }

    public void OnTimeOver()
    {
        Session.EscapeSuccess = false;
        ChangeState(GameState.Result);
    }

    // ─── 결과 화면 버튼 ──────────────────────────────────────

    public void RestartSameType()
    {
        // 시각 효과 초기화
        VisionEffectManager.Instance?.ResetAllEffects();
        ZoneManager.Instance?.StopAllFire();

        Session = new GameSessionData { SelectedType = Session.SelectedType };
        Time.timeScale = 1f;
        ChangeState(GameState.Briefing);
    }

    public void GoToTypeSelect()
    {
        VisionEffectManager.Instance?.ResetAllEffects();
        ZoneManager.Instance?.StopAllFire();

        Session = new GameSessionData();
        Time.timeScale = 1f;
        ChangeState(GameState.TypeSelect);
    }

    public void ResumePlaying()
    {
        currentState = GameState.Playing;
        OnStateChanged?.Invoke(GameState.Playing);
        EnterPlaying(isResume: true);
    }

    public void GoToResult()
    {
        ChangeState(GameState.Result);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
