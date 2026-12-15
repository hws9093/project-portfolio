using UnityEngine;

public class DestructibleInteractionObject : DamageableObject
{
    [Header("Object States")]
    [SerializeField]
    private GameObject intactObject;
    [SerializeField]
    private GameObject destroyedObject;

    [Header("Fragment Force")]
    [SerializeField]
    private float fragmentForce = 2.5f;
    [SerializeField]
    private float fragmentForceRadius = 3;
    [SerializeField]
    private float fragmentUpwardsModifier = 0.5f;
    [SerializeField]
    private float fragmentTorque = 1.5f;
    [SerializeField]
    private bool logOnDestroyed = true;

    private Rigidbody[] fragmentRigidbodies;
    private Vector3[] fragmentLocalPositions;
    private Quaternion[] fragmentLocalRotations;

    private void Awake()
    {
        CacheFragmentState();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        RestoreIntactState();
    }

    public void Setup(GameObject intact, GameObject destroyed)
    {
        intactObject = intact;
        destroyedObject = destroyed;

        CacheFragmentState();
        RestoreIntactState();
    }

    protected override void OnDestroyed()
    {
        if(logOnDestroyed)
        {
            Debug.Log($"{name} destroyed", this);
        }

        if(destroyedObject == null)
        {
            Debug.LogWarning($"{name}: Destroyed Object가 없어 오브젝트를 비활성화합니다.", this);
            gameObject.SetActive(false);
            return;
        }

        if(intactObject != null)
        {
            intactObject.SetActive(false);
        }

        destroyedObject.SetActive(true);
        ApplyFragmentForce();
    }

    private void CacheFragmentState()
    {
        if(destroyedObject == null)
        {
            fragmentRigidbodies = null;
            fragmentLocalPositions = null;
            fragmentLocalRotations = null;
            return;
        }

        fragmentRigidbodies = destroyedObject.GetComponentsInChildren<Rigidbody>(true);
        fragmentLocalPositions = new Vector3[fragmentRigidbodies.Length];
        fragmentLocalRotations = new Quaternion[fragmentRigidbodies.Length];

        for(int i=0;i<fragmentRigidbodies.Length;i++)
        {
            fragmentLocalPositions[i] = fragmentRigidbodies[i].transform.localPosition;
            fragmentLocalRotations[i] = fragmentRigidbodies[i].transform.localRotation;
        }
    }

    private void RestoreIntactState()
    {
        RestoreFragments();

        if(intactObject != null)
        {
            intactObject.SetActive(true);
        }

        if(destroyedObject != null)
        {
            destroyedObject.SetActive(false);
        }
    }

    private void RestoreFragments()
    {
        if(fragmentRigidbodies == null) return;

        for(int i=0;i<fragmentRigidbodies.Length;i++)
        {
            Rigidbody fragment = fragmentRigidbodies[i];
            if(fragment == null) continue;

            fragment.velocity = Vector3.zero;
            fragment.angularVelocity = Vector3.zero;
            fragment.transform.localPosition = fragmentLocalPositions[i];
            fragment.transform.localRotation = fragmentLocalRotations[i];
        }
    }

    private void ApplyFragmentForce()
    {
        if(fragmentRigidbodies == null || fragmentForce <= 0) return;

        for(int i=0;i<fragmentRigidbodies.Length;i++)
        {
            Rigidbody fragment = fragmentRigidbodies[i];
            if(fragment == null || fragment.isKinematic) continue;

            fragment.AddExplosionForce(fragmentForce, transform.position, fragmentForceRadius, fragmentUpwardsModifier, ForceMode.Impulse);
            fragment.AddTorque(Random.insideUnitSphere * fragmentTorque, ForceMode.Impulse);
        }
    }

    protected override void OnValidate()
    {
        base.OnValidate();

        fragmentForce = Mathf.Max(0, fragmentForce);
        fragmentForceRadius = Mathf.Max(0.1f, fragmentForceRadius);
        fragmentUpwardsModifier = Mathf.Max(0, fragmentUpwardsModifier);
        fragmentTorque = Mathf.Max(0, fragmentTorque);
    }
}
