using System.Collections;
using UnityEngine;

public class ResettableTarget : MonoBehaviour, IDamageable
{
    [Header("Target")]
    [SerializeField]
    private Transform rotatingTarget;

    [Header("Rotation")]
    [SerializeField]
    private float resetDelay = 2;
    [SerializeField]
    private float downAngle = 90;
    [SerializeField]
    private float rotateSpeed = 8;
    [SerializeField]
    private Vector3 localRotationAxis = Vector3.right;

    private Quaternion originalLocalRotation;
    private Coroutine targetRoutine;
    private bool hasOriginalRotation;

    private void Awake()
    {
        InitializeTarget();
    }

    private void OnDisable()
    {
        if(targetRoutine != null)
        {
            StopCoroutine(targetRoutine);
            targetRoutine = null;
        }

        if(hasOriginalRotation && rotatingTarget != null)
        {
            rotatingTarget.localRotation = originalLocalRotation;
        }
    }

    public void Setup(Transform target, float targetDownAngle = 90)
    {
        rotatingTarget = target;
        downAngle = Mathf.Clamp(targetDownAngle, -180, 180);
        InitializeTarget();
    }

    public void TakeDamage(int damage)
    {
        if(damage <= 0 || targetRoutine != null) return;

        if(rotatingTarget == null)
        {
            InitializeTarget();
        }

        if(rotatingTarget == null) return;

        targetRoutine = StartCoroutine(DownAndReset());
    }

    private void InitializeTarget()
    {
        if(rotatingTarget == null)
        {
            rotatingTarget = transform;
        }

        originalLocalRotation = rotatingTarget.localRotation;
        hasOriginalRotation = true;
    }

    private IEnumerator DownAndReset()
    {
        Vector3 axis = localRotationAxis.sqrMagnitude > 0.001f
            ? localRotationAxis.normalized
            : Vector3.right;

        Quaternion downRotation = originalLocalRotation * Quaternion.AngleAxis(downAngle, axis);

        yield return RotateTo(downRotation);
        yield return new WaitForSeconds(resetDelay);
        yield return RotateTo(originalLocalRotation);

        targetRoutine = null;
    }

    private IEnumerator RotateTo(Quaternion targetRotation)
    {
        while(Quaternion.Angle(rotatingTarget.localRotation, targetRotation) > 0.1f)
        {
            float interpolation = 1 - Mathf.Exp(-rotateSpeed * Time.deltaTime);
            rotatingTarget.localRotation = Quaternion.Slerp(rotatingTarget.localRotation, targetRotation, interpolation);

            yield return null;
        }

        rotatingTarget.localRotation = targetRotation;
    }

    private void OnValidate()
    {
        resetDelay = Mathf.Max(0, resetDelay);
        downAngle = Mathf.Clamp(downAngle, -180, 180);
        rotateSpeed = Mathf.Max(0.1f, rotateSpeed);

        if(localRotationAxis.sqrMagnitude <= 0.001f)
        {
            localRotationAxis = Vector3.right;
        }
    }
}
