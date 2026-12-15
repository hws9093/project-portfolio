using UnityEngine;

public class EarthCameraFollow : MonoBehaviour
{
    [Header("--- Target ---")]
    public Transform target;
    public Transform preLaunchFocus;

    [Header("--- Camera Offset ---")]
    public Vector3 offset = new Vector3(-14f, 9f, -36f);
    public Vector3 preLaunchOffset = new Vector3(-24f, 13f, -46f);

    [Header("--- Camera Position Smoothing ---")]
    [Range(0.01f, 1f)]
    public float smoothSpeed = 0.125f;

    [Header("--- Camera Rotation Smoothing ---")]
    [Range(1f, 20f)]
    public float rotationSmoothSpeed = 8f;

    private Rigidbody targetRigidbody;
    private Real_SpinLauncher spinLauncher;
    private Vector3 followVelocity;

    void Start()
    {
        spinLauncher = FindFirstObjectByType<Real_SpinLauncher>();
        if (preLaunchFocus == null && spinLauncher != null)
        {
            preLaunchFocus = spinLauncher.internalRotator;
        }

        if (target == null) return;

        targetRigidbody = target.GetComponent<Rigidbody>();
        if (targetRigidbody != null)
        {
            targetRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        }

        Transform focus = GetCurrentFocus();
        transform.position = focus.position + GetCurrentOffset();
        RotateTowardTarget(1f);
    }

    void LateUpdate()
    {
        if (target == null) return;

        Transform focus = GetCurrentFocus();
        Vector3 desiredPosition = focus.position + GetCurrentOffset();
        transform.position = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref followVelocity,
            Mathf.Max(0.01f, smoothSpeed)
        );

        RotateTowardTarget(rotationSmoothSpeed * Time.deltaTime);
    }

    private Transform GetCurrentFocus()
    {
        if (spinLauncher != null &&
            spinLauncher.currentState != Real_SpinLauncher.LauncherState.Released &&
            preLaunchFocus != null)
        {
            return preLaunchFocus;
        }

        return target;
    }

    private Vector3 GetCurrentOffset()
    {
        if (spinLauncher != null &&
            spinLauncher.currentState != Real_SpinLauncher.LauncherState.Released)
        {
            return preLaunchOffset;
        }

        return offset;
    }

    private void RotateTowardTarget(float interpolation)
    {
        if (target == null) return;

        Transform focus = GetCurrentFocus();
        Vector3 lookDirection = focus.position - transform.position;
        if (lookDirection.sqrMagnitude <= 0.0001f) return;

        Quaternion targetRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            interpolation
        );
    }
}
