using UnityEngine;

public class BasicInteractionObject : DamageableObject
{
    [Header("Destroyed")]
    [SerializeField]
    private bool disableOnDestroyed = true;
    [SerializeField]
    private bool logOnDestroyed = true;

    protected override void OnDestroyed()
    {
        if(logOnDestroyed)
        {
            Debug.Log($"{name} destroyed", this);
        }

        if(disableOnDestroyed)
        {
            gameObject.SetActive(false);
        }
    }
}
