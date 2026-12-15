using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DeterministicOrbit : MonoBehaviour
{
    public enum PlanetType
    {
        Earth,
        Mars,
        Mercury,
        Venus,
        Jupiter,
        Saturn,
        Uranus,
        Neptune
    }

    [Header("--- Orbit Settings ---")]
    public PlanetType planetType = PlanetType.Earth;
    public Transform sun;

    [Header("--- Elliptical Orbit Model ---")]
    public float semiMajorAxisAU = 1f;
    [Range(0f, 0.95f)] public float eccentricity = 0.0167f;
    public float argumentOfPeriapsisDegrees = 0f;

    [Header("--- SpaceScene Visuals ---")]
    public bool drawOrbitLine = true;
    [Range(64, 512)] public int orbitLineSegments = 256;
    public float orbitLineWidth = 6f;
    public bool applyVisualScaleInSpaceScene = true;

    [HideInInspector] public float orbitalRadius;
    [HideInInspector] public float orbitalPeriodDays;
    [HideInInspector] public float currentOrbitalDistance;
    [HideInInspector] public float currentMeanAnomalyDegrees;
    [HideInInspector] public float currentEccentricAnomalyDegrees;
    [HideInInspector] public float currentTrueAnomalyDegrees;

    private const string SpaceSceneName = "SpaceScene";
    private const string SunObjectName = "Sun";
    private const string OrbitLineRootName = "SolarSystem_OrbitLines";
    private const float AuToUnityUnits = 500f;
    private const float LegacyEarthOrbitRadius = 100f;
    private const float LegacyMarsOrbitRadius = 152.4f;
    private const float LegacyMarsOrbitalPeriodDays = 686.98f;
    private const float EarthOrbitalPeriodDays = 365.25f;
    private const int KeplerSolverIterations = 8;

    private static readonly PlanetType[] SpaceScenePlanetOrder =
    {
        PlanetType.Mercury,
        PlanetType.Venus,
        PlanetType.Earth,
        PlanetType.Mars,
        PlanetType.Jupiter,
        PlanetType.Saturn,
        PlanetType.Uranus,
        PlanetType.Neptune
    };

    private static readonly Dictionary<PlanetType, PlanetOrbitDefinition> SpaceSceneDefinitions =
        new Dictionary<PlanetType, PlanetOrbitDefinition>
        {
            { PlanetType.Mercury, new PlanetOrbitDefinition("Mercury", 0.387f, 0.2056f, 87.97f, 8f, 35f, 0f, new Color(0.58f, 0.55f, 0.50f, 1f), "Assets/Planets of the Solar System 3D/Materials/URP_Mercury_2k.mat") },
            { PlanetType.Venus, new PlanetOrbitDefinition("Venus", 0.723f, 0.0068f, 224.70f, 12f, 75f, 0f, new Color(0.88f, 0.65f, 0.34f, 1f), "Assets/Planets of the Solar System 3D/Materials/URP_Venus_2k.mat") },
            { PlanetType.Earth, new PlanetOrbitDefinition("Earth", 1.000f, 0.0167f, 365.25f, 13f, 0f, 0f, new Color(0.24f, 0.48f, 0.95f, 1f), "Assets/Planets of the Solar System 3D/Materials/URP_Earth_2k.mat") },
            { PlanetType.Mars, new PlanetOrbitDefinition("Mars", 1.524f, 0.0934f, 686.98f, 10f, 117.7f, 0f, new Color(0.80f, 0.32f, 0.20f, 1f), "Assets/Planets of the Solar System 3D/Materials/URP_Mars_2k.mat") },
            { PlanetType.Jupiter, new PlanetOrbitDefinition("Jupiter", 5.203f, 0.0489f, 4332.59f, 30f, 225f, 0f, new Color(0.78f, 0.61f, 0.45f, 1f), "Assets/Planets of the Solar System 3D/Materials/URP_Jupiter_2k.mat") },
            { PlanetType.Saturn, new PlanetOrbitDefinition("Saturn", 9.537f, 0.0565f, 10759.22f, 26f, 305f, 0f, new Color(0.86f, 0.75f, 0.55f, 1f), "Assets/Planets of the Solar System 3D/Materials/URP_Saturn_2k.mat") },
            { PlanetType.Uranus, new PlanetOrbitDefinition("Uranus", 19.191f, 0.0457f, 30688.5f, 20f, 45f, 0f, new Color(0.45f, 0.82f, 0.86f, 1f), "Assets/Planets of the Solar System 3D/Materials/URP_Uranus_2k.mat") },
            { PlanetType.Neptune, new PlanetOrbitDefinition("Neptune", 30.07f, 0.0113f, 60182f, 20f, 160f, 0f, new Color(0.22f, 0.34f, 0.95f, 1f), "Assets/Planets of the Solar System 3D/Materials/URP_Neptune_2k.mat") }
        };

    private static readonly Dictionary<PlanetType, Material> RuntimePlanetMaterials = new Dictionary<PlanetType, Material>();
    private static Material orbitLineMaterial;
    private static Material saturnRingMaterial;

    private bool hasInitializedAngle;
    private LineRenderer orbitLineRenderer;

    private void Awake()
    {
        ResolveSunReference();
        ApplyOrbitDefinitionForCurrentScene();
    }

    private void Start()
    {
        ResolveSunReference();
        EnsureSpaceScenePlanets();
        ApplyOrbitDefinitionForCurrentScene();
        InitializeStartingAngle();
        ApplySpaceSceneVisuals();
        UpdatePosition();
        RefreshOrbitLine();
        RefreshSaturnRing();
    }

    private void OnValidate()
    {
        orbitLineSegments = Mathf.Clamp(orbitLineSegments, 64, 512);
        orbitLineWidth = Mathf.Max(0.05f, orbitLineWidth);
        eccentricity = Mathf.Clamp(eccentricity, 0f, 0.95f);
        ApplyOrbitDefinitionForCurrentScene();
    }

    private void Update()
    {
        if (sun == null)
        {
            ResolveSunReference();
            if (sun == null)
                return;
        }

        if (orbitalPeriodDays <= 0f || orbitalRadius <= 0f)
        {
            ApplyOrbitDefinitionForCurrentScene();
        }

        float degreesPerDay = 360f / Mathf.Max(0.001f, orbitalPeriodDays);
        float speedMultiplier = 1f;

        if (SceneManager.GetActiveScene().name == "EarthScene")
        {
            speedMultiplier = EarthSceneController.CurrentSpeedMultiplier;
        }

        currentMeanAnomalyDegrees = NormalizeDegrees(currentMeanAnomalyDegrees + degreesPerDay * Time.deltaTime * speedMultiplier);

        UpdatePosition();

        if (drawOrbitLine && IsSpaceScene() && orbitLineRenderer == null)
        {
            RefreshOrbitLine();
        }
    }

    public float GetCurrentAngle()
    {
        if (sun != null)
        {
            Vector3 offset = transform.position - sun.position;
            offset.y = 0f;

            if (offset.sqrMagnitude > 0.001f)
            {
                return NormalizeDegrees(Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg);
            }
        }

        return NormalizeDegrees(currentTrueAnomalyDegrees + argumentOfPeriapsisDegrees);
    }

    public Vector3 GetOrbitalVelocityVector()
    {
        OrbitState state = CalculateOrbitState(currentMeanAnomalyDegrees);
        float radius = Mathf.Max(0.001f, state.Radius);
        float semiMajorAxisUnits = Mathf.Max(0.001f, orbitalRadius);
        float visVivaTerm = Mathf.Max(0.001f, (2f / radius) - (1f / semiMajorAxisUnits));
        float speedMagnitude = Mathf.Sqrt(GetSolarGravityConstant() * visVivaTerm);

        Vector3 tangentDirection = state.TangentDirection;
        if (tangentDirection.sqrMagnitude < 0.001f)
        {
            Vector3 radialVector = transform.position - sun.position;
            radialVector.y = 0f;

            if (radialVector.sqrMagnitude < 0.001f)
            {
                float angle = GetCurrentAngle() * Mathf.Deg2Rad;
                radialVector = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }

            radialVector.Normalize();
            tangentDirection = new Vector3(-radialVector.z, 0f, radialVector.x);
        }

        return tangentDirection.normalized * speedMagnitude;
    }

    public float GetSolarGravityConstant()
    {
        PlanetOrbitDefinition referenceDefinition = GetDefinitionForCurrentScene(PlanetType.Earth);
        return CalculateSolarGravityConstant(referenceDefinition.SemiMajorAxisUnits, referenceDefinition.OrbitalPeriodDays);
    }

    public static float GetDefaultSolarGravityConstant()
    {
        PlanetOrbitDefinition referenceDefinition = SpaceSceneDefinitions[PlanetType.Earth];
        return CalculateSolarGravityConstant(referenceDefinition.SemiMajorAxisUnits, referenceDefinition.OrbitalPeriodDays);
    }

    public static float CalculateSolarGravityConstant(float referenceOrbitRadius, float referenceOrbitalPeriodDays)
    {
        float angularSpeed = (2f * Mathf.PI) / Mathf.Max(0.001f, referenceOrbitalPeriodDays);
        return angularSpeed * angularSpeed * referenceOrbitRadius * referenceOrbitRadius * referenceOrbitRadius;
    }

    public static float CalculateHohmannPeriapsisSpeed(float innerOrbitRadius, float outerOrbitRadius, float solarGravityConstant)
    {
        float r1 = Mathf.Max(0.001f, Mathf.Min(innerOrbitRadius, outerOrbitRadius));
        float r2 = Mathf.Max(0.001f, Mathf.Max(innerOrbitRadius, outerOrbitRadius));
        return Mathf.Sqrt((2f * solarGravityConstant * r2) / (r1 * (r1 + r2)));
    }

    private void ResolveSunReference()
    {
        if (sun != null)
            return;

        GameObject sunObject = GameObject.Find(SunObjectName);
        if (sunObject != null)
        {
            sun = sunObject.transform;
        }
    }

    private void EnsureSpaceScenePlanets()
    {
        if (!IsSpaceScene() || sun == null)
            return;

        foreach (PlanetType type in SpaceScenePlanetOrder)
        {
            PlanetOrbitDefinition definition = SpaceSceneDefinitions[type];
            GameObject planetObject = GameObject.Find(definition.ObjectName);

            if (planetObject == null)
            {
                planetObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                planetObject.name = definition.ObjectName;
            }

            DeterministicOrbit orbit = planetObject.GetComponent<DeterministicOrbit>();
            if (orbit == null)
            {
                orbit = planetObject.AddComponent<DeterministicOrbit>();
            }

            orbit.planetType = type;
            orbit.sun = sun;
            orbit.ApplyOrbitDefinitionForCurrentScene();
            orbit.InitializeStartingAngle();
            orbit.ApplySpaceSceneVisuals();
            orbit.UpdatePosition();
            orbit.RefreshOrbitLine();
            orbit.RefreshSaturnRing();
        }
    }

    private void ApplyOrbitDefinitionForCurrentScene()
    {
        PlanetOrbitDefinition definition = GetDefinitionForCurrentScene(planetType);
        semiMajorAxisAU = definition.SemiMajorAxisAU;
        eccentricity = Mathf.Clamp(definition.Eccentricity, 0f, 0.95f);
        argumentOfPeriapsisDegrees = definition.ArgumentOfPeriapsisDegrees;
        orbitalRadius = definition.SemiMajorAxisUnits;
        orbitalPeriodDays = definition.OrbitalPeriodDays;
    }

    private PlanetOrbitDefinition GetDefinitionForCurrentScene(PlanetType type)
    {
        if (IsSpaceScene() || type != PlanetType.Earth && type != PlanetType.Mars)
        {
            return SpaceSceneDefinitions[type];
        }

        if (type == PlanetType.Mars)
        {
            return new PlanetOrbitDefinition("Mars", LegacyMarsOrbitRadius / AuToUnityUnits, 0f, LegacyMarsOrbitalPeriodDays, 10f, 117.7f, 0f,
                SpaceSceneDefinitions[PlanetType.Mars].DisplayColor, SpaceSceneDefinitions[PlanetType.Mars].MaterialPath);
        }

        return new PlanetOrbitDefinition("Earth", LegacyEarthOrbitRadius / AuToUnityUnits, 0f, EarthOrbitalPeriodDays, 13f, 0f, 0f,
            SpaceSceneDefinitions[PlanetType.Earth].DisplayColor, SpaceSceneDefinitions[PlanetType.Earth].MaterialPath);
    }

    private void InitializeStartingAngle()
    {
        if (hasInitializedAngle)
            return;

        if (OrbitalDataBridge.IsDataInitialized)
        {
            if (planetType == PlanetType.Earth)
            {
                currentMeanAnomalyDegrees = ConvertSunAngleToMeanAnomaly(OrbitalDataBridge.LaunchEarthAngle);
            }
            else if (planetType == PlanetType.Mars)
            {
                currentMeanAnomalyDegrees = ConvertSunAngleToMeanAnomaly(OrbitalDataBridge.LaunchMarsAngle);
            }
            else
            {
                currentMeanAnomalyDegrees = ConvertSunAngleToMeanAnomaly(SpaceSceneDefinitions[planetType].DefaultSunAngleDegrees);
            }
        }
        else
        {
            currentMeanAnomalyDegrees = ConvertSunAngleToMeanAnomaly(GetDefinitionForCurrentScene(planetType).DefaultSunAngleDegrees);
        }

        currentMeanAnomalyDegrees = NormalizeDegrees(currentMeanAnomalyDegrees);
        hasInitializedAngle = true;
    }

    private void UpdatePosition()
    {
        if (sun == null)
            return;

        OrbitState state = CalculateOrbitState(currentMeanAnomalyDegrees);
        transform.position = sun.position + state.PositionOffset;

        currentOrbitalDistance = state.Radius;
        currentEccentricAnomalyDegrees = NormalizeDegrees(state.EccentricAnomalyRadians * Mathf.Rad2Deg);
        currentTrueAnomalyDegrees = NormalizeDegrees(state.TrueAnomalyRadians * Mathf.Rad2Deg);
    }

    private OrbitState CalculateOrbitState(float meanAnomalyDegrees)
    {
        float semiMajorAxisUnits = Mathf.Max(0.001f, orbitalRadius);
        float clampedEccentricity = Mathf.Clamp(eccentricity, 0f, 0.95f);
        float meanAnomalyRadians = NormalizeRadians(meanAnomalyDegrees * Mathf.Deg2Rad);
        float eccentricAnomalyRadians = SolveEccentricAnomaly(meanAnomalyRadians, clampedEccentricity);

        float cosE = Mathf.Cos(eccentricAnomalyRadians);
        float sinE = Mathf.Sin(eccentricAnomalyRadians);
        float oneMinusESquared = Mathf.Max(0f, 1f - clampedEccentricity * clampedEccentricity);
        float sqrtOneMinusESquared = Mathf.Sqrt(oneMinusESquared);
        float semiMinorAxisUnits = semiMajorAxisUnits * sqrtOneMinusESquared;

        float localX = semiMajorAxisUnits * (cosE - clampedEccentricity);
        float localZ = semiMinorAxisUnits * sinE;
        Vector3 positionOffset = RotateAroundY(new Vector3(localX, 0f, localZ), argumentOfPeriapsisDegrees);

        Vector3 tangentDirection = RotateAroundY(new Vector3(-semiMajorAxisUnits * sinE, 0f, semiMinorAxisUnits * cosE), argumentOfPeriapsisDegrees);
        if (tangentDirection.sqrMagnitude > 0.001f)
        {
            tangentDirection.Normalize();
        }

        float radius = Mathf.Max(0.001f, semiMajorAxisUnits * (1f - clampedEccentricity * cosE));
        float trueAnomalyRadians = Mathf.Atan2(sqrtOneMinusESquared * sinE, cosE - clampedEccentricity);

        return new OrbitState(positionOffset, tangentDirection, radius, eccentricAnomalyRadians, trueAnomalyRadians);
    }

    private static float SolveEccentricAnomaly(float meanAnomalyRadians, float clampedEccentricity)
    {
        if (clampedEccentricity < 0.0001f)
        {
            return meanAnomalyRadians;
        }

        float eccentricAnomalyRadians = clampedEccentricity < 0.8f ? meanAnomalyRadians : Mathf.PI;

        for (int i = 0; i < KeplerSolverIterations; i++)
        {
            float f = eccentricAnomalyRadians - clampedEccentricity * Mathf.Sin(eccentricAnomalyRadians) - meanAnomalyRadians;
            float derivative = 1f - clampedEccentricity * Mathf.Cos(eccentricAnomalyRadians);

            if (Mathf.Abs(derivative) < 0.00001f)
                break;

            eccentricAnomalyRadians -= f / derivative;
        }

        return eccentricAnomalyRadians;
    }

    private float ConvertSunAngleToMeanAnomaly(float sunAngleDegrees)
    {
        float sunAngleRadians = NormalizeDegrees(sunAngleDegrees) * Mathf.Deg2Rad;
        Vector3 globalDirection = new Vector3(Mathf.Cos(sunAngleRadians), 0f, Mathf.Sin(sunAngleRadians));
        Vector3 localDirection = RotateAroundY(globalDirection, -argumentOfPeriapsisDegrees);
        float trueAnomalyRadians = Mathf.Atan2(localDirection.z, localDirection.x);

        float clampedEccentricity = Mathf.Clamp(eccentricity, 0f, 0.95f);
        float sqrtOneMinusESquared = Mathf.Sqrt(Mathf.Max(0f, 1f - clampedEccentricity * clampedEccentricity));
        float eccentricAnomalyRadians = Mathf.Atan2(
            sqrtOneMinusESquared * Mathf.Sin(trueAnomalyRadians),
            clampedEccentricity + Mathf.Cos(trueAnomalyRadians));

        float meanAnomalyRadians = eccentricAnomalyRadians - clampedEccentricity * Mathf.Sin(eccentricAnomalyRadians);
        return NormalizeDegrees(meanAnomalyRadians * Mathf.Rad2Deg);
    }

    private void ApplySpaceSceneVisuals()
    {
        if (!IsSpaceScene() || !applyVisualScaleInSpaceScene)
            return;

        PlanetOrbitDefinition definition = SpaceSceneDefinitions[planetType];
        transform.localScale = Vector3.one * definition.VisualScale;

        Renderer renderer = GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = GetPlanetMaterial(planetType, definition);
        }
    }

    private void RefreshOrbitLine()
    {
        if (!IsSpaceScene() || !drawOrbitLine || sun == null)
            return;

        Transform orbitRoot = FindOrCreateOrbitLineRoot();
        if (orbitRoot == null)
            return;

        PlanetOrbitDefinition definition = SpaceSceneDefinitions[planetType];
        string orbitObjectName = $"{definition.ObjectName}_OrbitLine";
        Transform existingLine = orbitRoot.Find(orbitObjectName);
        GameObject orbitObject = existingLine != null ? existingLine.gameObject : new GameObject(orbitObjectName);

        orbitObject.transform.SetParent(orbitRoot);
        orbitObject.transform.position = Vector3.zero;
        orbitObject.transform.rotation = Quaternion.identity;
        orbitObject.transform.localScale = Vector3.one;

        orbitLineRenderer = orbitObject.GetComponent<LineRenderer>();
        if (orbitLineRenderer == null)
        {
            orbitLineRenderer = orbitObject.AddComponent<LineRenderer>();
        }

        int segmentCount = Mathf.Clamp(orbitLineSegments, 64, 512);
        orbitLineRenderer.useWorldSpace = true;
        orbitLineRenderer.loop = true;
        orbitLineRenderer.positionCount = segmentCount;
        orbitLineRenderer.widthMultiplier = Mathf.Clamp(orbitalRadius * 0.0025f, orbitLineWidth, 22f);
        orbitLineRenderer.numCapVertices = 2;
        orbitLineRenderer.numCornerVertices = 2;
        orbitLineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        orbitLineRenderer.receiveShadows = false;
        orbitLineRenderer.material = GetOrbitLineMaterial();

        Color orbitColor = definition.DisplayColor;
        orbitColor.a = 0.32f;
        orbitLineRenderer.startColor = orbitColor;
        orbitLineRenderer.endColor = orbitColor;

        Vector3[] positions = new Vector3[segmentCount];
        for (int i = 0; i < segmentCount; i++)
        {
            float meanAnomaly = (i / (float)segmentCount) * 360f;
            positions[i] = sun.position + CalculateOrbitState(meanAnomaly).PositionOffset;
        }

        orbitLineRenderer.SetPositions(positions);
    }

    private Transform FindOrCreateOrbitLineRoot()
    {
        GameObject rootObject = GameObject.Find(OrbitLineRootName);
        if (rootObject == null)
        {
            rootObject = new GameObject(OrbitLineRootName);
        }

        return rootObject.transform;
    }

    private void RefreshSaturnRing()
    {
        if (!IsSpaceScene() || planetType != PlanetType.Saturn)
            return;

        Transform ringRoot = transform.Find("Saturn_Ring");
        if (ringRoot == null)
        {
            ringRoot = new GameObject("Saturn_Ring").transform;
            ringRoot.SetParent(transform);
        }

        ringRoot.localPosition = Vector3.zero;
        ringRoot.localRotation = Quaternion.identity;
        ringRoot.localScale = Vector3.one;

        BuildLocalRingLine(ringRoot, "Saturn_Ring_InnerBand", 0.78f, 0.035f, new Color(0.90f, 0.80f, 0.58f, 0.62f));
        BuildLocalRingLine(ringRoot, "Saturn_Ring_OuterBand", 1.08f, 0.045f, new Color(0.72f, 0.66f, 0.54f, 0.42f));
    }

    private void BuildLocalRingLine(Transform parent, string objectName, float radius, float width, Color color)
    {
        Transform existing = parent.Find(objectName);
        GameObject lineObject = existing != null ? existing.gameObject : new GameObject(objectName);
        lineObject.transform.SetParent(parent);
        lineObject.transform.localPosition = Vector3.zero;
        lineObject.transform.localRotation = Quaternion.identity;
        lineObject.transform.localScale = Vector3.one;

        LineRenderer lineRenderer = lineObject.GetComponent<LineRenderer>();
        if (lineRenderer == null)
        {
            lineRenderer = lineObject.AddComponent<LineRenderer>();
        }

        const int segmentCount = 160;
        lineRenderer.useWorldSpace = false;
        lineRenderer.loop = true;
        lineRenderer.positionCount = segmentCount;
        lineRenderer.widthMultiplier = width;
        lineRenderer.numCapVertices = 2;
        lineRenderer.numCornerVertices = 2;
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;
        lineRenderer.material = GetSaturnRingMaterial();
        lineRenderer.startColor = color;
        lineRenderer.endColor = color;

        Vector3[] positions = new Vector3[segmentCount];
        for (int i = 0; i < segmentCount; i++)
        {
            float angle = (i / (float)segmentCount) * 2f * Mathf.PI;
            positions[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
        }

        lineRenderer.SetPositions(positions);
    }

    private Material GetPlanetMaterial(PlanetType type, PlanetOrbitDefinition definition)
    {
#if UNITY_EDITOR
        Material assetMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(definition.MaterialPath);
        if (assetMaterial != null)
        {
            return assetMaterial;
        }
#endif

        if (RuntimePlanetMaterials.TryGetValue(type, out Material existingMaterial) && existingMaterial != null)
        {
            return existingMaterial;
        }

        Material material = CreateRuntimeMaterial($"Runtime_{definition.ObjectName}_Material", definition.DisplayColor);
        RuntimePlanetMaterials[type] = material;
        return material;
    }

    private Material GetOrbitLineMaterial()
    {
        if (orbitLineMaterial == null)
        {
            orbitLineMaterial = CreateTransparentLineMaterial("SolarSystem_OrbitLine_Material");
        }

        return orbitLineMaterial;
    }

    private Material GetSaturnRingMaterial()
    {
#if UNITY_EDITOR
        Material assetMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Planets of the Solar System 3D/Materials/URP_Saturn_Ring.mat");
        if (assetMaterial != null)
        {
            return assetMaterial;
        }
#endif

        if (saturnRingMaterial == null)
        {
            saturnRingMaterial = CreateTransparentLineMaterial("Saturn_Runtime_Ring_Material");
        }

        return saturnRingMaterial;
    }

    private Material CreateRuntimeMaterial(string materialName, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        Material material = new Material(shader);
        material.name = materialName;
        material.hideFlags = HideFlags.DontSave;

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.35f);

        return material;
    }

    private Material CreateTransparentLineMaterial(string materialName)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        }

        Material material = new Material(shader);
        material.name = materialName;
        material.hideFlags = HideFlags.DontSave;
        return material;
    }

    private bool IsSpaceScene()
    {
        return SceneManager.GetActiveScene().name == SpaceSceneName;
    }

    private static Vector3 RotateAroundY(Vector3 vector, float degrees)
    {
        if (Mathf.Abs(degrees) < 0.0001f)
            return vector;

        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector3(vector.x * cos - vector.z * sin, vector.y, vector.x * sin + vector.z * cos);
    }

    private static float NormalizeDegrees(float degrees)
    {
        degrees %= 360f;
        if (degrees < 0f)
        {
            degrees += 360f;
        }

        return degrees;
    }

    private static float NormalizeRadians(float radians)
    {
        radians %= 2f * Mathf.PI;
        if (radians < 0f)
        {
            radians += 2f * Mathf.PI;
        }

        return radians;
    }

    private readonly struct OrbitState
    {
        public readonly Vector3 PositionOffset;
        public readonly Vector3 TangentDirection;
        public readonly float Radius;
        public readonly float EccentricAnomalyRadians;
        public readonly float TrueAnomalyRadians;

        public OrbitState(Vector3 positionOffset, Vector3 tangentDirection, float radius,
            float eccentricAnomalyRadians, float trueAnomalyRadians)
        {
            PositionOffset = positionOffset;
            TangentDirection = tangentDirection;
            Radius = radius;
            EccentricAnomalyRadians = eccentricAnomalyRadians;
            TrueAnomalyRadians = trueAnomalyRadians;
        }
    }

    private readonly struct PlanetOrbitDefinition
    {
        public readonly string ObjectName;
        public readonly float SemiMajorAxisAU;
        public readonly float Eccentricity;
        public readonly float OrbitalPeriodDays;
        public readonly float VisualScale;
        public readonly float DefaultSunAngleDegrees;
        public readonly float ArgumentOfPeriapsisDegrees;
        public readonly Color DisplayColor;
        public readonly string MaterialPath;

        public float SemiMajorAxisUnits => SemiMajorAxisAU * AuToUnityUnits;

        public PlanetOrbitDefinition(string objectName, float semiMajorAxisAU, float eccentricity, float orbitalPeriodDays,
            float visualScale, float defaultSunAngleDegrees, float argumentOfPeriapsisDegrees, Color displayColor, string materialPath)
        {
            ObjectName = objectName;
            SemiMajorAxisAU = semiMajorAxisAU;
            Eccentricity = eccentricity;
            OrbitalPeriodDays = orbitalPeriodDays;
            VisualScale = visualScale;
            DefaultSunAngleDegrees = defaultSunAngleDegrees;
            ArgumentOfPeriapsisDegrees = argumentOfPeriapsisDegrees;
            DisplayColor = displayColor;
            MaterialPath = materialPath;
        }
    }
}
