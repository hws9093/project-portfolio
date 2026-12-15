using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class LaunchSiteDecorator : MonoBehaviour
{
    [SerializeField] private bool buildInEditMode = true;
    [SerializeField] private string environmentRootName = "LaunchSite_Environment";
    [SerializeField] private string decorationRootName = "LaunchSite_Decorations";
    [SerializeField] private string centerReferenceName = "Internal_Rotator";

    private static readonly Color ConcreteColor = new Color(0.30f, 0.32f, 0.32f, 1f);
    private static readonly Color DarkMetalColor = new Color(0.08f, 0.09f, 0.10f, 1f);
    private static readonly Color PanelColor = new Color(0.14f, 0.18f, 0.21f, 1f);
    private static readonly Color GlassColor = new Color(0.05f, 0.25f, 0.55f, 1f);
    private static readonly Color SafetyYellowColor = new Color(0.95f, 0.68f, 0.12f, 1f);
    private static readonly Color FuelWhiteColor = new Color(0.82f, 0.84f, 0.80f, 1f);
    private static readonly Color PipeColor = new Color(0.55f, 0.58f, 0.58f, 1f);
    private static readonly Color RoadColor = new Color(0.06f, 0.065f, 0.07f, 1f);
    private static readonly Color SolarColor = new Color(0.02f, 0.08f, 0.18f, 1f);
    private static readonly Dictionary<Color, Material> SharedMaterials = new Dictionary<Color, Material>();

    private void OnEnable()
    {
        BuildIfNeeded();
    }

    private void Start()
    {
        BuildIfNeeded();
    }

    private void OnValidate()
    {
        // OnValidate runs inside Unity's validation pipeline, where immediate
        // object/component destruction is not allowed. Rebuild manually from
        // the context menu or let OnEnable/Start create missing decorations.
    }

    [ContextMenu("Rebuild Launch Site Decorations")]
    private void RebuildFromInspector()
    {
        RebuildDecorations();
    }

    public static void RebuildAllDecorators()
    {
        LaunchSiteDecorator[] decorators = FindObjectsByType<LaunchSiteDecorator>(FindObjectsSortMode.None);
        foreach (LaunchSiteDecorator decorator in decorators)
        {
            if (decorator != null)
            {
                decorator.RebuildDecorations();
            }
        }
    }

    public void RebuildDecorations()
    {
        if (!TryGetLaunchSiteCenter(out Vector3 center))
            return;

        Transform root = FindOrCreateDecorationRoot();
        if (root == null)
            return;

        ClearEditorSelectionIfInside(root);
        ClearChildren(root);
        BuildDecorations(root, center);
    }

    private void BuildIfNeeded()
    {
        if (!Application.isPlaying && !buildInEditMode)
            return;

        if (!gameObject.scene.IsValid())
            return;

        if (!TryGetLaunchSiteCenter(out Vector3 center))
            return;

        Transform root = FindOrCreateDecorationRoot();
        if (root == null)
            return;

        if (root.childCount > 0)
            return;

        BuildDecorations(root, center);
    }

    private Transform FindOrCreateDecorationRoot()
    {
        Transform parent = FindNamedTransform(environmentRootName);
        if (parent == null)
            return null;

        Transform existingRoot = parent.Find(decorationRootName);
        if (existingRoot != null)
            return existingRoot;

        GameObject rootObject = new GameObject(decorationRootName);
        rootObject.transform.SetParent(parent);
        rootObject.transform.localPosition = Vector3.zero;
        rootObject.transform.localRotation = Quaternion.identity;
        rootObject.transform.localScale = Vector3.one;
        return rootObject.transform;
    }

    private void ClearEditorSelectionIfInside(Transform root)
    {
#if UNITY_EDITOR
        if (Application.isPlaying || root == null)
            return;

        Object selectedObject = UnityEditor.Selection.activeObject;
        if (selectedObject == null)
            return;

        GameObject selectedGameObject = selectedObject as GameObject;
        if (selectedGameObject == null)
        {
            Component selectedComponent = selectedObject as Component;
            if (selectedComponent != null)
            {
                selectedGameObject = selectedComponent.gameObject;
            }
        }

        if (selectedGameObject == null)
            return;

        Transform selectedTransform = selectedGameObject.transform;
        if (selectedTransform == root || selectedTransform.IsChildOf(root))
        {
            UnityEditor.Selection.activeObject = root.gameObject;
        }
#endif
    }

    private bool TryGetLaunchSiteCenter(out Vector3 center)
    {
        Transform reference = FindNamedTransform(centerReferenceName);
        if (reference != null)
        {
            Vector3 position = reference.position;
            center = new Vector3(position.x, 0f, position.z);
            return true;
        }

        Real_SpinLauncher launcher = FindFirstObjectByType<Real_SpinLauncher>();
        if (launcher != null && launcher.internalRotator != null)
        {
            Vector3 position = launcher.internalRotator.position;
            center = new Vector3(position.x, 0f, position.z);
            return true;
        }

        center = Vector3.zero;
        return false;
    }

    private Transform FindNamedTransform(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        GameObject foundObject = GameObject.Find(objectName);
        return foundObject != null ? foundObject.transform : null;
    }

    private void BuildDecorations(Transform root, Vector3 center)
    {
        BuildMissionControl(root, center);
        BuildVehicleHangar(root, center);
        BuildFuelFarm(root, center);
        BuildResearchCampus(root, center);
        BuildResearchExpansion(root, center);
        BuildSolarArray(root, center);
        BuildServiceVehicles(root, center);
        BuildCableTrays(root, center);
        BuildLightTowers(root, center);
        BuildPerimeterFence(root, center);
        BuildRoadMarkings(root, center);
        CreateMarker(root, "RearBase_SpreadMarker_200");
    }

    private void BuildResearchCampus(Transform root, Vector3 center)
    {
        Vector3 labCenter = center + new Vector3(-55f, 9.75f, 82f);

        CreatePrimitive(PrimitiveType.Cube, "ResearchLab_MainBuilding", root, labCenter,
            Quaternion.Euler(0f, -18f, 0f), new Vector3(69f, 19.5f, 45f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Cube, "ResearchLab_UpperFloor", root, labCenter + new Vector3(-3f, 15.75f, 0f),
            Quaternion.Euler(0f, -18f, 0f), new Vector3(51f, 10.5f, 33f), PanelColor);
        CreatePrimitive(PrimitiveType.Cube, "ResearchLab_WindowBand", root, labCenter + new Vector3(2.1f, 16.2f, -22.6f),
            Quaternion.Euler(0f, -18f, 0f), new Vector3(42f, 3.3f, 0.25f), GlassColor);

        Vector3 domeCenter = center + new Vector3(35f, 6.3f, 96f);
        CreatePrimitive(PrimitiveType.Cylinder, "ResearchDome_Base", root, domeCenter,
            Quaternion.identity, new Vector3(22.5f, 3.2f, 22.5f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Sphere, "ResearchDome_Glass", root, domeCenter + new Vector3(0f, 10.2f, 0f),
            Quaternion.identity, new Vector3(24f, 15f, 24f), GlassColor);

        Vector3 cleanRoomCenter = center + new Vector3(-135f, 11.25f, 88f);
        CreatePrimitive(PrimitiveType.Cube, "CleanRoom_Module", root, cleanRoomCenter,
            Quaternion.Euler(0f, -18f, 0f), new Vector3(54f, 22.5f, 36f), FuelWhiteColor);
        CreatePrimitive(PrimitiveType.Cube, "CleanRoom_Airlock", root, cleanRoomCenter + new Vector3(-30f, -4.5f, -1.5f),
            Quaternion.Euler(0f, -18f, 0f), new Vector3(10.5f, 10.5f, 16.5f), DarkMetalColor);

        CreateBeam("ResearchCampus_Walkway_A", root, labCenter + new Vector3(-33f, 7.8f, 4.5f), cleanRoomCenter + new Vector3(21f, 7.8f, -1.5f), 2.7f, PanelColor);
        CreateBeam("ResearchCampus_Walkway_B", root, labCenter + new Vector3(33f, 7.5f, 6f), domeCenter + new Vector3(-21f, 7.5f, -3f), 2.4f, PanelColor);

        BuildAntennaArray(root, center + new Vector3(112f, 0f, 82f));
    }

    private void BuildResearchExpansion(Transform root, Vector3 center)
    {
        BuildDataCenter(root, center);
        BuildHabitationComplex(root, center);
        BuildMaterialsLab(root, center);
        BuildObservationTower(root, center);
        BuildEngineTestStand(root, center);
        BuildGreenhouseDome(root, center);
        BuildRearResearchSkyline(root, center);
        BuildResearchRoads(root, center);
    }

    private void BuildDataCenter(Transform root, Vector3 center)
    {
        Vector3 dataCenter = center + new Vector3(-205f, 10.5f, 118f);

        CreatePrimitive(PrimitiveType.Cube, "DataCenter_MainBlock", root, dataCenter,
            Quaternion.Euler(0f, 12f, 0f), new Vector3(63f, 21f, 42f), PanelColor);
        CreatePrimitive(PrimitiveType.Cube, "DataCenter_ServerWing", root, dataCenter + new Vector3(42f, -1.8f, 2.25f),
            Quaternion.Euler(0f, 12f, 0f), new Vector3(45f, 16.5f, 33f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Cube, "DataCenter_WindowStrip", root, dataCenter + new Vector3(-1.5f, 7.5f, -21.2f),
            Quaternion.Euler(0f, 12f, 0f), new Vector3(45f, 2.7f, 0.25f), GlassColor);

        for (int i = 0; i < 4; i++)
        {
            CreatePrimitive(PrimitiveType.Cube, $"DataCenter_RooftopCooler_{i + 1}", root,
                dataCenter + new Vector3(-22.5f + i * 13.5f, 12.6f, 7.5f),
                Quaternion.Euler(0f, 12f, 0f), new Vector3(6.6f, 2.25f, 9f), DarkMetalColor);
        }

        CreateBeam("DataCenter_CableBridge", root, dataCenter + new Vector3(9f, 3f, -2f),
            center + new Vector3(-80f, 6f, 88f), 1.2f, DarkMetalColor);
    }

    private void BuildHabitationComplex(Transform root, Vector3 center)
    {
        Vector3 habCenter = center + new Vector3(165f, 3.45f, 98f);

        CreatePrimitive(PrimitiveType.Cube, "CrewHab_BlockA", root, habCenter,
            Quaternion.Euler(0f, -8f, 0f), new Vector3(33f, 6.9f, 18f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Cube, "CrewHab_BlockB", root, habCenter + new Vector3(0f, 0f, -15f),
            Quaternion.Euler(0f, -8f, 0f), new Vector3(33f, 6.9f, 18f), ConcreteColor);
        CreateBeam("CrewHab_Connector", root, habCenter + new Vector3(0f, 2.1f, -6f),
            habCenter + new Vector3(0f, 2.1f, -9f), 3.6f, PanelColor);

        for (int i = 0; i < 4; i++)
        {
            CreatePrimitive(PrimitiveType.Cube, $"CrewHab_Window_A_{i + 1}", root,
                habCenter + new Vector3(-8f + i * 5f, 1.0f, -6.1f),
                Quaternion.Euler(0f, -8f, 0f), new Vector3(3.6f, 1.05f, 0.16f), GlassColor);
            CreatePrimitive(PrimitiveType.Cube, $"CrewHab_Window_B_{i + 1}", root,
                habCenter + new Vector3(-8f + i * 5f, 1.0f, -21.1f),
                Quaternion.Euler(0f, -8f, 0f), new Vector3(3.6f, 1.05f, 0.16f), GlassColor);
        }
    }

    private void BuildMaterialsLab(Transform root, Vector3 center)
    {
        Vector3 labCenter = center + new Vector3(82f, 4.5f, 122f);

        CreatePrimitive(PrimitiveType.Cube, "MaterialsLab_MainHall", root, labCenter,
            Quaternion.Euler(0f, 28f, 0f), new Vector3(39f, 9f, 24f), FuelWhiteColor);
        CreatePrimitive(PrimitiveType.Cube, "MaterialsLab_HazardBay", root, labCenter + new Vector3(25.5f, -1.2f, -1.5f),
            Quaternion.Euler(0f, 28f, 0f), new Vector3(21f, 6.6f, 18f), PanelColor);
        CreatePrimitive(PrimitiveType.Cube, "MaterialsLab_YellowStripe", root, labCenter + new Vector3(25.5f, 2.55f, -10.6f),
            Quaternion.Euler(0f, 28f, 0f), new Vector3(16.5f, 0.7f, 0.16f), SafetyYellowColor);

        CreatePrimitive(PrimitiveType.Cylinder, "MaterialsLab_TestChamber", root, labCenter + new Vector3(-25.5f, 1.2f, 6f),
            Quaternion.Euler(90f, 0f, 0f), new Vector3(5f, 6.8f, 5f), DarkMetalColor);
        CreateBeam("MaterialsLab_ServicePipe", root, labCenter + new Vector3(-22.5f, 6.3f, 0f),
            center + new Vector3(35f, 4.8f, 96f), 0.54f, PipeColor);
    }

    private void BuildObservationTower(Transform root, Vector3 center)
    {
        Vector3 basePosition = center + new Vector3(215f, 0f, 86f);

        CreatePrimitive(PrimitiveType.Cylinder, "ObservationTower_Mast", root, basePosition + new Vector3(0f, 16f, 0f),
            Quaternion.identity, new Vector3(2.0f, 16f, 2.0f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cube, "ObservationTower_ControlRoom", root, basePosition + new Vector3(0f, 32f, 0f),
            Quaternion.Euler(0f, -18f, 0f), new Vector3(18f, 8f, 14f), PanelColor);
        CreatePrimitive(PrimitiveType.Cube, "ObservationTower_Glass", root, basePosition + new Vector3(0f, 32.5f, -7.1f),
            Quaternion.Euler(0f, -18f, 0f), new Vector3(14f, 2.5f, 0.18f), GlassColor);
        CreatePrimitive(PrimitiveType.Cylinder, "ObservationTower_Radar", root, basePosition + new Vector3(0f, 38f, 0f),
            Quaternion.Euler(90f, 0f, 0f), new Vector3(5.5f, 0.45f, 5.5f), GlassColor);
    }

    private void BuildEngineTestStand(Transform root, Vector3 center)
    {
        Vector3 standCenter = center + new Vector3(-10f, 0f, 140f);

        CreatePrimitive(PrimitiveType.Cube, "EngineTestStand_FlameTrench", root, standCenter + new Vector3(0f, 0.05f, 0f),
            Quaternion.identity, new Vector3(36f, 0.1f, 15f), RoadColor);
        CreatePrimitive(PrimitiveType.Cube, "EngineTestStand_FrameLeft", root, standCenter + new Vector3(-12f, 7.5f, 0f),
            Quaternion.identity, new Vector3(1.05f, 15f, 1.05f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cube, "EngineTestStand_FrameRight", root, standCenter + new Vector3(12f, 7.5f, 0f),
            Quaternion.identity, new Vector3(1.05f, 15f, 1.05f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cube, "EngineTestStand_FrameTop", root, standCenter + new Vector3(0f, 15f, 0f),
            Quaternion.identity, new Vector3(25.5f, 1.05f, 1.05f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cylinder, "EngineTestStand_TestNozzle", root, standCenter + new Vector3(0f, 9.3f, 0f),
            Quaternion.identity, new Vector3(3.3f, 5.7f, 3.3f), PanelColor);
        CreateBeam("EngineTestStand_ServiceLine", root, standCenter + new Vector3(-12f, 6f, 0f),
            center + new Vector3(-20f, 1.5f, 104f), 0.45f, PipeColor);
    }

    private void BuildGreenhouseDome(Transform root, Vector3 center)
    {
        Vector3 domeCenter = center + new Vector3(135f, 2.7f, 134f);

        CreatePrimitive(PrimitiveType.Cylinder, "BioDome_Base", root, domeCenter,
            Quaternion.identity, new Vector3(10.8f, 1.35f, 10.8f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Sphere, "BioDome_Glass", root, domeCenter + new Vector3(0f, 4.2f, 0f),
            Quaternion.identity, new Vector3(11.1f, 6.9f, 11.1f), GlassColor);
        CreatePrimitive(PrimitiveType.Cube, "BioDome_ServiceShed", root, domeCenter + new Vector3(-15f, 1.2f, 0f),
            Quaternion.Euler(0f, 18f, 0f), new Vector3(9f, 2.4f, 7.5f), PanelColor);
    }

    private void BuildRearResearchSkyline(Transform root, Vector3 center)
    {
        Vector3 commandBlock = center + new Vector3(-160f, 19.5f, 154f);
        CreatePrimitive(PrimitiveType.Cube, "RearBase_CommandBlock", root, commandBlock,
            Quaternion.Euler(0f, -8f, 0f), new Vector3(72f, 39f, 45f), PanelColor);
        CreatePrimitive(PrimitiveType.Cube, "RearBase_CommandGlass", root, commandBlock + new Vector3(0f, 9f, -22.6f),
            Quaternion.Euler(0f, -8f, 0f), new Vector3(54f, 6.8f, 0.25f), GlassColor);

        Vector3 highBay = center + new Vector3(-10f, 28.5f, 164f);
        CreatePrimitive(PrimitiveType.Cube, "RearBase_HighBay", root, highBay,
            Quaternion.Euler(0f, 4f, 0f), new Vector3(108f, 57f, 69f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Cube, "RearBase_HighBayDoor", root, highBay + new Vector3(0f, -9f, -34.8f),
            Quaternion.Euler(0f, 4f, 0f), new Vector3(45f, 30f, 0.35f), DarkMetalColor);

        Vector3 auxLab = center + new Vector3(135f, 15f, 154f);
        CreatePrimitive(PrimitiveType.Cube, "RearBase_AuxLab", root, auxLab,
            Quaternion.Euler(0f, 10f, 0f), new Vector3(75f, 30f, 42f), FuelWhiteColor);
        CreatePrimitive(PrimitiveType.Cube, "RearBase_AuxLabWindow", root, auxLab + new Vector3(0f, 7.2f, -21.1f),
            Quaternion.Euler(0f, 10f, 0f), new Vector3(51f, 3.6f, 0.25f), GlassColor);

        Vector3 coolingTower = center + new Vector3(230f, 16.5f, 148f);
        CreatePrimitive(PrimitiveType.Cylinder, "RearBase_CoolingTower", root, coolingTower,
            Quaternion.identity, new Vector3(15f, 16.5f, 15f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Cylinder, "RearBase_CoolingTowerTop", root, coolingTower + new Vector3(0f, 17.7f, 0f),
            Quaternion.identity, new Vector3(18f, 1.5f, 18f), PanelColor);

        CreateBeam("RearBase_UtilityPipe_A", root, commandBlock + new Vector3(12f, 4f, 0f), highBay + new Vector3(-18f, 4f, -2f), 0.45f, PipeColor);
        CreateBeam("RearBase_UtilityPipe_B", root, highBay + new Vector3(18f, 4f, 0f), auxLab + new Vector3(-13f, 4f, 0f), 0.45f, PipeColor);
        CreateBeam("RearBase_CoolingLine", root, auxLab + new Vector3(13f, 3.2f, 0f), coolingTower + new Vector3(-5f, 3.2f, 0f), 0.38f, PipeColor);
    }

    private void BuildResearchRoads(Transform root, Vector3 center)
    {
        CreatePrimitive(PrimitiveType.Cube, "ResearchRoad_Backbone", root, center + new Vector3(0f, 0.018f, 92f),
            Quaternion.identity, new Vector3(360f, 0.03f, 6f), RoadColor);
        CreatePrimitive(PrimitiveType.Cube, "ResearchRoad_RearLoop", root, center + new Vector3(10f, 0.018f, 154f),
            Quaternion.identity, new Vector3(430f, 0.03f, 6f), RoadColor);
        CreatePrimitive(PrimitiveType.Cube, "ResearchRoad_TestStand", root, center + new Vector3(-10f, 0.018f, 125f),
            Quaternion.identity, new Vector3(10f, 0.03f, 66f), RoadColor);
    }

    private void BuildAntennaArray(Transform root, Vector3 origin)
    {
        for (int i = 0; i < 3; i++)
        {
            Vector3 mastBase = origin + new Vector3(i * 5.5f, 0f, 0f);
            CreatePrimitive(PrimitiveType.Cylinder, $"ResearchAntenna_Mast_{i + 1}", root, mastBase + new Vector3(0f, 4.4f, 0f),
                Quaternion.identity, new Vector3(0.18f, 4.4f, 0.18f), PipeColor);
            CreatePrimitive(PrimitiveType.Cube, $"ResearchAntenna_Dish_{i + 1}", root, mastBase + new Vector3(0f, 8.6f, 0.45f),
                Quaternion.Euler(25f, 0f, 0f), new Vector3(3.8f, 0.18f, 2.4f), GlassColor);
        }
    }

    private void BuildMissionControl(Transform root, Vector3 center)
    {
        Vector3 basePosition = center + new Vector3(-54f, 2.4f, -28f);
        CreatePrimitive(PrimitiveType.Cube, "MissionControl_MainBlock", root, basePosition,
            Quaternion.Euler(0f, 18f, 0f), new Vector3(28f, 4.8f, 16f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Cube, "MissionControl_ObservationDeck", root, basePosition + new Vector3(0f, 4.7f, 0f),
            Quaternion.Euler(0f, 18f, 0f), new Vector3(20f, 3.2f, 11f), PanelColor);
        CreatePrimitive(PrimitiveType.Cube, "MissionControl_GlassFront", root, basePosition + new Vector3(2.2f, 4.8f, -5.7f),
            Quaternion.Euler(0f, 18f, 0f), new Vector3(15f, 1.6f, 0.15f), GlassColor);
        CreatePrimitive(PrimitiveType.Cylinder, "MissionControl_AntennaMast", root, basePosition + new Vector3(-7f, 9.8f, 4f),
            Quaternion.identity, new Vector3(0.25f, 3.5f, 0.25f), PipeColor);
        CreatePrimitive(PrimitiveType.Sphere, "MissionControl_RadarDome", root, basePosition + new Vector3(-7f, 13.6f, 4f),
            Quaternion.identity, new Vector3(2.2f, 2.2f, 2.2f), GlassColor);
    }

    private void BuildVehicleHangar(Transform root, Vector3 center)
    {
        Vector3 hangarCenter = center + new Vector3(58f, 4.1f, -34f);
        CreatePrimitive(PrimitiveType.Cube, "VehicleHangar_Body", root, hangarCenter,
            Quaternion.Euler(0f, -12f, 0f), new Vector3(36f, 8.2f, 24f), ConcreteColor);
        CreatePrimitive(PrimitiveType.Cube, "VehicleHangar_DarkDoor", root, hangarCenter + new Vector3(-2f, -1.5f, -12.2f),
            Quaternion.Euler(0f, -12f, 0f), new Vector3(18f, 5.0f, 0.25f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cube, "VehicleHangar_Roof", root, hangarCenter + new Vector3(0f, 5.1f, 0f),
            Quaternion.Euler(0f, -12f, 0f), new Vector3(40f, 1.1f, 27f), PanelColor);
        CreatePrimitive(PrimitiveType.Cube, "VehicleHangar_SignLight", root, hangarCenter + new Vector3(10f, 0.8f, -12.4f),
            Quaternion.Euler(0f, -12f, 0f), new Vector3(7f, 0.5f, 0.18f), SafetyYellowColor);
    }

    private void BuildFuelFarm(Transform root, Vector3 center)
    {
        Vector3 fuelCenter = center + new Vector3(-48f, 3.6f, 38f);

        for (int i = 0; i < 3; i++)
        {
            Vector3 tankPosition = fuelCenter + new Vector3(i * 8f, 0f, 0f);
            CreatePrimitive(PrimitiveType.Cylinder, $"FuelTank_{i + 1}", root, tankPosition,
                Quaternion.Euler(0f, 0f, 90f), new Vector3(3.2f, 4.2f, 3.2f), FuelWhiteColor);
            CreatePrimitive(PrimitiveType.Cube, $"FuelTank_Support_{i + 1}_A", root, tankPosition + new Vector3(-2.8f, -2.9f, 0f),
                Quaternion.identity, new Vector3(0.6f, 1.2f, 3.8f), DarkMetalColor);
            CreatePrimitive(PrimitiveType.Cube, $"FuelTank_Support_{i + 1}_B", root, tankPosition + new Vector3(2.8f, -2.9f, 0f),
                Quaternion.identity, new Vector3(0.6f, 1.2f, 3.8f), DarkMetalColor);
        }

        CreateBeam("FuelPipe_MainFeed", root, fuelCenter + new Vector3(10f, -2.3f, -3.2f), center + new Vector3(-10f, 0.25f, 18f), 0.42f, PipeColor);
        CreateBeam("FuelPipe_ServiceBranch", root, fuelCenter + new Vector3(2f, -2.1f, -3.8f), center + new Vector3(-28f, 0.25f, 7f), 0.32f, PipeColor);
    }

    private void BuildSolarArray(Transform root, Vector3 center)
    {
        Vector3 start = center + new Vector3(44f, 0.9f, 38f);

        for (int i = 0; i < 4; i++)
        {
            Vector3 panelPosition = start + new Vector3(i * 8f, 0f, 0f);
            CreatePrimitive(PrimitiveType.Cube, $"SolarPanel_{i + 1}", root, panelPosition,
                Quaternion.Euler(18f, -20f, 0f), new Vector3(6.8f, 0.22f, 3.4f), SolarColor);
            CreatePrimitive(PrimitiveType.Cylinder, $"SolarPanel_Post_{i + 1}", root, panelPosition + new Vector3(0f, -0.65f, 0f),
                Quaternion.identity, new Vector3(0.18f, 0.7f, 0.18f), PipeColor);
        }
    }

    private void BuildServiceVehicles(Transform root, Vector3 center)
    {
        BuildTruck(root, center + new Vector3(20f, 0.8f, -48f), Quaternion.Euler(0f, 8f, 0f), "ServiceTruck_A", SafetyYellowColor);
        BuildTruck(root, center + new Vector3(32f, 0.8f, -50f), Quaternion.Euler(0f, 8f, 0f), "ServiceTruck_B", ConcreteColor);
        BuildContainerStack(root, center + new Vector3(-66f, 1.1f, 12f), Quaternion.Euler(0f, 24f, 0f));
    }

    private void BuildTruck(Transform root, Vector3 position, Quaternion rotation, string objectName, Color bodyColor)
    {
        CreatePrimitive(PrimitiveType.Cube, $"{objectName}_Body", root, position,
            rotation, new Vector3(6.2f, 1.4f, 2.6f), bodyColor);
        CreatePrimitive(PrimitiveType.Cube, $"{objectName}_Cab", root, position + rotation * new Vector3(2.1f, 1.0f, 0f),
            rotation, new Vector3(2.0f, 1.6f, 2.5f), PanelColor);
        CreatePrimitive(PrimitiveType.Cylinder, $"{objectName}_Wheel_FL", root, position + rotation * new Vector3(2.2f, -0.75f, -1.35f),
            rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.55f, 0.32f, 0.55f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cylinder, $"{objectName}_Wheel_FR", root, position + rotation * new Vector3(2.2f, -0.75f, 1.35f),
            rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.55f, 0.32f, 0.55f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cylinder, $"{objectName}_Wheel_RL", root, position + rotation * new Vector3(-2.2f, -0.75f, -1.35f),
            rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.55f, 0.32f, 0.55f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cylinder, $"{objectName}_Wheel_RR", root, position + rotation * new Vector3(-2.2f, -0.75f, 1.35f),
            rotation * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.55f, 0.32f, 0.55f), DarkMetalColor);
    }

    private void BuildContainerStack(Transform root, Vector3 position, Quaternion rotation)
    {
        CreatePrimitive(PrimitiveType.Cube, "CargoContainer_Lower", root, position,
            rotation, new Vector3(10f, 2.2f, 3.2f), PanelColor);
        CreatePrimitive(PrimitiveType.Cube, "CargoContainer_Upper", root, position + new Vector3(0f, 2.35f, 0f),
            rotation, new Vector3(9.4f, 2.0f, 3.0f), SafetyYellowColor);
        CreatePrimitive(PrimitiveType.Cube, "CargoContainer_Side", root, position + new Vector3(6f, 0.2f, 4f),
            rotation * Quaternion.Euler(0f, 90f, 0f), new Vector3(8f, 2.1f, 3.0f), ConcreteColor);
    }

    private void BuildCableTrays(Transform root, Vector3 center)
    {
        CreateBeam("CableTray_ToMissionControl", root, center + new Vector3(-17f, 0.42f, -8f), center + new Vector3(-44f, 0.42f, -24f), 0.28f, DarkMetalColor);
        CreateBeam("CableTray_ToHangar", root, center + new Vector3(18f, 0.42f, -8f), center + new Vector3(42f, 0.42f, -28f), 0.28f, DarkMetalColor);
        CreateBeam("CableTray_ToSolar", root, center + new Vector3(17f, 0.35f, 11f), center + new Vector3(44f, 0.35f, 35f), 0.22f, PipeColor);
    }

    private void BuildLightTowers(Transform root, Vector3 center)
    {
        BuildLightTower(root, center + new Vector3(-42f, 0f, -45f), "LightTower_SW");
        BuildLightTower(root, center + new Vector3(42f, 0f, -45f), "LightTower_SE");
        BuildLightTower(root, center + new Vector3(-42f, 0f, 44f), "LightTower_NW");
        BuildLightTower(root, center + new Vector3(42f, 0f, 44f), "LightTower_NE");
    }

    private void BuildLightTower(Transform root, Vector3 basePosition, string objectName)
    {
        CreatePrimitive(PrimitiveType.Cylinder, $"{objectName}_Mast", root, basePosition + new Vector3(0f, 5f, 0f),
            Quaternion.identity, new Vector3(0.35f, 5f, 0.35f), DarkMetalColor);
        CreatePrimitive(PrimitiveType.Cube, $"{objectName}_LampBar", root, basePosition + new Vector3(0f, 10.2f, 0f),
            Quaternion.identity, new Vector3(3.6f, 0.35f, 0.35f), SafetyYellowColor);

        GameObject lightObject = new GameObject($"{objectName}_SpotLight");
        lightObject.transform.SetParent(root);
        lightObject.transform.position = basePosition + new Vector3(0f, 9.6f, 0f);
        lightObject.transform.rotation = Quaternion.Euler(62f, 0f, 0f);

        Light spotLight = lightObject.AddComponent<Light>();
        spotLight.type = LightType.Spot;
        spotLight.range = 45f;
        spotLight.spotAngle = 42f;
        spotLight.intensity = 1.8f;
        spotLight.color = new Color(1f, 0.86f, 0.58f, 1f);
    }

    private void BuildPerimeterFence(Transform root, Vector3 center)
    {
        Vector3 backLeft = center + new Vector3(-76f, 0.65f, 57f);
        Vector3 backRight = center + new Vector3(76f, 0.65f, 57f);
        Vector3 frontLeft = center + new Vector3(-76f, 0.65f, -58f);
        Vector3 frontRight = center + new Vector3(76f, 0.65f, -58f);

        BuildFenceSegment(root, backLeft, backRight, "Fence_Back");
        BuildFenceSegment(root, frontLeft, center + new Vector3(-18f, 0.65f, -58f), "Fence_FrontLeft");
        BuildFenceSegment(root, center + new Vector3(18f, 0.65f, -58f), frontRight, "Fence_FrontRight");
        BuildFenceSegment(root, frontLeft, backLeft, "Fence_Left");
        BuildFenceSegment(root, frontRight, backRight, "Fence_Right");
    }

    private void BuildFenceSegment(Transform root, Vector3 start, Vector3 end, string objectName)
    {
        CreateBeam($"{objectName}_RailTop", root, start + Vector3.up * 1.2f, end + Vector3.up * 1.2f, 0.18f, PipeColor);
        CreateBeam($"{objectName}_RailMid", root, start + Vector3.up * 0.45f, end + Vector3.up * 0.45f, 0.14f, PipeColor);

        float distance = Vector3.Distance(start, end);
        int postCount = Mathf.Max(2, Mathf.CeilToInt(distance / 8f));
        for (int i = 0; i <= postCount; i++)
        {
            float t = i / (float)postCount;
            Vector3 postPosition = Vector3.Lerp(start, end, t);
            CreatePrimitive(PrimitiveType.Cylinder, $"{objectName}_Post_{i:00}", root, postPosition + Vector3.up * 0.65f,
                Quaternion.identity, new Vector3(0.14f, 0.65f, 0.14f), PipeColor);
        }
    }

    private void BuildRoadMarkings(Transform root, Vector3 center)
    {
        CreatePrimitive(PrimitiveType.Cube, "ServiceRoad_CrossPad", root, center + new Vector3(0f, 0.015f, -43f),
            Quaternion.identity, new Vector3(104f, 0.03f, 7f), RoadColor);
        CreatePrimitive(PrimitiveType.Cube, "ServiceRoad_ToControl", root, center + new Vector3(-42f, 0.018f, -28f),
            Quaternion.Euler(0f, 20f, 0f), new Vector3(38f, 0.03f, 5f), RoadColor);
        CreatePrimitive(PrimitiveType.Cube, "ServiceRoad_ToFuelFarm", root, center + new Vector3(-28f, 0.02f, 28f),
            Quaternion.Euler(0f, -28f, 0f), new Vector3(44f, 0.03f, 4f), RoadColor);
        CreatePrimitive(PrimitiveType.Cube, "LaunchPad_SafetyStripe_A", root, center + new Vector3(-20f, 0.05f, -12f),
            Quaternion.Euler(0f, 35f, 0f), new Vector3(12f, 0.05f, 0.45f), SafetyYellowColor);
        CreatePrimitive(PrimitiveType.Cube, "LaunchPad_SafetyStripe_B", root, center + new Vector3(20f, 0.05f, -12f),
            Quaternion.Euler(0f, -35f, 0f), new Vector3(12f, 0.05f, 0.45f), SafetyYellowColor);
    }

    private GameObject CreatePrimitive(PrimitiveType primitiveType, string objectName, Transform parent, Vector3 position,
        Quaternion rotation, Vector3 scale, Color color)
    {
        GameObject instance = GameObject.CreatePrimitive(primitiveType);
        instance.name = objectName;
        instance.transform.SetParent(parent);
        instance.transform.position = position;
        instance.transform.rotation = rotation;
        instance.transform.localScale = scale;
        RemoveCollider(instance);
        ApplyMaterial(instance, color);
        return instance;
    }

    private void CreateMarker(Transform parent, string objectName)
    {
        GameObject marker = new GameObject(objectName);
        marker.transform.SetParent(parent);
        marker.transform.localPosition = Vector3.zero;
        marker.transform.localRotation = Quaternion.identity;
        marker.transform.localScale = Vector3.one;
    }

    private void CreateBeam(string objectName, Transform parent, Vector3 start, Vector3 end, float thickness, Color color)
    {
        Vector3 direction = end - start;
        float length = direction.magnitude;
        if (length <= 0.001f)
            return;

        CreatePrimitive(PrimitiveType.Cube, objectName, parent, (start + end) * 0.5f,
            Quaternion.LookRotation(direction.normalized, Vector3.up), new Vector3(thickness, thickness, length), color);
    }

    private void ApplyMaterial(GameObject target, Color color)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer == null)
            return;

        renderer.sharedMaterial = GetSharedMaterial(color);
    }

    private Material GetSharedMaterial(Color color)
    {
        if (SharedMaterials.TryGetValue(color, out Material existingMaterial) && existingMaterial != null)
            return existingMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        Material material = new Material(shader);
        material.name = $"LaunchSite_{ColorUtility.ToHtmlStringRGB(color)}";
        material.hideFlags = HideFlags.None;

        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.15f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.45f);

        SharedMaterials[color] = material;
        return material;
    }

    private void RemoveCollider(GameObject target)
    {
        Collider collider = target.GetComponent<Collider>();
        if (collider == null)
            return;

        if (Application.isPlaying)
        {
            Destroy(collider);
        }
        else
        {
            DestroyImmediate(collider);
        }
    }

    private void ClearChildren(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform child = root.GetChild(i);
            if (Application.isPlaying)
            {
                Destroy(child.gameObject);
            }
            else
            {
                DestroyImmediate(child.gameObject);
            }
        }
    }
}
