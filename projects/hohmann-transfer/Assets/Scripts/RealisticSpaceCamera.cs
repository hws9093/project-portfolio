using UnityEngine;

public class RealisticSpaceCamera : MonoBehaviour
{
    public enum CameraViewMode { RocketFocus, SolarSystemMap }

    [Header("--- 카메라 모드 제어 ---")]
    public CameraViewMode viewMode = CameraViewMode.SolarSystemMap;
    [Tooltip("V 키를 누르면 시점 모드가 전환됩니다.")]
    public KeyCode modeSwitchKey = KeyCode.V;

    [Header("--- [1] 로켓 포커스 모드 세팅 ---")]
    public Transform targetRocket;
    public Vector3 rocketOffset = new Vector3(0, 15, -25);
    public float smoothSpeed = 5f;

    [Header("--- [2] 태양계 전체 조망 모드 세팅 ---")]
    public Transform sunTransform;
    [Tooltip("1AU=500 스케일에서 해왕성 궤도까지 내려다볼 Y축 높이입니다.")]
    public float mapHeight = 28000f;
    public float minMapHeight = 800f;
    public float maxMapHeight = 36000f;
    public float mapPanSpeed = 3500f;
    public float mapZoomStep = 1500f;
    public float farClipPlane = 70000f;

    private Camera cam;
    private Vector3 mapOffset = Vector3.zero;

    private void Start()
    {
        cam = GetComponent<Camera>();
        ApplyCameraClipPlanes();

        if (targetRocket == null)
        {
            GameObject rocketObject = GameObject.Find("Rocket");
            if (rocketObject != null)
            {
                targetRocket = rocketObject.transform;
            }
        }

        if (sunTransform == null)
        {
            GameObject sunObject = GameObject.Find("Sun");
            if (sunObject != null)
            {
                sunTransform = sunObject.transform;
            }
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(modeSwitchKey))
        {
            viewMode = viewMode == CameraViewMode.RocketFocus ? CameraViewMode.SolarSystemMap : CameraViewMode.RocketFocus;
            Debug.Log($"Camera view changed: {viewMode}");
        }

        if (viewMode == CameraViewMode.SolarSystemMap)
        {
            HandleSolarSystemMapInput();
        }
    }

    private void LateUpdate()
    {
        ApplyCameraClipPlanes();

        switch (viewMode)
        {
            case CameraViewMode.RocketFocus:
                ExecuteRocketFocus();
                break;

            case CameraViewMode.SolarSystemMap:
                ExecuteSolarSystemMap();
                break;
        }
    }

    private void ExecuteRocketFocus()
    {
        if (targetRocket == null)
            return;

        Vector3 targetPosition = targetRocket.position + rocketOffset;
        transform.position = Vector3.Lerp(transform.position, targetPosition, smoothSpeed * Time.unscaledDeltaTime);
        transform.LookAt(targetRocket.position);
    }

    private void ExecuteSolarSystemMap()
    {
        Vector3 targetCenter = Vector3.zero;
        if (sunTransform != null)
        {
            targetCenter = sunTransform.position;
        }

        Vector3 mapPosition = new Vector3(targetCenter.x + mapOffset.x, targetCenter.y + mapHeight, targetCenter.z + mapOffset.z);
        transform.position = Vector3.Lerp(transform.position, mapPosition, smoothSpeed * Time.unscaledDeltaTime);
        transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
    }

    private void HandleSolarSystemMapInput()
    {
        Vector3 moveDirection = Vector3.zero;

        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) moveDirection.z += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) moveDirection.z -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) moveDirection.x += 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) moveDirection.x -= 1f;

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            float heightScale = Mathf.Clamp(mapHeight / 10000f, 0.25f, 4f);
            mapOffset += moveDirection.normalized * mapPanSpeed * heightScale * Time.unscaledDeltaTime;
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.001f)
        {
            mapHeight = Mathf.Clamp(mapHeight - scroll * mapZoomStep, minMapHeight, maxMapHeight);
        }
    }

    private void ApplyCameraClipPlanes()
    {
        if (cam == null)
            return;

        cam.farClipPlane = Mathf.Max(cam.farClipPlane, farClipPlane);
    }
}
