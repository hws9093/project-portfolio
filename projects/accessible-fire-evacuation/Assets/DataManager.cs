using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// 플레이 결과를 CSV 파일에 누적 저장한다.
///
/// 저장 경로: Application.persistentDataPath/fire_escape_results.csv
///   Windows : %APPDATA%\..\LocalLow\[CompanyName]\[ProductName]\
///   macOS   : ~/Library/Application Support/[CompanyName]/[ProductName]/
///   Android : /storage/emulated/0/Android/data/[PackageName]/files/
///
/// 첫 실행 시 헤더 자동 생성, 이후 실행마다 행(row) 추가(append).
/// PlayID는 기존 파일의 행 수를 기준으로 자동 부여.
/// </summary>
public class DataManager : MonoBehaviour
{
    public static DataManager Instance { get; private set; }

    // ─── 설정 ────────────────────────────────────────────────
    [Header("CSV 설정")]
    [SerializeField] private string fileName = "fire_escape_results.csv";

    // ─── CSV 헤더 (순서가 저장 순서) ─────────────────────────
    private static readonly string CsvHeader =
        "PlayID,DateTime,DisabilityType,MapName,FireStartZone," +
        "EscapeSuccess,Death,DeathReason," +
        "SurvivalTime,EscapeTime," +
        "DistanceMoved,AvgSmokeExposure,MaxSmokeExposure," +
        "FinalHP,ExitUsed," +
        "VisitedZonesCount,DangerZoneEntries";

    // ─── 파일 경로 캐시 ──────────────────────────────────────
    private string filePath;

    // ════════════════════════════════════════════════════════
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        filePath = Path.Combine(Application.persistentDataPath, fileName);
        EnsureHeaderExists();

        Debug.Log($"[DataManager] CSV 경로: {filePath}");
    }

    // ════════════════════════════════════════════════════════
    // 외부 공개 API
    // ════════════════════════════════════════════════════════

    /// <summary>
    /// GameManager.EnterResult() 에서 호출.
    /// 세션 데이터를 CSV에 한 행으로 저장한다.
    /// </summary>
    public void SaveResult(GameSessionData session)
    {
        Debug.Log(Application.persistentDataPath);
        try
        {
            int playID = CountExistingRows() + 1;
            session.PlayID = playID;

            string row = BuildCsvRow(session);
            File.AppendAllText(filePath, row + Environment.NewLine, Encoding.UTF8);

            UIManager.Instance?.SetSaveStatus($"💾 결과 저장 완료 (ID: {playID})");
            Debug.Log($"[DataManager] 저장 완료 → PlayID {playID}");
        }
        catch (Exception e)
        {
            UIManager.Instance?.SetSaveStatus("⚠ 저장 실패");
            Debug.LogError($"[DataManager] CSV 저장 오류: {e.Message}");
        }
    }

    /// <summary>저장된 CSV 전체 내용 반환 (디버그/인게임 뷰어용)</summary>
    public string ReadAll()
    {
        if (!File.Exists(filePath)) return "(파일 없음)";
        return File.ReadAllText(filePath, Encoding.UTF8);
    }

    /// <summary>CSV 파일 경로 반환 (탐색기에서 열기 버튼 등에 활용)</summary>
    public string GetFilePath() => filePath;

    /// <summary>CSV 파일 삭제 (테스트 데이터 초기화용)</summary>
    public void DeleteCSV()
    {
        if (File.Exists(filePath))
        {
            File.Delete(filePath);
            Debug.Log("[DataManager] CSV 삭제됨");
        }
        EnsureHeaderExists();
    }

    // ════════════════════════════════════════════════════════
    // 내부 헬퍼
    // ════════════════════════════════════════════════════════

    /// <summary>파일이 없거나 헤더가 없으면 헤더 행을 생성한다.</summary>
    private void EnsureHeaderExists()
    {
        if (!File.Exists(filePath) || new FileInfo(filePath).Length == 0)
        {
            File.WriteAllText(filePath, CsvHeader + Environment.NewLine, Encoding.UTF8);
        }
    }

    /// <summary>헤더를 제외한 데이터 행 수를 반환 → PlayID 자동 부여에 사용</summary>
    private int CountExistingRows()
    {
        if (!File.Exists(filePath)) return 0;

        int count = 0;
        using StreamReader sr = new StreamReader(filePath, Encoding.UTF8);
        bool isFirst = true;
        while (sr.ReadLine() != null)
        {
            if (isFirst) { isFirst = false; continue; }   // 헤더 스킵
            count++;
        }
        return count;
    }

    /// <summary>
    /// GameSessionData → CSV 한 행 문자열 변환.
    /// 쉼표·줄바꿈이 포함된 문자열은 따옴표로 감싼다.
    /// </summary>
    private string BuildCsvRow(GameSessionData s)
    {
        // DeathReason 결정
        DeathReason reason = DeathReason.None;
        if (s.IsDead)
        {
            // 간단히 HP 기반으로 판단 (FireManager에서 주입하면 더 정확)
            reason = DeathReason.HPDepleted;
        }

        float escapeTime = s.EscapeSuccess ? s.PlayTime : 0f;

        string[] cols = new string[]
        {
            s.PlayID.ToString(),
            s.StartTime.ToString("yyyy-MM-dd HH:mm:ss"),
            s.SelectedType.ToString(),
            Sanitize(s.MapName),
            Sanitize(s.FireStartZone),
            s.EscapeSuccess ? "TRUE"  : "FALSE",
            s.IsDead        ? "TRUE"  : "FALSE",
            reason.ToString(),
            s.PlayTime.ToString("F2"),
            escapeTime.ToString("F2"),
            s.TotalDistance.ToString("F2"),
            s.SmokeExposureAvg.ToString("F2"),
            s.SmokeExposureMax.ToString("F2"),
            s.FinalHP.ToString("F1"),
            Sanitize(s.ExitUsed),
            s.ZonesVisited.ToString(),
            s.DangerZoneEntries.ToString()
        };

        return string.Join(",", cols);
    }

    /// <summary>CSV 인젝션 방지: 쉼표·줄바꿈·따옴표가 포함된 값을 따옴표로 감싼다.</summary>
    private string Sanitize(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        bool needsQuotes = value.Contains(',') || value.Contains('\n') || value.Contains('"');
        if (needsQuotes)
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }
}
