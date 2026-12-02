#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using Unity.XR.CoreUtils;
using ARLab3D;

public static class ARLabOneClickSetup
{
    [MenuItem("AR Lab 3D/Собрать готовую AR-сцену, UI и 4 модели (1 клик)")]
    public static void BuildCompleteProject()
    {
        EnsureFolders();

        Material titanium = CreateMat("Mat_Titanium", new Color(0.82f, 0.86f, 0.92f), 0.92f, 0.80f);
        Material carbon = CreateMat("Mat_Carbon", new Color(0.18f, 0.22f, 0.28f), 0.65f, 0.65f);
        Material copper = CreateMat("Mat_Copper", new Color(0.85f, 0.47f, 0.05f), 0.92f, 0.82f);
        Material plasma = CreateMat("Mat_Plasma", new Color(0.98f, 0.45f, 0.08f), 0.2f, 0.5f, new Color(0.95f, 0.35f, 0.02f));
        Material myocardium = CreateMat("Mat_Myocardium", new Color(0.58f, 0.10f, 0.14f), 0.08f, 0.82f);
        Material artery = CreateMat("Mat_Artery", new Color(0.82f, 0.14f, 0.16f), 0.08f, 0.85f);
        Material vein = CreateMat("Mat_Vein", new Color(0.16f, 0.30f, 0.58f), 0.10f, 0.80f);
        Material cyanOrb = CreateMat("Mat_Cyan", new Color(0.22f, 0.74f, 0.97f), 0.45f, 0.88f, new Color(0.05f, 0.35f, 0.55f));
        Material purpleOrb = CreateMat("Mat_Purple", new Color(0.66f, 0.33f, 0.97f), 0.45f, 0.88f, new Color(0.30f, 0.10f, 0.55f));

        // 1. Создаем 4 детализированных 3D-префаба
        GameObject enginePrefab = BuildEnginePrefab(titanium, carbon, copper, plasma);
        GameObject heartPrefab = BuildHeartPrefab(myocardium, artery, vein);
        GameObject moleculePrefab = BuildMoleculePrefab(artery, cyanOrb, titanium, copper);
        GameObject atomPrefab = BuildAtomPrefab(artery, copper, cyanOrb, purpleOrb);

        // 2. Создаем новую AR-сцену
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Свет
        GameObject lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.6f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

        // AR Session
        GameObject arSessionGo = new GameObject("AR Session");
        arSessionGo.AddComponent<ARSession>();
        arSessionGo.AddComponent<ARInputManager>();

        // XR Origin + AR Camera
        GameObject xrOriginGo = new GameObject("XR Origin");
        var xrOrigin = xrOriginGo.AddComponent<XROrigin>();
        var planeMgr = xrOriginGo.AddComponent<ARPlaneManager>();
        var raycastMgr = xrOriginGo.AddComponent<ARRaycastManager>();
        xrOriginGo.AddComponent<ARAnchorManager>();

        GameObject camOffset = new GameObject("Camera Offset");
        camOffset.transform.SetParent(xrOriginGo.transform, false);
        xrOrigin.CameraFloorOffsetObject = camOffset;

        GameObject arCamGo = new GameObject("Main Camera");
        arCamGo.tag = "MainCamera";
        arCamGo.transform.SetParent(camOffset.transform, false);
        var cam = arCamGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.04f, 0.09f, 1f);
        arCamGo.AddComponent<AudioListener>();
        arCamGo.AddComponent<ARCameraManager>();
        arCamGo.AddComponent<ARCameraBackground>();
        xrOrigin.Camera = cam;

        // Core Managers
        var placement = xrOriginGo.AddComponent<ARDeskPlacementManager>();
        placement.raycastManager = raycastMgr;
        placement.planeManager = planeMgr;
        placement.modelPrefabs = new[] { enginePrefab, heartPrefab, moleculePrefab, atomPrefab };

        var cutaway = xrOriginGo.AddComponent<LaserCutawayController>();
        cutaway.placementManager = placement;

        var audioLab = xrOriginGo.AddComponent<ProceduralAudioLab>();

        // 3. Строим мобильный HUD Canvas
        BuildMobileUICanvas(placement, cutaway, audioLab);

        // Сохраняем сцену и добавляем в Build Settings
        string scenePath = "Assets/Scenes/ARLabMain.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("AR Lab 3D Готово!",
            "Сцена ARLabMain, мобильный интерфейс и все 4 3D-префаба созданы автоматически!\n\nНажмите Play для проверки в редакторе или File → Build Profiles для сборки на Android / iOS.",
            "Отлично!");
    }

    private static void EnsureFolders()
    {
        string[] folders = { "Assets/Materials", "Assets/Prefabs", "Assets/Scenes", "Assets/Models" };
        foreach (var f in folders)
        {
            if (!AssetDatabase.IsValidFolder(f))
            {
                string parent = System.IO.Path.GetDirectoryName(f).Replace("\\", "/");
                string name = System.IO.Path.GetFileName(f);
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }

    private static Material CreateMat(string name, Color col, float metallic, float smooth, Color? emission = null)
    {
        Shader sh = Shader.Find("ARLab3D/URP_LaserCutaway")
                    ?? Shader.Find("Universal Render Pipeline/Lit")
                    ?? Shader.Find("Standard");
        Material m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        else m.color = col;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emission.HasValue && m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission.Value);
        string path = $"Assets/Materials/{name}.mat";
        AssetDatabase.CreateAsset(m, path);
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    private static GameObject SaveAsPrefab(GameObject root, string name)
    {
        string path = $"Assets/Prefabs/{name}.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject AddPrim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 rot, Vector3 scale, Material mat, string name)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = rot;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    private static GameObject BuildEnginePrefab(Material ti, Material carbon, Material copper, Material plasma)
    {
        GameObject root = new GameObject("AR_TurbofanEngine");
        var ctrl = root.AddComponent<ModelExplodeAndEffects>();
        ctrl.moduleType = EducationalModuleType.Engine;

        // Fan & Nacelle
        GameObject fanGrp = new GameObject("01_FanAndCompressor");
        fanGrp.transform.SetParent(root.transform, false);
        fanGrp.transform.localPosition = new Vector3(-0.75f, 0f, 0f);
        AddPrim(PrimitiveType.Cylinder, fanGrp.transform, Vector3.zero, new Vector3(0, 0, 90), new Vector3(1.1f, 0.45f, 1.1f), carbon, "Nacelle");

        GameObject blades = new GameObject("FanBlades");
        blades.transform.SetParent(fanGrp.transform, false);
        for (int i = 0; i < 18; i++)
        {
            float a = i * (360f / 18f);
            AddPrim(PrimitiveType.Cube, blades.transform, new Vector3(-0.2f, Mathf.Cos(a * Mathf.Deg2Rad) * 0.35f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.35f),
                new Vector3(a, 24f, 0f), new Vector3(0.03f, 0.42f, 0.11f), ti, $"Blade_{i}");
        }
        ctrl.spinningRotors.Add(blades.transform);

        // Combustor & Fuel Manifold
        GameObject combGrp = new GameObject("02_CombustorCore");
        combGrp.transform.SetParent(root.transform, false);
        AddPrim(PrimitiveType.Cylinder, combGrp.transform, Vector3.zero, new Vector3(0, 0, 90), new Vector3(0.55f, 0.55f, 0.55f), plasma, "FlameTube");
        AddPrim(PrimitiveType.Cylinder, combGrp.transform, Vector3.zero, new Vector3(0, 0, 90), new Vector3(0.18f, 1.1f, 0.18f), ti, "MainShaft");
        for (int i = 0; i < 10; i++)
        {
            float a = i * 36f * Mathf.Deg2Rad;
            AddPrim(PrimitiveType.Cylinder, combGrp.transform, new Vector3(0f, Mathf.Cos(a) * 0.42f, Mathf.Sin(a) * 0.42f),
                new Vector3(0, 0, 90), new Vector3(0.04f, 0.45f, 0.04f), copper, $"FuelPipe_{i}");
        }

        // Turbine & Nozzle Petals
        GameObject turbGrp = new GameObject("03_TurbineNozzle");
        turbGrp.transform.SetParent(root.transform, false);
        turbGrp.transform.localPosition = new Vector3(0.75f, 0f, 0f);
        AddPrim(PrimitiveType.Cylinder, turbGrp.transform, new Vector3(-0.15f, 0, 0), new Vector3(0, 0, 90), new Vector3(0.75f, 0.32f, 0.75f), carbon, "NozzleCone");
        for (int i = 0; i < 16; i++)
        {
            float a = i * (360f / 16f);
            AddPrim(PrimitiveType.Cube, turbGrp.transform, new Vector3(0.28f, Mathf.Cos(a * Mathf.Deg2Rad) * 0.34f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.34f),
                new Vector3(a, 0f, -15f), new Vector3(0.32f, 0.03f, 0.12f), i % 2 == 0 ? ti : carbon, $"Petal_{i}");
        }

        return SaveAsPrefab(root, "AR_TurbofanEngine");
    }

    private static GameObject BuildHeartPrefab(Material myo, Material art, Material vein)
    {
        GameObject root = new GameObject("AR_HumanHeart");
        var ctrl = root.AddComponent<ModelExplodeAndEffects>();
        ctrl.moduleType = EducationalModuleType.Heart;

        GameObject vent = new GameObject("01_Ventricles");
        vent.transform.SetParent(root.transform, false);
        AddPrim(PrimitiveType.Sphere, vent.transform, new Vector3(0.14f, -0.15f, 0f), new Vector3(0, 0, 14), new Vector3(0.72f, 1.05f, 0.68f), myo, "LeftVentricle");
        AddPrim(PrimitiveType.Sphere, vent.transform, new Vector3(-0.18f, -0.10f, 0.12f), new Vector3(0, 0, -12), new Vector3(0.62f, 0.88f, 0.60f), myo, "RightVentricle");

        GameObject aorta = new GameObject("02_AorticArch");
        aorta.transform.SetParent(root.transform, false);
        aorta.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        AddPrim(PrimitiveType.Cylinder, aorta.transform, new Vector3(0.02f, 0.12f, 0f), new Vector3(0, 0, -10), new Vector3(0.22f, 0.35f, 0.22f), art, "AscendingAorta");
        AddPrim(PrimitiveType.Cylinder, aorta.transform, new Vector3(-0.14f, 0.42f, 0f), new Vector3(0, 0, 12), new Vector3(0.09f, 0.22f, 0.09f), art, "Brachiocephalic");
        AddPrim(PrimitiveType.Cylinder, aorta.transform, new Vector3(0.04f, 0.45f, 0f), Vector3.zero, new Vector3(0.08f, 0.22f, 0.08f), art, "LeftCarotid");

        GameObject atria = new GameObject("03_AtriaAndVessels");
        atria.transform.SetParent(root.transform, false);
        AddPrim(PrimitiveType.Sphere, atria.transform, new Vector3(-0.34f, 0.25f, 0.02f), Vector3.zero, new Vector3(0.45f, 0.48f, 0.42f), vein, "RightAtrium");
        AddPrim(PrimitiveType.Cylinder, atria.transform, new Vector3(-0.38f, 0.62f, -0.04f), Vector3.zero, new Vector3(0.18f, 0.38f, 0.18f), vein, "SuperiorVenaCava");
        AddPrim(PrimitiveType.Cylinder, atria.transform, new Vector3(-0.04f, 0.42f, 0.20f), new Vector3(0, 0, 26), new Vector3(0.17f, 0.36f, 0.17f), vein, "PulmonaryTrunk");

        return SaveAsPrefab(root, "AR_HumanHeart");
    }

    private static GameObject BuildMoleculePrefab(Material oxy, Material hyd, Material ti, Material copper)
    {
        GameObject root = new GameObject("AR_MoleculeH2O");
        var ctrl = root.AddComponent<ModelExplodeAndEffects>();
        ctrl.moduleType = EducationalModuleType.Molecule;

        GameObject oGrp = new GameObject("01_OxygenCore");
        oGrp.transform.SetParent(root.transform, false);
        oGrp.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        AddPrim(PrimitiveType.Sphere, oGrp.transform, Vector3.zero, Vector3.zero, Vector3.one * 0.68f, oxy, "OxygenAtom");

        GameObject hGrp = new GameObject("02_HydrogenPair");
        hGrp.transform.SetParent(root.transform, false);
        AddPrim(PrimitiveType.Sphere, hGrp.transform, new Vector3(-0.68f, -0.35f, 0f), Vector3.zero, Vector3.one * 0.42f, hyd, "Hydrogen_1");
        AddPrim(PrimitiveType.Sphere, hGrp.transform, new Vector3(0.68f, -0.35f, 0f), Vector3.zero, Vector3.one * 0.42f, hyd, "Hydrogen_2");

        GameObject bGrp = new GameObject("03_CovalentBonds");
        bGrp.transform.SetParent(root.transform, false);
        AddPrim(PrimitiveType.Cylinder, bGrp.transform, new Vector3(-0.34f, -0.08f, 0f), new Vector3(0, 0, -52f), new Vector3(0.09f, 0.42f, 0.09f), ti, "Bond_1");
        AddPrim(PrimitiveType.Cylinder, bGrp.transform, new Vector3(0.34f, -0.08f, 0f), new Vector3(0, 0, 52f), new Vector3(0.09f, 0.42f, 0.09f), ti, "Bond_2");
        AddPrim(PrimitiveType.Cylinder, bGrp.transform, new Vector3(-0.34f, -0.08f, 0f), new Vector3(0, 0, -52f), new Vector3(0.14f, 0.14f, 0.14f), copper, "Sleeve_1");
        AddPrim(PrimitiveType.Cylinder, bGrp.transform, new Vector3(0.34f, -0.08f, 0f), new Vector3(0, 0, 52f), new Vector3(0.14f, 0.14f, 0.14f), copper, "Sleeve_2");

        return SaveAsPrefab(root, "AR_MoleculeH2O");
    }

    private static GameObject BuildAtomPrefab(Material pMat, Material nMat, Material cyan, Material purple)
    {
        GameObject root = new GameObject("AR_QuantumAtom");
        var ctrl = root.AddComponent<ModelExplodeAndEffects>();
        ctrl.moduleType = EducationalModuleType.Atom;

        GameObject nucGrp = new GameObject("01_Nucleus");
        nucGrp.transform.SetParent(root.transform, false);
        for (int i = 0; i < 16; i++)
        {
            float phi = Mathf.Acos(1f - 2f * (i + 0.5f) / 16f);
            float theta = Mathf.PI * (1f + Mathf.Sqrt(5f)) * i;
            Vector3 p = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Sin(phi) * Mathf.Sin(theta), Mathf.Cos(phi)) * 0.16f;
            AddPrim(PrimitiveType.Sphere, nucGrp.transform, p, Vector3.zero, Vector3.one * 0.15f, i % 2 == 0 ? pMat : nMat, $"Nucleon_{i}");
        }

        GameObject orb1 = new GameObject("02_InnerShell");
        orb1.transform.SetParent(root.transform, false);
        orb1.transform.localEulerAngles = new Vector3(45f, 0f, 20f);
        AddPrim(PrimitiveType.Sphere, orb1.transform, new Vector3(0.68f, 0f, 0f), Vector3.zero, Vector3.one * 0.12f, cyan, "Electron_1");
        AddPrim(PrimitiveType.Sphere, orb1.transform, new Vector3(-0.68f, 0f, 0f), Vector3.zero, Vector3.one * 0.12f, cyan, "Electron_2");
        ctrl.spinningRotors.Add(orb1.transform);

        GameObject orb2 = new GameObject("03_ValenceShell");
        orb2.transform.SetParent(root.transform, false);
        orb2.transform.localEulerAngles = new Vector3(-40f, 35f, 0f);
        AddPrim(PrimitiveType.Sphere, orb2.transform, new Vector3(0f, 0.95f, 0f), Vector3.zero, Vector3.one * 0.14f, purple, "ValenceElectron_1");
        AddPrim(PrimitiveType.Sphere, orb2.transform, new Vector3(0f, -0.95f, 0f), Vector3.zero, Vector3.one * 0.14f, purple, "ValenceElectron_2");
        ctrl.spinningRotors.Add(orb2.transform);

        return SaveAsPrefab(root, "AR_QuantumAtom");
    }

    private static void BuildMobileUICanvas(ARDeskPlacementManager placement, LaserCutawayController cutaway, ProceduralAudioLab audioLab)
    {
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();

        GameObject canvasGo = new GameObject("ARLab_HUD_Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var uiCtrl = canvasGo.AddComponent<ARLabUIController>();
        uiCtrl.placementManager = placement;
        uiCtrl.cutawayController = cutaway;
        uiCtrl.audioLab = audioLab;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Top Bar: 4 Module Tabs
        GameObject topBar = CreatePanel(canvasGo.transform, "TopTabsBar", new Vector2(0.04f, 0.91f), new Vector2(0.96f, 0.965f), new Color(0.05f, 0.08f, 0.16f, 0.78f));
        var topLayout = topBar.AddComponent<HorizontalLayoutGroup>();
        topLayout.spacing = 10;
        topLayout.padding = new RectOffset(12, 12, 10, 10);
        topLayout.childForceExpandWidth = true;
        topLayout.childForceExpandHeight = true;

        string[] tabs = { "Двигатель", "Сердце", "H2O", "Атом" };
        for (int i = 0; i < tabs.Length; i++)
        {
            int idx = i;
            Button b = CreateButton(topBar.transform, tabs[i], font, new Color(0.14f, 0.52f, 0.88f, 0.9f));
            UnityEditor.Events.UnityEventTools.AddIntPersistentListener(b.onClick, uiCtrl.SelectModule, idx);
        }

        // Status Banner
        GameObject statusGo = CreatePanel(canvasGo.transform, "StatusBanner", new Vector2(0.08f, 0.855f), new Vector2(0.92f, 0.90f), new Color(0.05f, 0.08f, 0.16f, 0.65f));
        uiCtrl.statusText = CreateText(statusGo.transform, "Наведите камеру на парту и коснитесь экрана", font, 28, Color.white);

        // Bottom Control Dock
        GameObject bottomDock = CreatePanel(canvasGo.transform, "BottomControlDock", new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.21f), new Color(0.05f, 0.08f, 0.16f, 0.82f));
        var vLayout = bottomDock.AddComponent<VerticalLayoutGroup>();
        vLayout.spacing = 12;
        vLayout.padding = new RectOffset(20, 20, 16, 16);
        vLayout.childForceExpandWidth = true;
        vLayout.childForceExpandHeight = true;

        // Slice Slider Row
        GameObject sliceRow = CreatePanel(bottomDock.transform, "SliceRow", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        var srLayout = sliceRow.AddComponent<HorizontalLayoutGroup>();
        srLayout.spacing = 12; srLayout.childForceExpandHeight = true;
        CreateText(sliceRow.transform, "Срез", font, 28, new Color(0.98f, 0.45f, 0.52f), 140);
        uiCtrl.sliceSlider = CreateSlider(sliceRow.transform, -0.45f, 0.45f, 0.05f);
        uiCtrl.sliceRow = sliceRow;

        // Explode Slider Row
        GameObject explodeRow = CreatePanel(bottomDock.transform, "ExplodeRow", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        var erLayout = explodeRow.AddComponent<HorizontalLayoutGroup>();
        erLayout.spacing = 12; erLayout.childForceExpandHeight = true;
        CreateText(explodeRow.transform, "Разбор", font, 28, new Color(0.49f, 0.82f, 0.99f), 140);
        uiCtrl.explodeSlider = CreateSlider(explodeRow.transform, 0f, 1f, 0f);

        // Action Buttons Row
        GameObject btnRow = CreatePanel(bottomDock.transform, "ActionsRow", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        var brLayout = btnRow.AddComponent<HorizontalLayoutGroup>();
        brLayout.spacing = 8; brLayout.childForceExpandWidth = true; brLayout.childForceExpandHeight = true;

        UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton(btnRow.transform, "Срез", font, new Color(0.75f, 0.2f, 0.3f, 0.9f)).onClick, uiCtrl.OnToggleSlice);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton(btnRow.transform, "Рентген", font, new Color(0.12f, 0.45f, 0.58f, 0.9f)).onClick, uiCtrl.OnToggleXRay);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton(btnRow.transform, "Демо", font, new Color(0.42f, 0.22f, 0.68f, 0.9f)).onClick, uiCtrl.OnToggleDemo);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton(btnRow.transform, "Форсаж", font, new Color(0.85f, 0.52f, 0.08f, 0.9f)).onClick, uiCtrl.OnToggleBoost);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton(btnRow.transform, "Парта", font, new Color(0.12f, 0.58f, 0.42f, 0.9f)).onClick, uiCtrl.OnRepositionOnDesk);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton(btnRow.transform, "Звук", font, new Color(0.24f, 0.30f, 0.42f, 0.9f)).onClick, uiCtrl.OnToggleAudio);
        UnityEditor.Events.UnityEventTools.AddPersistentListener(CreateButton(btnRow.transform, "Сброс", font, new Color(0.24f, 0.30f, 0.42f, 0.9f)).onClick, uiCtrl.OnResetAll);
    }

    private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color col)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.color = col;
        return go;
    }

    private static Text CreateText(Transform parent, string txt, Font font, int size, Color col, float prefWidth = -1)
    {
        GameObject go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.text = txt; t.font = font; t.fontSize = size; t.color = col;
        t.alignment = TextAnchor.MiddleCenter;
        if (prefWidth > 0)
        {
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = prefWidth; le.flexibleWidth = 0;
        }
        return t;
    }

    private static Button CreateButton(Transform parent, string label, Font font, Color bg)
    {
        GameObject go = new GameObject("Btn_" + label);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = bg;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var txt = CreateText(go.transform, label, font, 26, Color.white);
        var trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        return btn;
    }

    private static Slider CreateSlider(Transform parent, float min, float max, float val)
    {
        GameObject go = new GameObject("Slider");
        go.transform.SetParent(parent, false);
        var le = go.AddComponent<LayoutElement>();
        le.flexibleWidth = 1;
        var slider = go.AddComponent<Slider>();
        slider.minValue = min; slider.maxValue = max; slider.value = val;

        GameObject bg = CreatePanel(go.transform, "Background", new Vector2(0, 0.42f), new Vector2(1, 0.58f), new Color(0.22f, 0.28f, 0.38f, 1f));
        GameObject handleArea = CreatePanel(go.transform, "HandleSlideArea", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        GameObject handle = new GameObject("Handle");
        handle.transform.SetParent(handleArea.transform, false);
        var hrt = handle.AddComponent<RectTransform>();
        hrt.sizeDelta = new Vector2(44, 44);
        var himg = handle.AddComponent<Image>();
        himg.color = new Color(0.22f, 0.74f, 0.97f, 1f);
        slider.handleRect = hrt;
        slider.targetGraphic = himg;
        return slider;
    }
}
#endif
