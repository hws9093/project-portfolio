using UnityEngine;

public class AcademicHohmannRocket : MonoBehaviour
{
    [Header("--- Transfer References ---")]
    public Transform sun;
    public DeterministicOrbit earthOrbit;
    public DeterministicOrbit marsOrbit;

    private Rigidbody rb;
    private float solarGravityConstant = DeterministicOrbit.GetDefaultSolarGravityConstant();
    private bool isTransferActive = false;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
        }

        ResolveReferences();
        RefreshSolarGravityConstant();
    }

    public void InitiateHohmannTransfer(Vector3 earthVelocity, Vector3 launchPosition)
    {
        if (rb == null)
            return;

        ResolveReferences();
        RefreshSolarGravityConstant();

        Vector3 progradeDirection = new Vector3(earthVelocity.x, 0f, earthVelocity.z).normalized;
        if (progradeDirection.sqrMagnitude < 0.001f && earthOrbit != null)
        {
            progradeDirection = earthOrbit.GetOrbitalVelocityVector();
            progradeDirection.y = 0f;
            progradeDirection.Normalize();
        }

        if (progradeDirection.sqrMagnitude < 0.001f && earthOrbit != null && sun != null)
        {
            Vector3 radialDirection = earthOrbit.transform.position - sun.position;
            radialDirection.y = 0f;
            radialDirection.Normalize();
            progradeDirection = new Vector3(-radialDirection.z, 0f, radialDirection.x);
        }

        if (progradeDirection.sqrMagnitude < 0.001f)
        {
            Debug.LogWarning("[AcademicHohmannRocket] Cannot determine prograde launch direction.");
            return;
        }

        float r1 = GetOrbitRadius(earthOrbit, launchPosition);
        float r2 = marsOrbit != null ? marsOrbit.orbitalRadius : 762f;
        float hohmannRequiredSpeed = DeterministicOrbit.CalculateHohmannPeriapsisSpeed(r1, r2, solarGravityConstant);

        float launchClearance = GetBodyClearanceDistance(earthOrbit != null ? earthOrbit.transform : null, 2f);
        Vector3 flatLaunchPosition = new Vector3(launchPosition.x, 0f, launchPosition.z);

        transform.position = flatLaunchPosition + progradeDirection * launchClearance;
        rb.isKinematic = false;
        rb.useGravity = false;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        rb.linearVelocity = progradeDirection * hohmannRequiredSpeed;
        transform.rotation = Quaternion.LookRotation(progradeDirection);

        isTransferActive = true;
    }

    private void FixedUpdate()
    {
        if (!isTransferActive || rb == null || sun == null)
            return;

        Vector3 rocketPosition = rb.transform.position;
        Vector3 sunPosition = sun.position;

        Vector3 directionToSun = new Vector3(sunPosition.x - rocketPosition.x, 0f, sunPosition.z - rocketPosition.z);
        float distance = directionToSun.magnitude;

        if (distance > 0.1f)
        {
            float gravityForceMagnitude = solarGravityConstant / (distance * distance);
            rb.AddForce(directionToSun.normalized * gravityForceMagnitude, ForceMode.Acceleration);
        }

        Vector3 flatVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        if (flatVelocity.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(flatVelocity.normalized);
        }
    }

    private void ResolveReferences()
    {
        if (sun == null)
        {
            GameObject sunObject = GameObject.Find("Sun");
            if (sunObject != null)
            {
                sun = sunObject.transform;
            }
        }

        if (earthOrbit == null)
        {
            GameObject earthObject = GameObject.Find("Earth");
            if (earthObject != null)
            {
                earthOrbit = earthObject.GetComponent<DeterministicOrbit>();
            }
        }

        if (marsOrbit == null)
        {
            GameObject marsObject = GameObject.Find("Mars");
            if (marsObject != null)
            {
                marsOrbit = marsObject.GetComponent<DeterministicOrbit>();
            }
        }
    }

    private void RefreshSolarGravityConstant()
    {
        solarGravityConstant = earthOrbit != null
            ? earthOrbit.GetSolarGravityConstant()
            : DeterministicOrbit.GetDefaultSolarGravityConstant();
    }

    private float GetOrbitRadius(DeterministicOrbit orbit, Vector3 fallbackPosition)
    {
        if (orbit != null && orbit.orbitalRadius > 0f)
        {
            return orbit.orbitalRadius;
        }

        if (sun == null)
        {
            return 500f;
        }

        Vector3 flatOffset = new Vector3(fallbackPosition.x - sun.position.x, 0f, fallbackPosition.z - sun.position.z);
        return Mathf.Max(0.001f, flatOffset.magnitude);
    }

    private float GetBodyClearanceDistance(Transform body, float padding)
    {
        if (body == null)
            return padding;

        Collider bodyCollider = body.GetComponent<Collider>();
        if (bodyCollider != null)
        {
            Vector3 extents = bodyCollider.bounds.extents;
            return Mathf.Max(extents.x, extents.z) + padding;
        }

        Renderer bodyRenderer = body.GetComponent<Renderer>();
        if (bodyRenderer != null)
        {
            Vector3 extents = bodyRenderer.bounds.extents;
            return Mathf.Max(extents.x, extents.z) + padding;
        }

        Vector3 scale = body.lossyScale;
        return Mathf.Max(scale.x, scale.z) * 0.5f + padding;
    }
}
