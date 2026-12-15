using UnityEngine;

/// <summary>
/// 각 구역 경계에 배치하는 Trigger Collider 컴포넌트.
/// Box Collider Is Trigger ☑, PlayerRoot Tag = "Player" 필수.
/// </summary>
public class ZoneTrigger : MonoBehaviour
{
    [SerializeField] private string zoneID;

    [Header("지형 유형")]
    [SerializeField] private bool isStairZone      = false;
    [SerializeField] private bool isNarrowPathZone = false;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        ZoneManager.Instance?.OnPlayerEnterZone(zoneID);

        PlayerManager pm = other.GetComponent<PlayerManager>();
        if (pm == null) return;

        if (isStairZone)       pm.SetOnStair(true);
        if (isNarrowPathZone)  pm.SetOnNarrowPath(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        ZoneManager.Instance?.OnPlayerExitZone(zoneID);

        PlayerManager pm = other.GetComponent<PlayerManager>();
        if (pm == null) return;

        if (isStairZone)       pm.SetOnStair(false);
        if (isNarrowPathZone)  pm.SetOnNarrowPath(false);
    }

#if UNITY_EDITOR
    // 씬 뷰에서 구역 범위를 시각적으로 확인
    private void OnDrawGizmos()
    {
        Collider col = GetComponent<Collider>();
        if (col == null) return;

        Gizmos.color = isStairZone      ? new Color(0f, 0f, 1f, 0.25f) :
                       isNarrowPathZone ? new Color(1f, 0.5f, 0f, 0.25f) :
                                          new Color(0f, 1f, 0f, 0.15f);
        Gizmos.DrawCube(col.bounds.center, col.bounds.size);

        Gizmos.color = Color.white;
        UnityEditor.Handles.Label(transform.position + Vector3.up,
            string.IsNullOrEmpty(zoneID) ? "⚠ ZoneID 없음" : zoneID);
    }
#endif
}
