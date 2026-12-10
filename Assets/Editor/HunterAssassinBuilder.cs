using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class HunterAssassinBuilder
{
    private const string ScenePath = "Assets/Scenes/HunterAssassin_Main.unity";
    private const string ManifestPath = "Assets/Editor/HunterAssassinGeneratedAssets.txt";
    private static string ManifestFileSystemPath => Path.Combine(Application.dataPath, "Editor", "HunterAssassinGeneratedAssets.txt");
    private const string OwnershipToken = "HUNTER_ASSASSIN_GENERATED_ASSETS_V1";
    private const string MaterialFolder = "Assets/Materials/HunterAssassin";
    private const string PrefabFolder = "Assets/Prefabs/HunterAssassin";
    private const string NavigationFolder = "Assets/Navigation/HunterAssassin";
    private const float ArenaHalfSize = 12f;

    private static readonly string[] OwnedAssetPaths =
    {
        ScenePath,
        MaterialFolder + "/Floor.mat",
        MaterialFolder + "/Cover.mat",
        MaterialFolder + "/Player.mat",
        MaterialFolder + "/PlayerAccent.mat",
        MaterialFolder + "/Guard.mat",
        MaterialFolder + "/GuardAccent.mat",
        MaterialFolder + "/Gem.mat",
        MaterialFolder + "/Vision.mat",
        MaterialFolder + "/ExtractionLocked.mat",
        MaterialFolder + "/ExtractionActive.mat",
        MaterialFolder + "/Laser.mat",
        MaterialFolder + "/UiAccent.mat",
        MaterialFolder + "/Particle.mat",
        PrefabFolder + "/Player.prefab",
        PrefabFolder + "/Guard.prefab",
        PrefabFolder + "/Gem.prefab",
        PrefabFolder + "/EliminationEffect.prefab",
        PrefabFolder + "/CollectionEffect.prefab",
        PrefabFolder + "/DamageEffect.prefab",
        PrefabFolder + "/TargetRing.prefab",
        PrefabFolder + "/TargetRingMesh.asset",
        NavigationFolder + "/HunterAssassin_NavMesh.asset"
    };

    [MenuItem("IdeaLab/Build Hunter Assassin Scene")]
    public static void BuildScene()
    {
        try
        {
            EnsureProjectFolders();
            PrepareOwnedOutputs();
            WriteOwnershipManifest();
            BuildPlayableScene();
            UpdateBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ValidateGeneratedScene();
            Debug.Log("Hunter Assassin scene generated successfully at " + ScenePath);
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("Hunter Assassin Builder", "Scene created. Open HunterAssassin_Main and press Play.", "OK");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("Hunter Assassin Builder", "Build failed. See the Console for details.\n\n" + exception.Message, "OK");
            else
                throw;
        }
    }

    [MenuItem("IdeaLab/Validate Hunter Assassin Scene")]
    public static void ValidateGeneratedScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            throw new InvalidOperationException("Generated scene is missing: " + ScenePath);
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject[] roots = scene.GetRootGameObjects();
        GameManager manager = FindInScene<GameManager>(roots);
        PlayerAssassin player = FindInScene<PlayerAssassin>(roots);
        EnemyGuard[] guards = FindAllInScene<EnemyGuard>(roots);
        ExtractionZone extraction = FindInScene<ExtractionZone>(roots);
        HunterAssassinNavMesh navHost = FindInScene<HunterAssassinNavMesh>(roots);
        if (manager == null || player == null || extraction == null || navHost == null || navHost.Data == null)
            throw new InvalidOperationException("One or more required scene components or NavMesh data references are missing.");
        if (guards.Length != 5) throw new InvalidOperationException("Expected five guards, found " + guards.Length + ".");

        SerializedObject managerData = new SerializedObject(manager);
        string[] requiredManagerRefs = { "enemyCountText", "gemCountText", "healthText", "scoreText", "objectiveText", "mainMenuPanel", "victoryPanel", "gameOverPanel", "extractionVisual" };
        foreach (string propertyName in requiredManagerRefs)
        {
            SerializedProperty property = managerData.FindProperty(propertyName);
            if (property == null || property.objectReferenceValue == null)
                throw new InvalidOperationException("GameManager reference is missing: " + propertyName);
        }
        foreach (EnemyGuard guard in guards)
        {
            SerializedProperty patrol = new SerializedObject(guard).FindProperty("patrolPoints");
            if (patrol == null || patrol.arraySize < 2)
                throw new InvalidOperationException("A guard is missing its patrol route: " + guard.name);
        }

        Button[] buttons = FindAllInScene<Button>(roots);
        ValidateButton(buttons, "Start Mission", manager, "StartGame");
        ValidateButton(buttons, "Victory Restart", manager, "RestartGame");
        ValidateButton(buttons, "Game Over Restart", manager, "RestartGame");

        NavMeshDataInstance instance = NavMesh.AddNavMeshData(navHost.Data);
        if (!instance.valid) throw new InvalidOperationException("Saved NavMesh data could not be loaded.");
        Vector3[] spawnChecks =
        {
            new Vector3(0f, 0.1f, -9.7f), new Vector3(-8.4f, 0.1f, -7.2f),
            new Vector3(-1.8f, 0.1f, 5.7f), new Vector3(8.4f, 0.1f, 7.7f),
            new Vector3(7.3f, 0.1f, -7.3f), new Vector3(2.2f, 0.1f, 9f)
        };
        foreach (Vector3 position in spawnChecks)
        {
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                instance.Remove();
                throw new InvalidOperationException("Saved NavMesh has no walkable point near " + position + ".");
            }
        }
        instance.Remove();

        bool sceneInBuild = false;
        foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
            if (buildScene.path == ScenePath && buildScene.enabled) sceneInBuild = true;
        if (!sceneInBuild) throw new InvalidOperationException("Generated scene is not enabled in Editor Build Settings.");
        Debug.Log("Hunter Assassin validation passed: scene references, five patrol guards, persistent UI buttons, and NavMesh spawns.");
    }

    private static T FindInScene<T>(GameObject[] roots) where T : Component
    {
        foreach (GameObject root in roots)
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null) return component;
        }
        return null;
    }

    private static T[] FindAllInScene<T>(GameObject[] roots) where T : Component
    {
        List<T> components = new List<T>();
        foreach (GameObject root in roots) components.AddRange(root.GetComponentsInChildren<T>(true));
        return components.ToArray();
    }

    private static void ValidateButton(Button[] buttons, string objectName, GameManager manager, string methodName)
    {
        foreach (Button button in buttons)
        {
            if (button.name != objectName) continue;
            if (button.onClick.GetPersistentEventCount() != 1
                || button.onClick.GetPersistentTarget(0) != manager
                || button.onClick.GetPersistentMethodName(0) != methodName)
                throw new InvalidOperationException("Button listener is not correctly serialized: " + objectName);
            return;
        }
        throw new InvalidOperationException("UI button is missing: " + objectName);
    }

    private static void BuildPlayableScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);
        GameObject generatedRoot = new GameObject("HunterAssassin_Generated");
        generatedRoot.transform.SetParent(null);

        Material floorMaterial = CreateMaterial("Floor", new Color(0.075f, 0.095f, 0.12f), false, 0.18f);
        Material coverMaterial = CreateMaterial("Cover", new Color(0.14f, 0.18f, 0.22f), false, 0.32f);
        Material playerMaterial = CreateMaterial("Player", new Color(0.05f, 0.68f, 0.92f), false, 0.35f);
        Material playerAccentMaterial = CreateMaterial("PlayerAccent", new Color(0.18f, 0.95f, 1f), false, 0.4f);
        Material guardMaterial = CreateMaterial("Guard", new Color(0.78f, 0.14f, 0.18f), false, 0.25f);
        Material guardAccentMaterial = CreateMaterial("GuardAccent", new Color(1f, 0.28f, 0.18f), false, 0.25f);
        Material gemMaterial = CreateMaterial("Gem", new Color(1f, 0.72f, 0.12f), false, 0.55f);
        Material visionMaterial = CreateMaterial("Vision", new Color(1f, 0.78f, 0.2f, 0.2f), true, 0f);
        Material extractionLockedMaterial = CreateMaterial("ExtractionLocked", new Color(0.78f, 0.2f, 0.08f, 0.55f), true, 0f);
        Material extractionActiveMaterial = CreateMaterial("ExtractionActive", new Color(0.05f, 1f, 0.42f, 0.72f), true, 0f);
        Material laserMaterial = CreateMaterial("Laser", new Color(1f, 0.08f, 0.12f), false, 0f);
        Material uiAccentMaterial = CreateMaterial("UiAccent", new Color(0.02f, 0.82f, 1f), false, 0f);
        Material particleMaterial = CreateParticleMaterial();
        GameObject eliminationEffect = CreateParticleEffect("Elimination Effect", new Color(1f, 0.18f, 0.12f), particleMaterial, PrefabFolder + "/EliminationEffect.prefab");
        GameObject collectionEffect = CreateParticleEffect("Collection Effect", new Color(1f, 0.78f, 0.16f), particleMaterial, PrefabFolder + "/CollectionEffect.prefab");
        GameObject damageEffect = CreateParticleEffect("Damage Effect", new Color(0.1f, 0.8f, 1f), particleMaterial, PrefabFolder + "/DamageEffect.prefab");

        List<NavMeshBuildSource> navSources = new List<NavMeshBuildSource>();
        GameObject floor = CreateBox(generatedRoot.transform, "Arena Floor", new Vector3(0f, -0.25f, 0f),
            new Vector3(ArenaHalfSize * 2f, 0.5f, ArenaHalfSize * 2f), floorMaterial, true, 0, navSources);
        floor.AddComponent<WalkableGround>();

        CreateBox(generatedRoot.transform, "North Perimeter", new Vector3(0f, 1f, ArenaHalfSize), new Vector3(24f, 2f, 0.45f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "South Perimeter", new Vector3(0f, 1f, -ArenaHalfSize), new Vector3(24f, 2f, 0.45f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "East Perimeter", new Vector3(ArenaHalfSize, 1f, 0f), new Vector3(0.45f, 2f, 24f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "West Perimeter", new Vector3(-ArenaHalfSize, 1f, 0f), new Vector3(0.45f, 2f, 24f), coverMaterial, false, 1, navSources);

        CreateBox(generatedRoot.transform, "West Barrier", new Vector3(-4.2f, 0.75f, -4.1f), new Vector3(4.8f, 1.5f, 0.55f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "East Barrier", new Vector3(4.3f, 0.75f, 3.8f), new Vector3(4.5f, 1.5f, 0.55f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "West Divider", new Vector3(-5f, 0.8f, 3.1f), new Vector3(0.55f, 1.6f, 5.2f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "East Divider", new Vector3(5f, 0.8f, -3.2f), new Vector3(0.55f, 1.6f, 5.1f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "Central Crate A", new Vector3(-0.9f, 0.55f, 0.1f), new Vector3(1.7f, 1.1f, 1.5f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "Central Crate B", new Vector3(1.25f, 0.55f, 1.2f), new Vector3(1.35f, 1.1f, 1.35f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "North Cover", new Vector3(-1.8f, 0.65f, 7.1f), new Vector3(3.3f, 1.3f, 0.55f), coverMaterial, false, 1, navSources);
        CreateBox(generatedRoot.transform, "South Cover", new Vector3(2.6f, 0.65f, -7.2f), new Vector3(3.3f, 1.3f, 0.55f), coverMaterial, false, 1, navSources);

        ConfigureLighting(generatedRoot.transform);
        GameObject navHostObject = new GameObject("Baked Navigation");
        navHostObject.transform.SetParent(generatedRoot.transform);
        HunterAssassinNavMesh navHost = navHostObject.AddComponent<HunterAssassinNavMesh>();
        NavMeshData navMeshData = BakeNavigation(navSources);
        AssetDatabase.CreateAsset(navMeshData, NavigationFolder + "/HunterAssassin_NavMesh.asset");
        navHost.Data = navMeshData;
        EditorUtility.SetDirty(navHost);
        NavMeshDataInstance validationInstance = NavMesh.AddNavMeshData(navMeshData);
        if (!validationInstance.valid) throw new InvalidOperationException("The generated NavMesh could not be registered.");
        ValidateNavigation(validationInstance);

        GameObject gemPrefab = CreateGemPrefab(gemMaterial, collectionEffect);
        GameObject targetRingPrefab = CreateTargetRingPrefab(playerAccentMaterial);
        GameObject playerPrefab = CreatePlayerPrefab(playerMaterial, playerAccentMaterial, damageEffect);
        GameObject guardPrefab = CreateGuardPrefab(guardMaterial, guardAccentMaterial, visionMaterial, laserMaterial, eliminationEffect);

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(generatedRoot.transform);
        cameraObject.transform.position = new Vector3(0f, 16f, -7f);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 48f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100f;
        cameraObject.AddComponent<AudioListener>();
        TopDownCameraFollow cameraFollow = cameraObject.AddComponent<TopDownCameraFollow>();

        GameObject player = InstantiatePrefab(playerPrefab, generatedRoot.transform, new Vector3(0f, 0.05f, -9.7f));
        cameraFollow.SetTarget(player.transform);
        cameraObject.transform.position = player.transform.position + new Vector3(0f, 16f, -7f);
        SerializedObject playerController = new SerializedObject(player.GetComponent<PlayerController>());
        SetObject(playerController, "viewCamera", camera);
        SetObject(playerController, "targetIndicatorPrefab", targetRingPrefab);
        playerController.ApplyModifiedPropertiesWithoutUndo();

        GameObject extraction = CreateExtractionZone(generatedRoot.transform, extractionLockedMaterial, extractionActiveMaterial);
        GameManager manager = generatedRoot.AddComponent<GameManager>();

        SpawnGuards(generatedRoot.transform, guardPrefab, gemPrefab, laserMaterial, new[]
        {
            new GuardSpawn(new Vector3(-8.4f, 0.05f, -7.2f), new Vector3(-8.3f, 0.05f, 6.7f), new Vector3(-10.1f, 0.05f, 5.2f)),
            new GuardSpawn(new Vector3(-1.8f, 0.05f, 5.7f), new Vector3(-1.8f, 0.05f, 8f), new Vector3(-7.8f, 0.05f, 8f), new Vector3(-7.8f, 0.05f, 5.8f)),
            new GuardSpawn(new Vector3(8.4f, 0.05f, 7.7f), new Vector3(8.3f, 0.05f, -6.6f), new Vector3(10.1f, 0.05f, -5.1f)),
            new GuardSpawn(new Vector3(7.3f, 0.05f, -7.3f), new Vector3(7.3f, 0.05f, -8.5f), new Vector3(4.9f, 0.05f, -8.5f), new Vector3(4.9f, 0.05f, -6.1f)),
            new GuardSpawn(new Vector3(2.2f, 0.05f, 9.0f), new Vector3(7.8f, 0.05f, 9.0f), new Vector3(7.8f, 0.05f, 6.5f))
        });
        validationInstance.Remove();
        ConfigureHud(generatedRoot.transform, manager, extraction, uiAccentMaterial);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.25f, 0.31f);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Unity could not save the generated scene.");
        EditorSceneManager.SetActiveScene(scene);
    }

    private static void SpawnGuards(Transform parent, GameObject prefab, GameObject gemPrefab, Material laserMaterial, GuardSpawn[] spawns)
    {
        for (int i = 0; i < spawns.Length; i++)
        {
            GuardSpawn spawn = spawns[i];
            GameObject waypointRoot = new GameObject("Guard " + (i + 1) + " Patrol Route");
            waypointRoot.transform.SetParent(parent);
            Transform[] points =
            {
                CreateWaypoint(waypointRoot.transform, "Waypoint A", spawn.waypointA),
                CreateWaypoint(waypointRoot.transform, "Waypoint B", spawn.waypointB),
                CreateWaypoint(waypointRoot.transform, "Waypoint C", spawn.waypointC)
            };

            Vector3 sample = SampleWalkablePosition(spawn.position, 1.5f);
            GameObject guardObject = InstantiatePrefab(prefab, parent, sample);
            guardObject.name = "Guard " + (i + 1);
            EnemyGuard guard = guardObject.GetComponent<EnemyGuard>();
            SerializedObject guardObjectData = new SerializedObject(guard);
            SerializedProperty patrolArray = guardObjectData.FindProperty("patrolPoints");
            patrolArray.arraySize = points.Length;
            for (int p = 0; p < points.Length; p++) patrolArray.GetArrayElementAtIndex(p).objectReferenceValue = points[p];
            SetObject(guardObjectData, "gemPrefab", gemPrefab);
            guardObjectData.ApplyModifiedPropertiesWithoutUndo();
            guardObject.transform.rotation = Quaternion.LookRotation(points[0].position - guardObject.transform.position, Vector3.up);
            EditorUtility.SetDirty(guard);
        }
    }

    private static void ConfigureHud(Transform parent, GameManager manager, GameObject extraction, Material accentMaterial)
    {
        GameObject canvasObject = new GameObject("Tactical HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(parent);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.matchWidthOrHeight = 0.5f;

        EventSystem eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).GetComponent<EventSystem>();
        eventSystem.transform.SetParent(parent);
        InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        inputModule.AssignDefaultActions();

        TMP_Text guards = CreateText(canvasObject.transform, "Guards Remaining", "GUARDS  05", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -26f), new Vector2(250f, 42f), 24f, TextAlignmentOptions.Left);
        TMP_Text gems = CreateText(canvasObject.transform, "Gems Collected", "GEMS  00", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(270f, -26f), new Vector2(210f, 42f), 24f, TextAlignmentOptions.Left);
        TMP_Text health = CreateText(canvasObject.transform, "Player Health", "VITALS  3 / 3", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-230f, -26f), new Vector2(240f, 42f), 24f, TextAlignmentOptions.Right);
        TMP_Text score = CreateText(canvasObject.transform, "Score", "SCORE  00000", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -72f), new Vector2(240f, 36f), 20f, TextAlignmentOptions.Right);
        TMP_Text objective = CreateText(canvasObject.transform, "Objective", "OBJECTIVE  ELIMINATE ALL GUARDS", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(600f, 44f), 22f, TextAlignmentOptions.Center);
        objective.color = new Color(0.22f, 0.9f, 1f);
        CreateText(canvasObject.transform, "Control Hint", "CLICK / TAP OR WASD / ARROWS TO MOVE     •     SPACE: TAKEDOWN FROM BEHIND / FLANK", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(970f, 34f), 17f, TextAlignmentOptions.Center).color = new Color(0.65f, 0.76f, 0.84f);

        GameObject mainMenu = CreatePanel(canvasObject.transform, "Main Menu", new Color(0.015f, 0.035f, 0.065f, 0.94f));
        CreateText(mainMenu.transform, "Title", "HUNTER  /  ASSASSIN", new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(780f, 100f), 54f, TextAlignmentOptions.Center).color = new Color(0.2f, 0.9f, 1f);
        CreateText(mainMenu.transform, "Subtitle", "INFILTRATE  •  ELIMINATE  •  EXTRACT", new Vector2(0.5f, 0.59f), new Vector2(0.5f, 0.59f), Vector2.zero, new Vector2(720f, 46f), 24f, TextAlignmentOptions.Center);
        CreateText(mainMenu.transform, "Briefing", "Stay out of the guards' vision. Remove all five targets, collect their data cores, then reach the extraction beacon.", new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(850f, 70f), 20f, TextAlignmentOptions.Center).color = new Color(0.72f, 0.82f, 0.88f);
        CreateButton(mainMenu.transform, "Start Mission", "START MISSION", new Vector2(0.5f, 0.35f), new Vector2(260f, 62f), accentMaterial, manager.StartGame);

        GameObject victoryPanel = CreatePanel(canvasObject.transform, "Victory Panel", new Color(0.01f, 0.08f, 0.07f, 0.94f));
        TMP_Text victoryMessage = CreateText(victoryPanel.transform, "Victory Message", "MISSION COMPLETE", new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(800f, 100f), 46f, TextAlignmentOptions.Center);
        victoryMessage.color = new Color(0.25f, 1f, 0.6f);
        CreateButton(victoryPanel.transform, "Victory Restart", "REPLAY", new Vector2(0.5f, 0.43f), new Vector2(230f, 58f), accentMaterial, manager.RestartGame);

        GameObject gameOverPanel = CreatePanel(canvasObject.transform, "Game Over Panel", new Color(0.1f, 0.015f, 0.025f, 0.94f));
        TMP_Text gameOverMessage = CreateText(gameOverPanel.transform, "Game Over Message", "ASSASSIN DOWN", new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(800f, 100f), 46f, TextAlignmentOptions.Center);
        gameOverMessage.color = new Color(1f, 0.3f, 0.28f);
        CreateButton(gameOverPanel.transform, "Game Over Restart", "RETRY", new Vector2(0.5f, 0.43f), new Vector2(230f, 58f), accentMaterial, manager.RestartGame);

        SerializedObject managerData = new SerializedObject(manager);
        SetObject(managerData, "enemyCountText", guards);
        SetObject(managerData, "gemCountText", gems);
        SetObject(managerData, "healthText", health);
        SetObject(managerData, "scoreText", score);
        SetObject(managerData, "objectiveText", objective);
        SetObject(managerData, "victoryMessageText", victoryMessage);
        SetObject(managerData, "gameOverMessageText", gameOverMessage);
        SetObject(managerData, "mainMenuPanel", mainMenu);
        SetObject(managerData, "victoryPanel", victoryPanel);
        SetObject(managerData, "gameOverPanel", gameOverPanel);
        SetObject(managerData, "extractionVisual", extraction);
        managerData.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(manager);

        mainMenu.SetActive(true);
        victoryPanel.SetActive(false);
        gameOverPanel.SetActive(false);
    }

    private static GameObject CreatePlayerPrefab(Material body, Material accent, GameObject damageEffect)
    {
        GameObject root = new GameObject("Player Assassin");
        CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
        collider.center = new Vector3(0f, 0.72f, 0f);
        collider.height = 1.45f;
        collider.radius = 0.34f;
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        ConfigureAgent(agent, 0.34f, 1.5f, 4.6f);
        root.AddComponent<PlayerController>();
        PlayerAssassin assassin = root.AddComponent<PlayerAssassin>();
        SerializedObject assassinData = new SerializedObject(assassin);
        SetObject(assassinData, "hitEffectPrefab", damageEffect);
        SetFloat(assassinData, "strikeRange", 2f);
        SetFloat(assassinData, "strikeCooldown", 0.4f);
        assassinData.ApplyModifiedPropertiesWithoutUndo();
        CreateCapsuleVisual(root.transform, "Armored Body", new Vector3(0f, 0.72f, 0f), new Vector3(0.62f, 0.72f, 0.62f), body);
        CreateSphereVisual(root.transform, "Helmet", new Vector3(0f, 1.38f, 0.03f), new Vector3(0.43f, 0.34f, 0.43f), accent);
        CreateBoxVisual(root.transform, "Chest Light", new Vector3(0f, 0.8f, 0.32f), new Vector3(0.3f, 0.13f, 0.06f), accent);
        return SavePrefabAndDestroy(root, PrefabFolder + "/Player.prefab");
    }

    private static GameObject CreateGuardPrefab(Material body, Material accent, Material coneMaterial, Material laserMaterial, GameObject eliminationEffect)
    {
        GameObject root = new GameObject("Enemy Guard");
        CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
        collider.center = new Vector3(0f, 0.7f, 0f);
        collider.height = 1.4f;
        collider.radius = 0.34f;
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        ConfigureAgent(agent, 0.34f, 1.45f, 2f);
        EnemyGuard guard = root.AddComponent<EnemyGuard>();
        CreateCapsuleVisual(root.transform, "Guard Armor", new Vector3(0f, 0.7f, 0f), new Vector3(0.61f, 0.7f, 0.61f), body);
        CreateSphereVisual(root.transform, "Guard Helmet", new Vector3(0f, 1.34f, 0.02f), new Vector3(0.4f, 0.34f, 0.4f), accent);
        CreateBoxVisual(root.transform, "Shoulder Beacon", new Vector3(0f, 1.02f, 0.29f), new Vector3(0.28f, 0.12f, 0.06f), accent);

        GameObject coneObject = new GameObject("Vision Cone");
        coneObject.transform.SetParent(root.transform, false);
        coneObject.transform.localPosition = new Vector3(0f, 0f, 0f);
        coneObject.AddComponent<MeshFilter>();
        MeshRenderer coneRenderer = coneObject.AddComponent<MeshRenderer>();
        coneRenderer.sharedMaterial = coneMaterial;
        FieldOfViewCone cone = coneObject.AddComponent<FieldOfViewCone>();

        TextMeshPro alert = CreateWorldText(root.transform, "Detection Alert", "!", new Vector3(0f, 2.15f, 0f), 2.8f, Color.yellow);
        alert.alignment = TextAlignmentOptions.Center;
        alert.gameObject.SetActive(false);
        LineRenderer laser = root.AddComponent<LineRenderer>();
        laser.useWorldSpace = true;
        laser.positionCount = 2;
        laser.startWidth = 0.055f;
        laser.endWidth = 0.015f;
        laser.sharedMaterial = laserMaterial;
        laser.enabled = false;

        SerializedObject guardData = new SerializedObject(guard);
        SetFloat(guardData, "visionRadius", 7.5f);
        SetFloat(guardData, "fieldOfView", 85f);
        SetFloat(guardData, "detectionTime", 2.2f);
        SetObject(guardData, "visionCone", cone);
        SetObject(guardData, "alertIndicator", alert);
        SetObject(guardData, "laserLine", laser);
        SetObject(guardData, "eliminationEffectPrefab", eliminationEffect);
        guardData.ApplyModifiedPropertiesWithoutUndo();
        return SavePrefabAndDestroy(root, PrefabFolder + "/Guard.prefab");
    }

    private static GameObject CreateGemPrefab(Material gemMaterial, GameObject collectionEffect)
    {
        GameObject root = new GameObject("Data Core");
        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.radius = 0.48f;
        trigger.isTrigger = true;
        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        GemPickup pickup = root.AddComponent<GemPickup>();
        SerializedObject pickupData = new SerializedObject(pickup);
        SetObject(pickupData, "collectionEffectPrefab", collectionEffect);
        pickupData.ApplyModifiedPropertiesWithoutUndo();
        GameObject gem = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        gem.name = "Gold Core Mesh";
        gem.transform.SetParent(root.transform, false);
        gem.transform.localScale = new Vector3(0.48f, 0.62f, 0.48f);
        gem.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        Collider meshCollider = gem.GetComponent<Collider>();
        if (meshCollider != null) UnityEngine.Object.DestroyImmediate(meshCollider);
        gem.GetComponent<MeshRenderer>().sharedMaterial = gemMaterial;
        return SavePrefabAndDestroy(root, PrefabFolder + "/Gem.prefab");
    }

    private static GameObject CreateTargetRingPrefab(Material material)
    {
        GameObject root = new GameObject("Move Target Ring");
        Mesh mesh = new Mesh { name = "Pulsing Target Ring" };
        const int segments = 48;
        Vector3[] vertices = new Vector3[segments * 2];
        int[] triangles = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);
            vertices[i * 2] = new Vector3(x * 0.5f, 0f, z * 0.5f);
            vertices[i * 2 + 1] = new Vector3(x * 0.38f, 0f, z * 0.38f);
            int nextOuter = ((i + 1) % segments) * 2;
            int nextInner = nextOuter + 1;
            int index = i * 6;
            triangles[index] = i * 2;
            triangles[index + 1] = i * 2 + 1;
            triangles[index + 2] = nextInner;
            triangles[index + 3] = i * 2;
            triangles[index + 4] = nextInner;
            triangles[index + 5] = nextOuter;
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, PrefabFolder + "/TargetRingMesh.asset");
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return SavePrefabAndDestroy(root, PrefabFolder + "/TargetRing.prefab");
    }

    private static GameObject CreateExtractionZone(Transform parent, Material material, Material activeMaterial)
    {
        GameObject zone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        zone.name = "Extraction Zone";
        zone.transform.SetParent(parent);
        zone.transform.position = new Vector3(0f, 0.03f, 10.1f);
        zone.transform.localScale = new Vector3(2.4f, 0.04f, 2.4f);
        zone.GetComponent<MeshRenderer>().sharedMaterial = material;
        zone.GetComponent<Collider>().isTrigger = true;
        Rigidbody body = zone.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        ExtractionZone extraction = zone.AddComponent<ExtractionZone>();
        SerializedObject extractionData = new SerializedObject(extraction);
        SetObject(extractionData, "activeMaterial", activeMaterial);
        extractionData.ApplyModifiedPropertiesWithoutUndo();
        return zone;
    }

    private static void ConfigureLighting(Transform parent)
    {
        GameObject lightObject = new GameObject("Tactical Key Light");
        lightObject.transform.SetParent(parent);
        lightObject.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.15f;
        light.color = new Color(0.73f, 0.84f, 1f);
        light.shadows = LightShadows.Soft;
    }

    private static NavMeshData BakeNavigation(List<NavMeshBuildSource> sources)
    {
        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = 0.34f;
        settings.agentHeight = 1.5f;
        settings.agentSlope = 45f;
        settings.agentClimb = 0.35f;
        Bounds bounds = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(27f, 5f, 27f));
        NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
        if (data == null) throw new InvalidOperationException("NavMesh baking returned no data. Check the Unity AI module and source geometry.");
        data.name = "HunterAssassin_NavMesh";
        return data;
    }

    private static void ValidateNavigation(NavMeshDataInstance instance)
    {
        Vector3[] testPositions =
        {
            new Vector3(0f, 0.1f, -9.7f),
            new Vector3(-8.4f, 0.1f, -7.2f),
            new Vector3(-1.8f, 0.1f, 5.7f),
            new Vector3(8.4f, 0.1f, 7.7f),
            new Vector3(7.3f, 0.1f, -7.3f),
            new Vector3(2.2f, 0.1f, 9f)
        };
        foreach (Vector3 position in testPositions)
        {
            if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                throw new InvalidOperationException("No walkable NavMesh was found near spawn point " + position + ".");
        }
    }

    private static Vector3 SampleWalkablePosition(Vector3 requested, float maxDistance)
    {
        if (NavMesh.SamplePosition(requested, out NavMeshHit hit, maxDistance, NavMesh.AllAreas)) return hit.position;
        throw new InvalidOperationException("Could not place an agent on the baked NavMesh near " + requested + ".");
    }

    private static GameObject CreateBox(Transform parent, string name, Vector3 position, Vector3 size, Material material,
        bool walkable, int navArea, List<NavMeshBuildSource> sources)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent);
        box.transform.position = position;
        box.transform.localScale = size;
        box.GetComponent<MeshRenderer>().sharedMaterial = material;
        box.isStatic = true;
        sources.Add(new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box,
            transform = box.transform.localToWorldMatrix,
            size = Vector3.one,
            area = walkable ? 0 : navArea
        });
        return box;
    }

    private static Transform CreateWaypoint(Transform parent, string name, Vector3 position)
    {
        GameObject waypoint = new GameObject(name);
        waypoint.transform.SetParent(parent);
        waypoint.transform.position = position;
        return waypoint.transform;
    }

    private static GameObject CreateCapsuleVisual(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = name;
        visual.transform.SetParent(parent, false);
        visual.transform.localPosition = position;
        visual.transform.localScale = scale;
        UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        return visual;
    }

    private static GameObject CreateSphereVisual(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        visual.name = name;
        visual.transform.SetParent(parent, false);
        visual.transform.localPosition = position;
        visual.transform.localScale = scale;
        UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        return visual;
    }

    private static GameObject CreateBoxVisual(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = name;
        visual.transform.SetParent(parent, false);
        visual.transform.localPosition = position;
        visual.transform.localScale = scale;
        UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());
        visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        return visual;
    }

    private static GameObject InstantiatePrefab(GameObject prefab, Transform parent, Vector3 position)
    {
        Scene scene = parent.gameObject.scene;
        GameObject instance = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
        if (instance == null) throw new InvalidOperationException("Could not instantiate prefab " + prefab.name + ".");
        instance.transform.SetParent(parent);
        instance.transform.position = position;
        return instance;
    }

    private static GameObject SavePrefabAndDestroy(GameObject source, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(source, path);
        UnityEngine.Object.DestroyImmediate(source);
        if (prefab == null) throw new IOException("Could not create prefab at " + path + ".");
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static TMP_FontAsset ResolveFont()
    {
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        return font;
    }

    private static TMP_Text CreateText(Transform parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TextMeshProUGUI label = textObject.GetComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = new Color(0.86f, 0.94f, 1f);
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.Normal;
        TMP_FontAsset defaultFont = ResolveFont();
        if (defaultFont != null) label.font = defaultFont;
        return label;
    }

    private static GameObject CreatePanel(Transform parent, string name, Color color)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = color;
        return panel;
    }

    private static void CreateButton(Transform parent, string name, string label, Vector2 anchor, Vector2 size, Material accentMaterial, UnityEngine.Events.UnityAction callback)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        Image image = buttonObject.GetComponent<Image>();
        Color accent = accentMaterial != null && accentMaterial.HasProperty("_BaseColor")
            ? accentMaterial.GetColor("_BaseColor") : new Color(0.04f, 0.82f, 1f);
        image.color = Color.Lerp(new Color(0.025f, 0.06f, 0.09f, 1f), accent, 0.38f);
        Button button = buttonObject.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.08f, 0.65f, 0.78f);
        colors.pressedColor = new Color(0.03f, 0.18f, 0.24f);
        button.colors = colors;
        UnityEventTools.AddPersistentListener(button.onClick, callback);
        TMP_Text buttonLabel = CreateText(buttonObject.transform, "Label", label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 22f, TextAlignmentOptions.Center);
        RectTransform labelRect = buttonLabel.rectTransform;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
    }

    private static TextMeshPro CreateWorldText(Transform parent, string name, string value, Vector3 localPosition, float size, Color color)
    {
        GameObject textObject = new GameObject(name, typeof(TextMeshPro));
        textObject.transform.SetParent(parent, false);
        textObject.transform.localPosition = localPosition;
        TextMeshPro text = textObject.GetComponent<TextMeshPro>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.font = ResolveFont();
        text.outlineWidth = 0.15f;
        text.outlineColor = Color.black;
        return text;
    }

    private static Material CreateParticleMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) throw new InvalidOperationException("No compatible particle shader was found.");
        Material material = new Material(shader) { name = "Particle" };
        AssetDatabase.CreateAsset(material, MaterialFolder + "/Particle.mat");
        return material;
    }

    private static GameObject CreateParticleEffect(string name, Color color, Material material, string path)
    {
        GameObject effect = new GameObject(name);
        ParticleSystem particles = effect.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.34f;
        main.loop = false;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.68f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.17f);
        main.startColor = color;
        main.maxParticles = 32;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)24) });
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.22f;
        ParticleSystemRenderer renderer = effect.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        return SavePrefabAndDestroy(effect, path);
    }

    private static Material CreateMaterial(string name, Color color, bool transparent, float metallic)
    {
        Material material = new Material(FindLitShader());
        material.name = name;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        else material.color = color;
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (transparent)
        {
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        string path = MaterialFolder + "/" + name + ".mat";
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Shader FindLitShader()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) throw new InvalidOperationException("No compatible Lit shader was found.");
        return shader;
    }

    private static void ConfigureAgent(NavMeshAgent agent, float radius, float height, float speed)
    {
        agent.radius = radius;
        agent.height = height;
        agent.baseOffset = 0f;
        agent.speed = speed;
        agent.acceleration = 16f;
        agent.angularSpeed = 0f;
        agent.stoppingDistance = 0.12f;
        agent.autoBraking = true;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
    }

    private static void SetObject(SerializedObject serializedObject, string propertyName, UnityEngine.Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null) throw new InvalidOperationException("Serialized reference was not found: " + propertyName);
        property.objectReferenceValue = value;
    }

    private static void SetFloat(SerializedObject serializedObject, string propertyName, float value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null) throw new InvalidOperationException("Serialized field was not found: " + propertyName);
        property.floatValue = value;
    }

    private static void EnsureProjectFolders()
    {
        EnsureFolder("Assets", "Scripts");
        EnsureFolder("Assets", "Editor");
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder("Assets", "Materials");
        EnsureFolder("Assets", "Scenes");
        EnsureFolder("Assets", "Audio");
        EnsureFolder("Assets", "UI");
        EnsureFolder("Assets", "Navigation");
        EnsureFolder("Assets/Materials", "HunterAssassin");
        EnsureFolder("Assets/Prefabs", "HunterAssassin");
        EnsureFolder("Assets/Navigation", "HunterAssassin");
    }

    private static void EnsureFolder(string parent, string name)
    {
        string path = parent + "/" + name;
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, name);
    }

    private static void SaveOpenScenesBeforeReplacing()
    {
        List<Scene> modifiedScenes = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.IsValid() && scene.isLoaded && scene.isDirty) modifiedScenes.Add(scene);
        }
        if (modifiedScenes.Count == 0) return;
        if (!EditorUtility.DisplayDialog("Save Modified Scenes", "The builder will switch to a dedicated game scene. Save all modified open scenes first?", "Save", "Cancel"))
            throw new OperationCanceledException("Build canceled so modified scenes remain untouched.");
        foreach (Scene scene in modifiedScenes)
        {
            if (!EditorSceneManager.SaveScene(scene))
                throw new OperationCanceledException("A scene was not saved; build canceled.");
        }
    }

    private static void PrepareOwnedOutputs()
    {
        bool hasManifest = File.Exists(ManifestFileSystemPath);
        HashSet<string> owned = new HashSet<string>();
        if (hasManifest)
        {
            string[] lines = File.ReadAllLines(ManifestFileSystemPath);
            if (lines.Length == 0 || lines[0] != OwnershipToken)
                throw new InvalidOperationException("The generated-assets ownership file is not recognized; refusing to replace project content.");
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                string path = lines[i].Trim();
                if (Array.IndexOf(OwnedAssetPaths, path) < 0)
                    throw new InvalidOperationException("The ownership file contains an unexpected path; refusing to delete " + path + ".");
                owned.Add(path);
            }
        }
        foreach (string path in OwnedAssetPaths)
        {
            if (!owned.Contains(path) && AssetDatabase.LoadMainAssetAtPath(path) != null)
                throw new InvalidOperationException("A pre-existing asset occupies a generated output path. Move or rename it before building: " + path);
        }

        SaveOpenScenesBeforeReplacing();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        foreach (string path in owned)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);
        }
        AssetDatabase.Refresh();
    }

    private static void WriteOwnershipManifest()
    {
        List<string> lines = new List<string> { OwnershipToken };
        lines.AddRange(OwnedAssetPaths);
        File.WriteAllLines(ManifestFileSystemPath, lines.ToArray());
        AssetDatabase.ImportAsset(ManifestPath, ImportAssetOptions.ForceUpdate);
    }

    private static void UpdateBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        int index = scenes.FindIndex(scene => scene.path == ScenePath);
        if (index >= 0) scenes[index] = new EditorBuildSettingsScene(ScenePath, true);
        else scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    private struct GuardSpawn
    {
        public readonly Vector3 position;
        public readonly Vector3 waypointA;
        public readonly Vector3 waypointB;
        public readonly Vector3 waypointC;

        public GuardSpawn(Vector3 position, Vector3 waypointA, Vector3 waypointB, Vector3 waypointC)
        {
            this.position = position;
            this.waypointA = waypointA;
            this.waypointB = waypointB;
            this.waypointC = waypointC;
        }

        public GuardSpawn(Vector3 position, Vector3 waypointA, Vector3 waypointB)
        {
            this.position = position;
            this.waypointA = waypointA;
            this.waypointB = waypointB;
            this.waypointC = waypointA;
        }
    }
}
