using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class ItemDropManager : MonoBehaviour
{
    [Header("Drop")]
    [SerializeField]
    [Range(0, 1)]
    private float noDropChance = 0.4f;
    [SerializeField]
    [Range(0, 1)]
    private float healthItemChance = 0.2f;
    [SerializeField]
    [Range(0, 1)]
    private float mainMagazineItemChance = 0.15f;
    [SerializeField]
    [Range(0, 1)]
    private float revolverMagazineItemChance = 0.15f;
    [SerializeField]
    [Range(0, 1)]
    private float grenadeItemChance = 0.1f;
    [SerializeField]
    private float dropHeight = 0.5f;
    [SerializeField]
    private int maxActiveItems = 30;

    [Header("Visual Assets")]
    [SerializeField]
    private GameObject magazineItemVisualPrefab;
    [SerializeField]
    private GameObject revolverMagazineItemVisualPrefab;
    [SerializeField]
    private GameObject grenadeItemVisualPrefab;
    [SerializeField]
    private Sprite healthItemIcon;

    private readonly Queue<HealthItem> healthItemPool = new Queue<HealthItem>();
    private readonly Queue<MagazineItem> magazineItemPool = new Queue<MagazineItem>();
    private readonly Queue<MagazineItem> revolverMagazineItemPool = new Queue<MagazineItem>();
    private readonly Queue<GrenadeItem> grenadeItemPool = new Queue<GrenadeItem>();

    private int activeItemCount;

    public void ConfigureVisualAssets(GameObject magazineVisualPrefab, Sprite healthIcon)
    {
        ConfigureVisualAssets(magazineVisualPrefab, null, null, healthIcon);
    }

    public void ConfigureVisualAssets(
        GameObject mainMagazineVisualPrefab,
        GameObject revolverMagazineVisualPrefab,
        GameObject grenadeVisualPrefab,
        Sprite healthIcon)
    {
        if(mainMagazineVisualPrefab != null)
        {
            magazineItemVisualPrefab = mainMagazineVisualPrefab;
        }

        if(revolverMagazineVisualPrefab != null)
        {
            revolverMagazineItemVisualPrefab = revolverMagazineVisualPrefab;
        }

        if(grenadeVisualPrefab != null)
        {
            grenadeItemVisualPrefab = grenadeVisualPrefab;
        }

        if(healthIcon != null)
        {
            healthItemIcon = healthIcon;
        }
    }

    public bool TryDropItem(Vector3 position)
    {
        if(activeItemCount >= maxActiveItems) return false;

        ItemBase item = GetRandomDropItem();

        if(item == null) return false;

        Transform itemTransform = item.transform;
        itemTransform.position = position + Vector3.up * dropHeight;
        itemTransform.rotation = Quaternion.identity;

        activeItemCount++;
        item.gameObject.SetActive(true);
        return true;
    }

    private ItemBase GetRandomDropItem()
    {
        float noDropWeight = Mathf.Max(0, noDropChance);
        float healthWeight = Mathf.Max(0, healthItemChance);
        float mainMagazineWeight = Mathf.Max(0, mainMagazineItemChance);
        float revolverMagazineWeight = Mathf.Max(0, revolverMagazineItemChance);
        float grenadeWeight = Mathf.Max(0, grenadeItemChance);
        float totalWeight = noDropWeight
            + healthWeight
            + mainMagazineWeight
            + revolverMagazineWeight
            + grenadeWeight;

        if(totalWeight <= 0)
        {
            return null;
        }

        float roll = Random.value * totalWeight;
        if(roll < noDropWeight)
        {
            return null;
        }

        roll -= noDropWeight;
        if(roll < healthWeight)
        {
            return GetHealthItem();
        }

        roll -= healthWeight;
        if(roll < mainMagazineWeight)
        {
            return GetMagazineItem();
        }

        roll -= mainMagazineWeight;
        if(roll < revolverMagazineWeight)
        {
            return GetRevolverMagazineItem();
        }

        return GetGrenadeItem();
    }

    private HealthItem GetHealthItem()
    {
        HealthItem item = DequeueValidItem(healthItemPool);
        return item != null
            ? item
            : CreateHealthItem();
    }

    private MagazineItem GetMagazineItem()
    {
        MagazineItem item = DequeueValidItem(magazineItemPool);
        return item != null
            ? item
            : CreateMagazineItem(
                "MainMagazineItem_Drop",
                WeaponType.Main,
                magazineItemVisualPrefab,
                "AssaultRifleMagazineVisual",
                new Color(0.95f, 0.7f, 0.1f));
    }

    private MagazineItem GetRevolverMagazineItem()
    {
        MagazineItem item = DequeueValidItem(revolverMagazineItemPool);
        return item != null
            ? item
            : CreateMagazineItem(
                "RevolverMagazineItem_Drop",
                WeaponType.Sub,
                revolverMagazineItemVisualPrefab,
                "RevolverMagazineVisual",
                new Color(0.15f, 0.15f, 0.15f));
    }

    private GrenadeItem GetGrenadeItem()
    {
        GrenadeItem item = DequeueValidItem(grenadeItemPool);
        return item != null
            ? item
            : CreateGrenadeItem();
    }

    private T DequeueValidItem<T>(Queue<T> pool) where T : ItemBase
    {
        while(pool.Count > 0)
        {
            T item = pool.Dequeue();
            if(item != null)
            {
                return item;
            }
        }

        return null;
    }

    private HealthItem CreateHealthItem()
    {
        HealthItem item = CreateItemRoot<HealthItem>(
            "HealthItem_Drop",
            Vector3.zero,
            new Vector3(0.7f, 0.5f, 0.5f));

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = "HealthBoxVisual";
        visual.transform.SetParent(item.transform, false);
        visual.transform.localScale = new Vector3(0.7f, 0.5f, 0.5f);

        Collider visualCollider = visual.GetComponent<Collider>();
        if(visualCollider != null)
        {
            visualCollider.enabled = false;
            Destroy(visualCollider);
        }

        Renderer visualRenderer = visual.GetComponent<Renderer>();
        if(visualRenderer != null)
        {
            visualRenderer.material.color = Color.white;
        }

        if(healthItemIcon != null)
        {
            CreateHealthIcon(item.transform, new Vector3(0, 0, -0.255f), Vector3.zero);
            CreateHealthIcon(item.transform, new Vector3(0, 0, 0.255f), new Vector3(0, 180, 0));
            CreateHealthIcon(item.transform, new Vector3(-0.355f, 0, 0), new Vector3(0, 90, 0));
            CreateHealthIcon(item.transform, new Vector3(0.355f, 0, 0), new Vector3(0, -90, 0));
        }

        SetLayerRecursively(item.gameObject, item.gameObject.layer);
        return item;
    }

    private MagazineItem CreateMagazineItem(
        string objectName,
        WeaponType targetWeaponType,
        GameObject visualPrefab,
        string visualName,
        Color fallbackColor)
    {
        MagazineItem item = CreateItemRoot<MagazineItem>(
            objectName,
            Vector3.zero,
            new Vector3(0.7f, 0.75f, 0.5f));
        item.Configure(targetWeaponType, 1);

        if(visualPrefab != null)
        {
            GameObject visual = Instantiate(visualPrefab, item.transform, false);
            visual.name = visualName;
            visual.transform.localScale = Vector3.one * 3;
            RemovePhysicsComponents(visual);
        }
        else
        {
            GameObject fallbackVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fallbackVisual.name = "MagazineFallbackVisual";
            fallbackVisual.transform.SetParent(item.transform, false);
            fallbackVisual.transform.localScale = new Vector3(0.45f, 0.2f, 0.45f);

            Collider fallbackCollider = fallbackVisual.GetComponent<Collider>();
            if(fallbackCollider != null)
            {
                fallbackCollider.enabled = false;
                Destroy(fallbackCollider);
            }

            Renderer fallbackRenderer = fallbackVisual.GetComponent<Renderer>();
            if(fallbackRenderer != null)
            {
                fallbackRenderer.material.color = fallbackColor;
            }
        }

        SetLayerRecursively(item.gameObject, item.gameObject.layer);
        return item;
    }

    private GrenadeItem CreateGrenadeItem()
    {
        GrenadeItem item = CreateItemRoot<GrenadeItem>(
            "GrenadeItem_Drop",
            Vector3.zero,
            new Vector3(0.65f, 0.65f, 0.65f));
        item.Configure(1);

        if(grenadeItemVisualPrefab != null)
        {
            GameObject visual = Instantiate(grenadeItemVisualPrefab, item.transform, false);
            visual.name = "GrenadeVisual";
            visual.transform.localScale = Vector3.one * 1.8f;
            RemovePhysicsComponents(visual);
        }
        else
        {
            GameObject fallbackVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fallbackVisual.name = "GrenadeFallbackVisual";
            fallbackVisual.transform.SetParent(item.transform, false);
            fallbackVisual.transform.localScale = Vector3.one * 0.45f;

            Collider fallbackCollider = fallbackVisual.GetComponent<Collider>();
            if(fallbackCollider != null)
            {
                fallbackCollider.enabled = false;
                Destroy(fallbackCollider);
            }

            Renderer fallbackRenderer = fallbackVisual.GetComponent<Renderer>();
            if(fallbackRenderer != null)
            {
                fallbackRenderer.material.color = new Color(0.2f, 0.35f, 0.1f);
            }
        }

        SetLayerRecursively(item.gameObject, item.gameObject.layer);
        return item;
    }

    private T CreateItemRoot<T>(string objectName, Vector3 colliderCenter, Vector3 colliderSize)
        where T : ItemBase
    {
        GameObject itemObject = new GameObject(objectName);
        itemObject.SetActive(false);
        itemObject.transform.SetParent(transform, false);

        int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
        if(ignoreRaycastLayer >= 0)
        {
            itemObject.layer = ignoreRaycastLayer;
        }

        BoxCollider itemCollider = itemObject.AddComponent<BoxCollider>();
        itemCollider.center = colliderCenter;
        itemCollider.size = colliderSize;
        itemCollider.isTrigger = true;

        Rigidbody itemRigidbody = itemObject.AddComponent<Rigidbody>();
        itemRigidbody.useGravity = false;
        itemRigidbody.isKinematic = true;

        T item = itemObject.AddComponent<T>();
        item.SetReleaseHandler(ReturnItem);
        return item;
    }

    private void CreateHealthIcon(Transform parent, Vector3 localPosition, Vector3 localEulerAngles)
    {
        GameObject iconObject = new GameObject("HealthIcon");
        iconObject.transform.SetParent(parent, false);
        iconObject.transform.localPosition = localPosition;
        iconObject.transform.localRotation = Quaternion.Euler(localEulerAngles);
        iconObject.transform.localScale = Vector3.one * 0.09f;

        SpriteRenderer spriteRenderer = iconObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = healthItemIcon;
    }

    private void SetLayerRecursively(GameObject target, int layer)
    {
        if(target == null) return;

        target.layer = layer;
        for(int i=0;i<target.transform.childCount;i++)
        {
            SetLayerRecursively(target.transform.GetChild(i).gameObject, layer);
        }
    }

    private void ReturnItem(ItemBase item)
    {
        if(item == null) return;

        activeItemCount = Mathf.Max(0, activeItemCount - 1);

        if(item is HealthItem healthItem)
        {
            healthItemPool.Enqueue(healthItem);
        }
        else if(item is MagazineItem magazineItem)
        {
            if(magazineItem.name.Contains("Revolver"))
            {
                revolverMagazineItemPool.Enqueue(magazineItem);
            }
            else
            {
                magazineItemPool.Enqueue(magazineItem);
            }
        }
        else if(item is GrenadeItem grenadeItem)
        {
            grenadeItemPool.Enqueue(grenadeItem);
        }
    }

    private void RemovePhysicsComponents(GameObject target)
    {
        if(target == null) return;

        Rigidbody[] rigidbodies = target.GetComponentsInChildren<Rigidbody>(true);
        for(int i = 0; i < rigidbodies.Length; i++)
        {
            Destroy(rigidbodies[i]);
        }

        Collider[] colliders = target.GetComponentsInChildren<Collider>(true);
        for(int i = 0; i < colliders.Length; i++)
        {
            Destroy(colliders[i]);
        }
    }

    private void OnValidate()
    {
        noDropChance = Mathf.Clamp01(noDropChance);
        healthItemChance = Mathf.Clamp01(healthItemChance);
        mainMagazineItemChance = Mathf.Clamp01(mainMagazineItemChance);
        revolverMagazineItemChance = Mathf.Clamp01(revolverMagazineItemChance);
        grenadeItemChance = Mathf.Clamp01(grenadeItemChance);
        dropHeight = Mathf.Max(0, dropHeight);
        maxActiveItems = Mathf.Max(1, maxActiveItems);
    }
}
