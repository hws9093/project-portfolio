using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public static class InteractionObjectTestSpawner
{
#if UNITY_EDITOR
    private const string TargetModelPath = "Assets/ExternalAssets/Low Poly FPS Pack - Free (Sample)/Components/Demo_Scene_Components/Meshes/target.fbx";
    private const string ExplosiveBarrelModelPath = "Assets/ExternalAssets/Low Poly FPS Pack - Free (Sample)/Components/Demo_Scene_Components/Meshes/explosive_barrel.fbx";
    private const string DestroyedBarrelModelPath = "Assets/ExternalAssets/Low Poly FPS Pack - Free (Sample)/Components/Demo_Scene_Components/Meshes/explosive_barrel_destructible.fbx";
    private const string DemoSceneMaterialPath = "Assets/ExternalAssets/Low Poly FPS Pack - Free (Sample)/Components/Demo_Scene_Components/Materials/Demo Scene Material.mat";
    private const float TargetModelScale = 1.2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void SpawnTestObjectsInEditor()
    {
        PlayerController player = Object.FindObjectOfType<PlayerController>();
        Vector3 basePosition = player != null
            ? player.transform.position + player.transform.forward * 8
            : new Vector3(0, 1, 8);

        Vector3 right = player != null ? player.transform.right : Vector3.right;

        RemoveExistingTestObjects();

        GameObject basicBarrel = CreateBasicBarrel(basePosition - right * 2);
        Vector3 referenceBarrelSize = TryGetRendererBounds(basicBarrel, out Bounds basicBarrelBounds)
            ? basicBarrelBounds.size
            : new Vector3(1, 2, 1);

        CreateExplosiveBarrel(basePosition + right * 2, referenceBarrelSize);
        CreateDestructibleObject(basePosition - right * 5, referenceBarrelSize);
        CreateResettableTarget(basePosition + right * 5, player);
    }

    private static void RemoveExistingTestObjects()
    {
        string[] testObjectNames =
        {
            "BasicInteractionObject_Test",
            "ExplosiveInteractionObject_Test",
            "DestructibleInteractionObject_Test",
            "ResettableTarget_Test",
            "ExplosionPhysicsBox_Test"
        };

        GameObject[] sceneObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        for(int i=0;i<sceneObjects.Length;i++)
        {
            GameObject sceneObject = sceneObjects[i];
            if(sceneObject == null || sceneObject.scene.IsValid() == false || sceneObject.scene.isLoaded == false) continue;

            for(int j=0;j<testObjectNames.Length;j++)
            {
                if(sceneObject.name == testObjectNames[j])
                {
                    Object.Destroy(sceneObject);
                    break;
                }
            }
        }
    }

    private static GameObject CreateBasicBarrel(Vector3 position)
    {
        GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        barrel.name = "BasicInteractionObject_Test";
        barrel.transform.position = new Vector3(position.x, 1, position.z);
        barrel.transform.localScale = new Vector3(1, 1, 1);

        BasicInteractionObject interactionObject = barrel.AddComponent<BasicInteractionObject>();
        interactionObject.InitializeHealth(50);

        SetColor(barrel, new Color(0.85f, 0.06f, 0.03f));
        AddBarrelRings(barrel, new Color(0.45f, 0.02f, 0.01f));

        return barrel;
    }

    private static void CreateExplosiveBarrel(Vector3 position, Vector3 referenceSize)
    {
        GameObject barrel = InstantiateExternalModel(ExplosiveBarrelModelPath, "ExplosiveInteractionObject_Test", null);
        if(barrel != null)
        {
            MatchModelBounds(barrel, referenceSize);
            barrel.transform.position = new Vector3(position.x, 0, position.z);
            AlignModelBottom(barrel, 0);
            AddMeshColliders(barrel, true);
        }
        else
        {
            barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "ExplosiveInteractionObject_Test";
            barrel.transform.position = new Vector3(position.x, 1, position.z);
            SetColor(barrel, new Color(0.85f, 0.06f, 0.03f));
            AddBarrelBand(barrel, Color.white);
            AddBarrelRings(barrel, new Color(0.45f, 0.02f, 0.01f));
        }

        ExplosiveInteractionObject interactionObject = barrel.AddComponent<ExplosiveInteractionObject>();
        interactionObject.InitializeHealth(50);
    }

    private static void CreateDestructibleObject(Vector3 position, Vector3 referenceSize)
    {
        Color bodyColor = new Color(0.08f, 0.28f, 0.12f);
        Color fragmentColor = new Color(0.06f, 0.22f, 0.1f);

        GameObject root = new GameObject("DestructibleInteractionObject_Test");
        root.transform.position = new Vector3(position.x, 0, position.z);

        GameObject intact = InstantiateExternalModel(ExplosiveBarrelModelPath, "IntactObject", root.transform);
        if(intact != null)
        {
            MatchModelBounds(intact, referenceSize);
            AlignModelBottom(intact, root.transform.position.y);
            AddMeshColliders(intact, true);
            SetSolidColor(intact, bodyColor);
        }
        else
        {
            intact = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            intact.name = "IntactObject";
            intact.transform.SetParent(root.transform, false);
            intact.transform.localPosition = new Vector3(0, 1, 0);
            SetColor(intact, bodyColor);
        }

        GameObject destroyed = InstantiateExternalModel(DestroyedBarrelModelPath, "DestroyedObject", root.transform);
        if(destroyed != null)
        {
            MatchModelBounds(destroyed, referenceSize);
            AlignModelBottom(destroyed, root.transform.position.y);
            ConfigureDestroyedFragments(destroyed);
            SetSolidColor(destroyed, fragmentColor);
        }
        else
        {
            destroyed = new GameObject("DestroyedObject");
            destroyed.transform.SetParent(root.transform, false);

            for(int i=0;i<4;i++)
            {
                GameObject fragment = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fragment.name = $"Fragment_{i + 1}";
                fragment.transform.SetParent(destroyed.transform, false);
                fragment.transform.localScale = new Vector3(0.65f, 0.65f, 0.65f);
                fragment.transform.localPosition = new Vector3(
                    (i % 2 == 0 ? -0.35f : 0.35f),
                    0.4f + (i / 2) * 0.7f,
                    (i < 2 ? -0.2f : 0.2f));

                fragment.AddComponent<Rigidbody>();
                SetColor(fragment, fragmentColor);
            }
        }

        destroyed.SetActive(false);

        DestructibleInteractionObject destructible = root.AddComponent<DestructibleInteractionObject>();
        destructible.Setup(intact, destroyed);
        destructible.InitializeHealth(50);
    }

    private static void CreateResettableTarget(Vector3 fallbackPosition, PlayerController player)
    {
        GameObject root = new GameObject("ResettableTarget_Test");
        root.transform.position = new Vector3(fallbackPosition.x, 2, fallbackPosition.z);

        GameObject obstacle = GameObject.Find("Obstacle");
        Renderer obstacleRenderer = obstacle != null ? obstacle.GetComponent<Renderer>() : null;
        if(obstacleRenderer != null)
        {
            Bounds obstacleBounds = obstacleRenderer.bounds;
            root.transform.position = new Vector3(
                obstacleBounds.center.x,
                obstacleBounds.max.y,
                obstacleBounds.center.z);
        }
        else
        {
            Debug.LogWarning("Obstacle을 찾지 못해 기본 위치에 과녁을 생성합니다.");
        }

        Vector3 facingDirection = player != null
            ? player.transform.position - root.transform.position
            : Vector3.back;
        facingDirection.y = 0;
        if(facingDirection.sqrMagnitude > 0.001f)
        {
            root.transform.rotation = Quaternion.LookRotation(-facingDirection.normalized, Vector3.up);
        }

        GameObject targetVisual = InstantiateExternalModel(TargetModelPath, "TargetVisual", root.transform);
        if(targetVisual != null)
        {
            targetVisual.transform.localScale = Vector3.one * TargetModelScale;
            AlignModelBottom(targetVisual, root.transform.position.y);
            AddMeshColliders(targetVisual, true);
        }
        else
        {
            targetVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            targetVisual.name = "TargetFallbackVisual";
            targetVisual.transform.SetParent(root.transform, false);
            targetVisual.transform.localPosition = new Vector3(0, 0.7f, 0);
            targetVisual.transform.localScale = new Vector3(0.7f, 1.4f, 0.15f);
            SetColor(targetVisual, Color.white);
        }

        ResettableTarget resettableTarget = root.AddComponent<ResettableTarget>();
        resettableTarget.Setup(root.transform, 90);
    }

    private static void AddBarrelBand(GameObject barrel, Color color)
    {
        CreateDecorativeCylinder(
            "CenterBand",
            barrel.transform,
            Vector3.zero,
            new Vector3(1.03f, 0.16f, 1.03f),
            color);
    }

    private static void AddBarrelRings(GameObject barrel, Color color)
    {
        CreateDecorativeCylinder(
            "TopRing",
            barrel.transform,
            new Vector3(0, 0.94f, 0),
            new Vector3(1.06f, 0.055f, 1.06f),
            color);

        CreateDecorativeCylinder(
            "BottomRing",
            barrel.transform,
            new Vector3(0, -0.94f, 0),
            new Vector3(1.06f, 0.055f, 1.06f),
            color);
    }

    private static void CreateDecorativeCylinder(string objectName, Transform parent, Vector3 localPosition, Vector3 localScale, Color color)
    {
        GameObject decoration = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        decoration.name = objectName;
        decoration.transform.SetParent(parent, false);
        decoration.transform.localPosition = localPosition;
        decoration.transform.localScale = localScale;

        Collider decorationCollider = decoration.GetComponent<Collider>();
        if(decorationCollider != null)
        {
            decorationCollider.enabled = false;
            Object.Destroy(decorationCollider);
        }

        SetColor(decoration, color);
    }

    private static GameObject InstantiateExternalModel(string assetPath, string objectName, Transform parent)
    {
        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if(modelAsset == null)
        {
            Debug.LogWarning($"외부 모델을 찾지 못했습니다: {assetPath}");
            return null;
        }

        GameObject instance = Object.Instantiate(modelAsset);
        instance.name = objectName;
        if(parent != null)
        {
            instance.transform.SetParent(parent, false);
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(DemoSceneMaterialPath);
        if(material != null)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for(int i=0;i<renderers.Length;i++)
            {
                renderers[i].sharedMaterial = material;
            }
        }

        return instance;
    }

    private static void AlignModelBottom(GameObject model, float targetWorldY)
    {
        if(model == null) return;

        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if(renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        for(int i=1;i<renderers.Length;i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        model.transform.position += Vector3.up * (targetWorldY - bounds.min.y);
    }

    private static void MatchModelBounds(GameObject model, Vector3 targetSize)
    {
        if(model == null || TryGetRendererBounds(model, out Bounds modelBounds) == false) return;

        Vector3 sourceSize = modelBounds.size;
        Vector3 scale = model.transform.localScale;

        if(sourceSize.x > 0.001f) scale.x *= targetSize.x / sourceSize.x;
        if(sourceSize.y > 0.001f) scale.y *= targetSize.y / sourceSize.y;
        if(sourceSize.z > 0.001f) scale.z *= targetSize.z / sourceSize.z;

        model.transform.localScale = scale;
    }

    private static bool TryGetRendererBounds(GameObject target, out Bounds bounds)
    {
        bounds = default;
        if(target == null) return false;

        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if(renderers.Length == 0) return false;

        bounds = renderers[0].bounds;
        for(int i=1;i<renderers.Length;i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return true;
    }

    private static void AddMeshColliders(GameObject target, bool convex)
    {
        if(target == null) return;

        MeshFilter[] meshFilters = target.GetComponentsInChildren<MeshFilter>(true);
        for(int i=0;i<meshFilters.Length;i++)
        {
            MeshFilter meshFilter = meshFilters[i];
            if(meshFilter.sharedMesh == null || meshFilter.GetComponent<Collider>() != null) continue;

            MeshCollider meshCollider = meshFilter.gameObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = meshFilter.sharedMesh;
            meshCollider.convex = convex;
        }
    }

    private static void ConfigureDestroyedFragments(GameObject destroyedObject)
    {
        if(destroyedObject == null) return;

        MeshFilter[] meshFilters = destroyedObject.GetComponentsInChildren<MeshFilter>(true);
        for(int i=0;i<meshFilters.Length;i++)
        {
            MeshFilter meshFilter = meshFilters[i];
            GameObject fragment = meshFilter.gameObject;

            if(meshFilter.sharedMesh != null && fragment.GetComponent<Collider>() == null)
            {
                MeshCollider meshCollider = fragment.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = meshFilter.sharedMesh;
                meshCollider.convex = true;
            }

            if(fragment.GetComponent<Rigidbody>() == null)
            {
                fragment.AddComponent<Rigidbody>();
            }
        }
    }

    private static void SetSolidColor(GameObject target, Color color)
    {
        if(target == null) return;

        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if(renderers.Length == 0 || renderers[0].sharedMaterial == null) return;

        Material material = new Material(renderers[0].sharedMaterial);
        material.mainTexture = null;
        material.color = color;

        for(int i=0;i<renderers.Length;i++)
        {
            renderers[i].sharedMaterial = material;
        }
    }

    private static void SetColor(GameObject target, Color color)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if(renderer == null) return;

        renderer.material.color = color;
    }
#endif
}
