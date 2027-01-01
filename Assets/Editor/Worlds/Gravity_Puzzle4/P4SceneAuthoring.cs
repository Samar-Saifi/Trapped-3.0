#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SuryaP4;

/// <summary>Creates the serialized Puzzle 4 room and connects its local gameplay components.</summary>
public static class P4SceneAuthoring
{
    private const string ScenePath = "Assets/Scenes/Gravity_Puzzle4.unity";
    private const string PlayerPath = "Assets/Prefabs/Core (Must Have)/Player.prefab";
    private const string PickupPath = "Assets/Prefabs/Gravity/GravityDevicePickup.prefab";
    private const string MatFolder = "Assets/Materials/Worlds/Gravity_Puzzle4";
    private static Material graphite, steel, dark, cyan, amber, white;
    private static Transform chamber, routes, mechanisms, reactorRoot;
    private static P4StabilizerManager manager;
    private static P4HUDController hud;
    private static P4CheckpointManager checkpoints;
    private static P4ReactorController reactor;
    private static FirstPersonController player;
    private static Renderer echoWallConduit;

    [MenuItem("The Rift/Puzzle 4/Rebuild Meridian Engine Scene")]
    public static void RebuildAndSave()
    {
        EnsureMaterials();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject root = new GameObject("THE MERIDIAN ENGINE — PUZZLE 4");
        chamber = Child(root.transform, "Chamber").transform;
        routes = Child(root.transform, "Gravity Routes").transform;
        mechanisms = Child(root.transform, "Route Mechanisms").transform;
        reactorRoot = Child(root.transform, "Central Reactor").transform;
        BuildChamber(); BuildReactor(); BuildPlayerAndPickup(); BuildSystems(root.transform);
        BuildStabilizers(); BuildCounterweight(); BuildCrown(); BuildEcho(); BuildCheckpoints(); BuildExit(); BuildGuidance(); BuildLighting(root.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[P4 Authoring] Serialized The Meridian Engine scene.");
    }

    private static void EnsureMaterials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Surya_P4");
        graphite = Mat("P4_Graphite", new Color(.07f,.09f,.11f), .2f);
        steel = Mat("P4_BrushedSteel", new Color(.27f,.34f,.38f), .65f);
        dark = Mat("P4_DeepGraphite", new Color(.025f,.034f,.042f), .12f);
        cyan = Mat("P4_EnergyCyan", new Color(.04f,.78f,.92f), .35f, new Color(.03f,.72f,1f)*2.2f);
        amber = Mat("P4_WarningAmber", new Color(1f,.37f,.055f), .28f, new Color(1f,.22f,.01f)*1.2f);
        white = Mat("P4_InstrumentWhite", new Color(.72f,.85f,.88f), .4f);
    }
    private static Material Mat(string name, Color color, float metal, Color? emission=null)
    {
        string path=MatFolder+"/"+name+".mat"; Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m==null){Shader s=Shader.Find("Universal Render Pipeline/Lit"); if(s==null)s=Shader.Find("Standard"); m=new Material(s); AssetDatabase.CreateAsset(m,path);}
        m.color=color; if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",metal);
        if(emission.HasValue){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",emission.Value);} EditorUtility.SetDirty(m);return m;
    }

    private static void BuildChamber()
    {
        Box("Massive lower deck",chamber,new Vector3(0,-.5f,1),new Vector3(30,1,42),graphite,true);
        // Four broad cardinal faces plus clipped diagonal corner bulkheads form the octagonal chamber.
        Box("Upper maintenance ceiling — entrance bay",chamber,new Vector3(0,24.5f,-9),new Vector3(30,.8f,12),graphite,true);
        Box("Upper maintenance ceiling — iris bay",chamber,new Vector3(0,24.5f,4.75f),new Vector3(30,.8f,4.5f),graphite,true);
        Box("Upper maintenance ceiling — crown bay",chamber,new Vector3(0,24.5f,15.5f),new Vector3(30,.8f,5),graphite,true);
        Box("Left gravity wall",chamber,new Vector3(-15,12,1),new Vector3(.8f,24,32),graphite,true);
        Box("Right gravity wall",chamber,new Vector3(15,12,1),new Vector3(.8f,24,32),graphite,true);
        DiagonalWall("Octagonal front-left bulkhead",new Vector3(-12.5f,12,-17.5f),45f);
        DiagonalWall("Octagonal front-right bulkhead",new Vector3(12.5f,12,-17.5f),-45f);
        DiagonalWall("Octagonal rear-left bulkhead",new Vector3(-12.5f,12,19.5f),-45f);
        DiagonalWall("Octagonal rear-right bulkhead",new Vector3(12.5f,12,19.5f),45f);
        Box("Safe exit apron",chamber,new Vector3(0,-.3f,25.5f),new Vector3(8.4f,.6f,8.5f),graphite,true);
        Box("Far bulkhead left",chamber,new Vector3(-11.5f,12,22),new Vector3(7,24,.8f),graphite,true);
        Box("Far bulkhead right",chamber,new Vector3(11.5f,12,22),new Vector3(7,24,.8f),graphite,true);
        Box("Exit lintel",chamber,new Vector3(0,17.5f,22),new Vector3(16,13,.8f),graphite,true);
        Box("Entrance crown",chamber,new Vector3(0,8.2f,-20),new Vector3(10,.6f,.7f),steel,true);
        Box("Entrance left pier",chamber,new Vector3(-4.7f,4,-20),new Vector3(.6f,8,.7f),steel,true);
        Box("Entrance right pier",chamber,new Vector3(4.7f,4,-20),new Vector3(.6f,8,.7f),steel,true);
        for(int i=-2;i<=2;i++)
        {
            float z=i*7.4f;
            Box("Floor structural rib",chamber,new Vector3(0,.08f,z),new Vector3(28,.16f,.18f),steel,false);
            if (z < -3f) Box("Ceiling structural rib",chamber,new Vector3(0,23.96f,z),new Vector3(28,.12f,.2f),steel,false);
            if (z > 2.5f && z < 7f) Box("Ceiling structural rib",chamber,new Vector3(0,23.96f,z),new Vector3(28,.12f,.2f),steel,false);
            if (z > 13f) Box("Ceiling structural rib",chamber,new Vector3(0,23.96f,z),new Vector3(28,.12f,.2f),steel,false);
            Box("Left wall rib",chamber,new Vector3(-14.02f,12,z),new Vector3(.14f,22,.2f),steel,false);
            Box("Right wall rib",chamber,new Vector3(14.02f,12,z),new Vector3(.14f,22,.2f),steel,false);
        }
        Box("Anchor route stripe",chamber,new Vector3(0,.035f,-9),new Vector3(5.4f,.06f,.12f),cyan,false);
        Box("Counterweight route stripe",chamber,new Vector3(-14.55f,12,-9),new Vector3(.05f,.12f,5.4f),amber,false);
        Box("Crown route stripe",chamber,new Vector3(0,23.95f,11),new Vector3(5.4f,.05f,.12f),cyan,false);
        Box("Echo route stripe",chamber,new Vector3(14.55f,12,11),new Vector3(.05f,.12f,5.4f),amber,false);
        for(int i=0;i<4;i++)
        {
            float a=i*90f; Vector3 p=new Vector3(Mathf.Sin(a*Mathf.Deg2Rad)*10.2f,12,1+Mathf.Cos(a*Mathf.Deg2Rad)*10.2f);
            Transform support=Empty("Reactor support pylon "+(i+1),chamber,p,Quaternion.Euler(0,a,0)).transform;
            Box("Pylon graphite spine",support,Vector3.zero,new Vector3(1.1f,17,1.1f),dark,false);
            Box("Pylon cyan inlay",support,new Vector3(0,0,-.57f),new Vector3(.11f,13.2f,.05f),cyan,false);
        }
    }

    private static void BuildReactor()
    {
        GameObject core=Sphere("Meridian suspended energy core",reactorRoot,new Vector3(0,12,1),3.1f,cyan,false);
        Transform[] rings=new Transform[4];
        for(int i=0;i<4;i++)
        {
            Transform ring=Empty("Mechanical ring "+(i+1),reactorRoot,new Vector3(0,12,1),Quaternion.Euler(i*23,i*37,i*41)).transform; rings[i]=ring;
            float r=4.5f,b=.22f;
            Box("Ring top segment",ring,new Vector3(0,r,0),new Vector3(b,b,r*2),steel,false);
            Box("Ring bottom segment",ring,new Vector3(0,-r,0),new Vector3(b,b,r*2),steel,false);
            Box("Ring left segment",ring,new Vector3(-r,0,0),new Vector3(b,r*2,b),steel,false);
            Box("Ring right segment",ring,new Vector3(r,0,0),new Vector3(b,r*2,b),steel,false);
        }
        Renderer[] conduits=new Renderer[4];
        Vector3[] starts={new Vector3(0,.1f,-4),new Vector3(-14,12,-4),new Vector3(0,23.9f,10),new Vector3(14,12,10)};
        for(int i=0;i<4;i++)conduits[i]=Beam("Energy conduit "+(i+1),reactorRoot,starts[i],new Vector3(0,12,1),.23f,amber).GetComponent<Renderer>();
        echoWallConduit=conduits[3];
        GameObject glow=new GameObject("Reactor halo light");glow.transform.SetParent(reactorRoot,false);glow.transform.position=new Vector3(0,12,1);
        Light lamp=glow.AddComponent<Light>();lamp.type=LightType.Point;lamp.range=16;lamp.intensity=1.2f;lamp.color=new Color(.35f,.48f,.53f);
        GameObject door=Box("Synchronized exit door",chamber,new Vector3(0,5.5f,21.6f),new Vector3(7.5f,11,.65f),steel,true);
        reactor=reactorRoot.gameObject.AddComponent<P4ReactorController>();reactor.Configure(rings,core.GetComponent<Renderer>(),lamp,door.transform,new[]{conduits[0],conduits[1],conduits[2]});
        AudioClip clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Gravity/GravityDevice_Activation.wav");if(clip!=null)reactor.SetClip(clip);
    }

    private static void BuildPlayerAndPickup()
    {
        GameObject prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);if(prefab==null)throw new System.InvalidOperationException("Player prefab missing: "+PlayerPath);
        GameObject instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);instance.name="Player — shared project prefab";instance.transform.SetPositionAndRotation(new Vector3(0,.08f,-16.2f),Quaternion.identity);
        player=instance.GetComponent<FirstPersonController>();Camera cam=instance.GetComponentInChildren<Camera>(true);
        Interactor interactor=instance.GetComponentInChildren<Interactor>(true);if(interactor==null)interactor=instance.AddComponent<Interactor>();
        if(cam!=null)interactor.ConfigureDetection(cam.transform,4.2f);interactor.SetPromptRenderingEnabled(false);
        GameObject pickupPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);if(pickupPrefab==null)throw new System.InvalidOperationException("Pickup prefab missing: "+PickupPath);
        GameObject pickup=(GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab);pickup.name="Gravity Device — entrance plinth";pickup.transform.SetPositionAndRotation(new Vector3(0,.9f,-12.3f),Quaternion.identity);
        Box("Pickup plinth",routes,new Vector3(0,.35f,-12.3f),new Vector3(2.4f,.7f,1.8f),steel,true);
        Box("Pickup beacon",routes,new Vector3(0,.72f,-12.3f),new Vector3(1.7f,.06f,1.2f),cyan,false);
    }

    /// <summary>Repairs only the serialized P4 player instance's interaction owner without rebuilding the scene.</summary>
    public static void RepairInteractionOwner()
    {
        Scene scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        FirstPersonController[] players=Object.FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None);
        if(players.Length!=1)throw new System.InvalidOperationException("Expected one P4 player, found "+players.Length);
        FirstPersonController target=players[0];Camera camera=target.GetComponentInChildren<Camera>(true);
        if(camera==null)throw new System.InvalidOperationException("P4 player camera is missing.");
        Interactor[] owners=target.GetComponentsInChildren<Interactor>(true);
        Interactor primary=camera.GetComponent<Interactor>();
        if(primary==null&&owners.Length>0)primary=owners[0];
        if(primary==null)primary=target.gameObject.AddComponent<Interactor>();
        foreach(Interactor owner in owners)if(owner!=null&&owner!=primary)Object.DestroyImmediate(owner,true);
        primary.ConfigureDetection(camera.transform,4.2f);primary.SetPromptRenderingEnabled(false);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        Debug.Log("[P4 Authoring] Kept the camera Interactor as the single P4 interaction owner and removed the redundant scene-instance component.");
    }

    /// <summary>Applies small, idempotent readability accents to the existing serialized P4 scene.</summary>
    public static void ImprovePresentation()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject root = GameObject.Find("THE MERIDIAN ENGINE — PUZZLE 4");
        if (root == null) throw new System.InvalidOperationException("Puzzle 4 scene root was not found.");
        Transform routesRoot = root.transform.Find("Gravity Routes");
        Transform chamberRoot = root.transform.Find("Chamber");
        if (routesRoot == null || chamberRoot == null) throw new System.InvalidOperationException("Puzzle 4 route or chamber root was not found.");
        P4CheckpointManager checkpointManager = root.GetComponentInChildren<P4CheckpointManager>(true);
        if (checkpointManager == null) throw new System.InvalidOperationException("P4 checkpoint manager is missing.");
        cyan = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/P4_EnergyCyan.mat");
        dark = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/P4_DeepGraphite.mat");
        steel = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/P4_BrushedSteel.mat");
        amber = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/P4_WarningAmber.mat");
        if (cyan == null || dark == null || steel == null || amber == null) throw new System.InvalidOperationException("One or more P4 presentation materials are missing.");

        // TextMesh's visible face is local -Z. The authored labels were facing their
        // surface normals, so the room-side view saw their backs mirrored.
        int correctedLabels = 0;
        foreach (TextMesh label in root.GetComponentsInChildren<TextMesh>(true))
        {
            if (!label.gameObject.name.StartsWith("Environmental label —")) continue;
            Transform labelTransform = label.transform;
            Vector3 normal;
            if (labelTransform.position.y > 22f) normal = Vector3.down;
            else if (labelTransform.position.y < 1f) normal = Vector3.up;
            else if (labelTransform.position.x < -12f) normal = Vector3.right;
            else if (labelTransform.position.x > 12f) normal = Vector3.left;
            else if (labelTransform.position.z < -18f) normal = Vector3.forward;
            else continue;
            Vector3 textUp = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > .9f ? Vector3.forward : Vector3.up;
            labelTransform.rotation = Quaternion.LookRotation(-normal, textUp);
            correctedLabels++;
        }

        // Two low profile floor lines connect the pickup area to the first stabilizer.
        AddVisualBox("Entrance guide rail left", routesRoot, new Vector3(-1.35f, .055f, -10.65f), new Vector3(.07f, .045f, 10.7f), cyan);
        AddVisualBox("Entrance guide rail right", routesRoot, new Vector3(1.35f, .055f, -10.65f), new Vector3(.07f, .045f, 10.7f), cyan);

        // The Crown's retracting bridges remain the original gameplay objects; these narrow edge lights follow them.
        AddBridgeEdgeLights(root.transform, "Crown extending walkway 1");
        AddBridgeEdgeLights(root.transform, "Crown extending walkway 2");
        FindChild(root.transform, "Crown extending walkway 1").position = new Vector3(8.2f, 23.65f, -.25f);
        FindChild(root.transform, "Crown extending walkway 2").position = new Vector3(8.2f, 23.65f, 10f);
        AddVisualBox("Crown route edge guide left", routesRoot, new Vector3(-2.2f, 23.96f, 6.5f), new Vector3(.07f, .045f, 17f), cyan);
        AddVisualBox("Crown route edge guide right", routesRoot, new Vector3(2.2f, 23.96f, 6.5f), new Vector3(.07f, .045f, 17f), cyan);

        BuildEchoReferenceDiagram(routesRoot);

        // Slim door-frame accents identify the destination above the central reactor silhouette.
        AddVisualBox("Exit cyan marker left", chamberRoot, new Vector3(-3.78f, 5.2f, 21.43f), new Vector3(.12f, 9.4f, .08f), cyan);
        AddVisualBox("Exit cyan marker right", chamberRoot, new Vector3(3.78f, 5.2f, 21.43f), new Vector3(.12f, 9.4f, .08f), cyan);
        AddVisualBox("Exit cyan marker lintel", chamberRoot, new Vector3(0f, 10.02f, 21.43f), new Vector3(7.7f, .12f, .08f), cyan);

        RepairCheckpointAndRecoveryComponents(root.transform, checkpointManager);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[P4 Authoring] Corrected " + correctedLabels + " room-facing environmental TextMesh orientations and applied idempotent route, Crown edge and exit visibility accents without rebuilding Puzzle 4.");
    }

    private static void AddBridgeEdgeLights(Transform sceneRoot, string bridgeName)
    {
        Transform bridge = FindChild(sceneRoot, bridgeName);
        if (bridge == null) throw new System.InvalidOperationException("Missing existing Crown bridge: " + bridgeName);
        SetBridgeEdgeLight(bridge, "Cyan edge light near", -2.65f);
        SetBridgeEdgeLight(bridge, "Cyan edge light far", 2.65f);
    }

    private static void SetBridgeEdgeLight(Transform bridge, string name, float zOffset)
    {
        Transform child = bridge.Find(name);
        if (child == null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(bridge, false);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            child = go.transform;
        }
        Vector3 scale = bridge.lossyScale;
        child.localPosition = new Vector3(0f, .32f / scale.y, zOffset / scale.z);
        child.localScale = new Vector3(4.1f / scale.x, .06f / scale.y, .08f / scale.z);
        child.GetComponent<Renderer>().sharedMaterial = cyan;
    }

    private static void BuildEchoReferenceDiagram(Transform routesRoot)
    {
        Material steelMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/P4_BrushedSteel.mat");
        Material amberMaterial = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/P4_WarningAmber.mat");
        AddVisualBox("Echo target diagram backing", routesRoot, new Vector3(14.43f, 21.85f, 7.5f), new Vector3(.1f, 1.65f, 4.7f), dark);
        TextMesh heading = FindChild(routesRoot, "Environmental label — ECHO TARGET // II - III - IV")?.GetComponent<TextMesh>();
        if (heading != null) Object.DestroyImmediate(heading.gameObject);
        for (int ring = 0; ring < 3; ring++)
        {
            string prefix = "Echo target diagram " + (ring + 1) + " ";
            if (routesRoot.Find(prefix + "rim top") != null) continue;
            float centerZ = 6f + ring * 1.5f;
            AddVisualBox(prefix + "rim top", routesRoot, new Vector3(14.34f, 22.18f, centerZ), new Vector3(.07f, .07f, .72f), steelMaterial);
            AddVisualBox(prefix + "rim bottom", routesRoot, new Vector3(14.34f, 21.46f, centerZ), new Vector3(.07f, .07f, .72f), steelMaterial);
            AddVisualBox(prefix + "rim near", routesRoot, new Vector3(14.34f, 21.82f, centerZ - .36f), new Vector3(.07f, .72f, .07f), steelMaterial);
            AddVisualBox(prefix + "rim far", routesRoot, new Vector3(14.34f, 21.82f, centerZ + .36f), new Vector3(.07f, .72f, .07f), steelMaterial);
            int notchCount = ring + 2;
            for (int notch = 0; notch < notchCount; notch++)
            {
                float offset = (notch - (notchCount - 1) * .5f) * .16f;
                AddVisualBox(prefix + "target notch " + (notch + 1), routesRoot,
                    new Vector3(14.32f, 22.48f, centerZ + offset), new Vector3(.08f, .22f, .08f), amberMaterial);
            }
        }
    }

    private static void RepairCheckpointAndRecoveryComponents(Transform sceneRoot, P4CheckpointManager checkpointManager)
    {
        Vector3[] surfaceUps = { Vector3.up, Vector3.right, Vector3.down, Vector3.left };
        for (int i = 0; i < surfaceUps.Length; i++)
        {
            Transform checkpointObject = FindChild(sceneRoot, "Route checkpoint " + (i + 1));
            if (checkpointObject == null) throw new System.InvalidOperationException("Missing route checkpoint " + (i + 1));
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(checkpointObject.gameObject);
            P4Checkpoint checkpoint = checkpointObject.GetComponent<P4Checkpoint>();
            if (checkpoint == null) checkpoint = checkpointObject.gameObject.AddComponent<P4Checkpoint>();
            checkpoint.Configure(checkpointManager, surfaceUps[i]);
        }

        string[] recoveryNames = { "Below floor recovery", "Outer left recovery", "Outer right recovery", "Above ceiling recovery", "Entrance fall recovery" };
        foreach (string name in recoveryNames)
        {
            Transform recoveryObject = FindChild(sceneRoot, name);
            if (recoveryObject == null) throw new System.InvalidOperationException("Missing recovery trigger: " + name);
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(recoveryObject.gameObject);
            P4FallRecovery recovery = recoveryObject.GetComponent<P4FallRecovery>();
            if (recovery == null) recovery = recoveryObject.gameObject.AddComponent<P4FallRecovery>();
            recovery.Configure(checkpointManager);
        }
    }

    private static Transform FindChild(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true)) if (child.name == name) return child;
        return null;
    }

    private static void AddVisualBox(string name, Transform parent, Vector3 worldPosition, Vector3 scale, Material material)
    {
        if (parent.Find(name) != null) return;
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name; go.transform.SetParent(parent, true); go.transform.position = worldPosition; go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }


    private static void BuildSystems(Transform root)
    {
        GameObject systems=Child(root,"Puzzle 4 Systems");manager=systems.AddComponent<P4StabilizerManager>();hud=systems.AddComponent<P4HUDController>();hud.Configure(manager);
        GameObject checkpointObject=Child(systems.transform,"Checkpoint and recovery controller");checkpoints=checkpointObject.AddComponent<P4CheckpointManager>();
        GameObject initial=Empty("Entrance checkpoint",routes,new Vector3(0,.12f,-15.2f),Quaternion.identity);
        checkpoints.Configure(player,hud,initial.transform);
        AudioClip activation=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Gravity/GravityDevice_Activation.wav");
        manager.Configure(hud,reactor,null,player.GetComponent<GravityDeviceController>(),activation);
    }

    private static void BuildStabilizers()
    {
        CreateStabilizer("Anchor",new Vector3(0,.15f,-5.5f),Vector3.up,false,"ANCHOR — FLOOR");
        CreateStabilizer("Counterweight",new Vector3(-14.15f,15,-1),Vector3.right,false,"COUNTERWEIGHT — LEFT WALL");
        CreateStabilizer("Crown",new Vector3(0,23.75f,13),Vector3.down,false,"CROWN — CEILING");
        CreateStabilizer("Echo",new Vector3(14.15f,15,13),Vector3.left,true,"ECHO — RIGHT WALL");
    }
    private static void CreateStabilizer(string id,Vector3 pos,Vector3 up,bool echo,string label)
    {
        GameObject root=Box(id+" stabilizer console",routes,pos,new Vector3(.95f,.9f,.95f),dark,true);
        if(up==Vector3.down)root.transform.rotation=Quaternion.Euler(180,0,0);else if(up==Vector3.right)root.transform.rotation=Quaternion.Euler(0,0,-90);else if(up==Vector3.left)root.transform.rotation=Quaternion.Euler(0,0,90);
        GameObject indicator=Sphere(id+" indicator",root.transform,new Vector3(0,.55f,0),.48f,amber,false);
        Transform rotor=Empty(id+" rotating collar",root.transform,new Vector3(0,.56f,0),Quaternion.identity).transform;
        for(int j=0;j<3;j++)Box("Collar segment",rotor,Quaternion.Euler(0,j*120,0)*new Vector3(0,0,.67f),new Vector3(.12f,.12f,.42f),steel,false);
        root.AddComponent<P4Stabilizer>().Configure(id,up,manager,indicator.GetComponent<Renderer>(),rotor,echo);
        CreateLabel(label,pos+up*.78f,up);
    }

    private static void BuildCounterweight()
    {
        for(int i=0;i<3;i++)
        {
            float y=4.2f+i*4.2f;
            GameObject handle=Box("Counterweight shutter "+(i+1)+" handle",mechanisms,new Vector3(-13.75f,y-1.7f,-8.3f),new Vector3(.55f,.72f,.72f),amber,true);
            Sphere("Shutter status lamp",handle.transform,new Vector3(.37f,.05f,0),.18f,amber,false);
            GameObject leaf=Box("Counterweight shutter "+(i+1)+" moving leaf",mechanisms,new Vector3(-13.55f,y,-1),new Vector3(.38f,3.5f,6.2f),steel,true);
            handle.AddComponent<P4MechanismController>().Configure(P4MechanismController.Kind.Shutter,manager,leaf.transform,new Vector3(-1.3f,0,0),Vector3.zero,"Release Shutter "+(i+1),handle.GetComponent<Renderer>(),Vector3.right);
            CreateLabel("SHUTTER "+(i+1),new Vector3(-13.45f,y-1.7f,-8.3f),Vector3.right);
        }
        Glyph("Counterweight wall sigil",routes,new Vector3(-14.4f,16.7f,-1),Quaternion.Euler(0,90,0),amber,1.1f);
    }

    private static void BuildCrown()
    {
        for(int i=0;i<2;i++)
        {
            float z=-2.2f+i*6.8f;
            GameObject control=Box("Crown iris control "+(i+1),mechanisms,new Vector3(5.6f,23.83f,z),new Vector3(1.2f,.5f,1.2f),amber,true);
            Sphere("Iris status lamp",control.transform,new Vector3(0,-.32f,0),.22f,amber,false);
            Transform iris=Empty("Crown iris "+(i+1),mechanisms,new Vector3(0,24.2f,z+3),Quaternion.identity).transform;
            for(int b=0;b<4;b++){Transform leaf=Box("Iris leaf",iris,new Vector3(0,0,.85f),new Vector3(1.1f,.28f,2.2f),steel,false).transform;leaf.localRotation=Quaternion.Euler(0,b*90,0);}
            float gapCenter=i==0?-.25f:10f;
            GameObject bridge=Box("Crown extending walkway "+(i+1),routes,new Vector3(8.2f,23.65f,gapCenter),new Vector3(4.4f,.7f,5.6f),dark,true);
            control.AddComponent<P4MechanismController>().Configure(P4MechanismController.Kind.Iris,manager,bridge.transform,new Vector3(-8.2f,0,0),Vector3.zero,"Extend Crown Iris "+(i+1),control.GetComponent<Renderer>(),Vector3.down);
        }
        Glyph("Crown overhead sigil",routes,new Vector3(0,23.72f,15.2f),Quaternion.Euler(180,0,0),cyan,1.5f);
    }

    private static void BuildEcho()
    {
        GameObject root=Child(mechanisms,"Echo deterministic alignment puzzle");P4EchoAlignmentPuzzle puzzle=root.AddComponent<P4EchoAlignmentPuzzle>();
        P4EchoRing[] ringControls=new P4EchoRing[3];Renderer[] lamps=new Renderer[3];float[] ys={10,14.5f,19};
        for(int i=0;i<3;i++)
        {
            GameObject control=Box("Echo ring "+(i+1)+" focus plate",mechanisms,new Vector3(13.7f,ys[i],7.5f),new Vector3(.6f,2.1f,2.1f),dark,true);
            Transform rotor=Empty("Echo ring "+(i+1)+" rotating frame",control.transform,new Vector3(-.43f,0,0),Quaternion.identity).transform;
            Box("Echo bezel top",control.transform,new Vector3(-.34f,.82f,0),new Vector3(.1f,.13f,1.55f),steel,false);
            Box("Echo bezel bottom",control.transform,new Vector3(-.34f,-.82f,0),new Vector3(.1f,.13f,1.55f),steel,false);
            Box("Echo bezel near side",control.transform,new Vector3(-.34f,0,-.77f),new Vector3(.1f,1.55f,.13f),steel,false);
            Box("Echo bezel far side",control.transform,new Vector3(-.34f,0,.77f),new Vector3(.1f,1.55f,.13f),steel,false);
            Box("Echo orientation pointer",rotor,new Vector3(0,.62f,0),new Vector3(.16f,1.1f,.2f),steel,false);
            Sphere("Echo pointer tip",rotor,new Vector3(0,1.13f,0),.24f,cyan,false);
            Sphere("Echo center marker",rotor,Vector3.zero,.21f,cyan,false);
            Sphere("Echo state marker upper",control.transform,new Vector3(-.43f,.9f,0),.13f,amber,false);
            Sphere("Echo state marker right",control.transform,new Vector3(-.43f,0,.9f),.13f,amber,false);
            Sphere("Echo state marker lower",control.transform,new Vector3(-.43f,-.9f,0),.13f,amber,false);
            Sphere("Echo state marker left",control.transform,new Vector3(-.43f,0,-.9f),.13f,amber,false);
            GameObject lamp=Sphere("Echo alignment lamp "+(i+1),control.transform,new Vector3(-.55f,0,.85f),.2f,amber,false);
            P4EchoRing ring=control.AddComponent<P4EchoRing>();ring.Configure(puzzle,i,Vector3.left);
            SerializedObject serialized=new SerializedObject(ring);serialized.FindProperty("rotor").objectReferenceValue=rotor;serialized.ApplyModifiedPropertiesWithoutUndo();
            ringControls[i]=ring;lamps[i]=lamp.GetComponent<Renderer>();
        }
        Renderer beam=Box("Echo energy channel",mechanisms,new Vector3(13.55f,14.5f,7.5f),new Vector3(.08f,.1f,10),dark,false).GetComponent<Renderer>();
        puzzle.Configure(ringControls,new[]{1,2,3},beam,lamps);puzzle.SetRightWallConduit(echoWallConduit);manager.SetEcho(puzzle);
        GameObject reset=Box("Echo reset console",mechanisms,new Vector3(13.65f,8.7f,4.5f),new Vector3(.7f,.85f,.9f),amber,true);reset.AddComponent<P4EchoReset>().Configure(puzzle);
        GameObject hints=Box("Echo progressive hint console",mechanisms,new Vector3(13.65f,8.7f,9.3f),new Vector3(.7f,.85f,.9f),steel,true);hints.AddComponent<P4HintConsole>().Configure(manager,true);
        Glyph("Echo three-notch sigil",routes,new Vector3(14.3f,20.7f,7.5f),Quaternion.Euler(0,-90,0),amber,.8f);
    }

    private static void BuildCheckpoints()
    {
        Vector3[] ups={Vector3.up,Vector3.right,Vector3.down,Vector3.left};
        Vector3[] points={new Vector3(0,.15f,-12),new Vector3(-14.25f,5,-1),new Vector3(0,23.75f,4.8f),new Vector3(14.25f,5,11)};
        for(int i=0;i<4;i++)
        {
            GameObject go=new GameObject("Route checkpoint "+(i+1),typeof(BoxCollider),typeof(P4Checkpoint));go.transform.SetParent(routes,false);go.transform.position=points[i];go.transform.rotation=Quaternion.FromToRotation(Vector3.up,ups[i]);
            BoxCollider collider=go.GetComponent<BoxCollider>();collider.isTrigger=true;collider.size=new Vector3(3.8f,.35f,4);go.GetComponent<P4Checkpoint>().Configure(checkpoints,ups[i]);
        }
        Recovery("Below floor recovery",new Vector3(0,-3.8f,1),new Vector3(34,.6f,47));
        Recovery("Outer left recovery",new Vector3(-18.5f,12,1),new Vector3(.6f,34,48));
        Recovery("Outer right recovery",new Vector3(18.5f,12,1),new Vector3(.6f,34,48));
        Recovery("Above ceiling recovery",new Vector3(0,28,1),new Vector3(34,.6f,48));
        Recovery("Entrance fall recovery",new Vector3(0,8,-22.5f),new Vector3(34,22,.6f));
        GameObject hint=Box("Central hint console",routes,new Vector3(-3.5f,.7f,-8.5f),new Vector3(.9f,1.2f,.9f),steel,true);hint.AddComponent<P4HintConsole>().Configure(manager,false);
    }
    private static void Recovery(string name,Vector3 pos,Vector3 size)
    {
        GameObject go=new GameObject(name,typeof(BoxCollider),typeof(P4FallRecovery));go.transform.SetParent(chamber,false);go.transform.position=pos;BoxCollider c=go.GetComponent<BoxCollider>();c.isTrigger=true;c.size=size;go.GetComponent<P4FallRecovery>().Configure(checkpoints);
    }

    private static void BuildExit()
    {
        Box("Exit left frame",chamber,new Vector3(-4.1f,5.2f,22),new Vector3(.6f,10.5f,1),steel,true);
        Box("Exit right frame",chamber,new Vector3(4.1f,5.2f,22),new Vector3(.6f,10.5f,1),steel,true);
        GameObject go=new GameObject("Next sector completion trigger",typeof(BoxCollider),typeof(P4CompletionTrigger));go.transform.SetParent(chamber,false);go.transform.position=new Vector3(0,1.6f,26.2f);
        BoxCollider c=go.GetComponent<BoxCollider>();c.isTrigger=true;c.size=new Vector3(6.5f,3.5f,2);go.GetComponent<P4CompletionTrigger>().Configure(reactor);
    }

    private static void BuildGuidance()
    {
        CreateLabel("MERIDIAN ENGINE // FOUR GRAVITY AXES",new Vector3(0,10.8f,-19.55f),Vector3.forward);
        CreateLabel("COUNTERWEIGHT ROUTE",new Vector3(-14.48f,21.1f,-7),Vector3.right);
        CreateLabel("CROWN ROUTE",new Vector3(8,23.85f,18),Vector3.down);
        CreateLabel("ECHO ALIGNMENT",new Vector3(14.48f,21.3f,11),Vector3.left);
        Glyph("Anchor triangle sigil",routes,new Vector3(0,.09f,-4.1f),Quaternion.identity,cyan,.85f);
    }
    private static void BuildLighting(Transform root)
    {
        GameObject key=new GameObject("Neutral industrial key light");key.transform.SetParent(root,false);key.transform.rotation=Quaternion.Euler(48,-28,0);Light d=key.AddComponent<Light>();d.type=LightType.Directional;d.intensity=1.25f;d.color=new Color(.8f,.88f,1);d.shadows=LightShadows.Soft;
        Point(root,"Entrance white light",new Vector3(0,7,-17),new Color(.82f,.9f,1),10,1.6f);
        Point(root,"Anchor amber beacon",new Vector3(0,2.6f,-5.5f),new Color(1,.35f,.06f),5.5f,1.4f);
        Point(root,"Meridian cyan fill",new Vector3(0,12,1),new Color(.05f,.5f,.75f),10,1);
        Point(root,"Exit neutral marker",new Vector3(0,5,25),Color.white,7,1.3f);
    }
    private static void Point(Transform parent,string name,Vector3 pos,Color color,float range,float intensity)
    {GameObject go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.position=pos;Light l=go.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.range=range;l.intensity=intensity;}

    private static GameObject Box(string name,Transform parent,Vector3 pos,Vector3 scale,Material mat,bool solid)
    {GameObject go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.position=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;if(!solid)Object.DestroyImmediate(go.GetComponent<Collider>());return go;}
    private static GameObject Sphere(string name,Transform parent,Vector3 pos,float diameter,Material mat,bool solid)
    {GameObject go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;go.transform.SetParent(parent,false);go.transform.position=pos;go.transform.localScale=Vector3.one*diameter;go.GetComponent<Renderer>().sharedMaterial=mat;if(!solid)Object.DestroyImmediate(go.GetComponent<Collider>());return go;}
    private static GameObject Beam(string name,Transform parent,Vector3 start,Vector3 end,float width,Material mat)
    {GameObject go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name=name;go.transform.SetParent(parent,false);go.transform.position=(start+end)*.5f;go.transform.up=end-start;go.transform.localScale=new Vector3(width,Vector3.Distance(start,end)*.5f,width);go.GetComponent<Renderer>().sharedMaterial=mat;Object.DestroyImmediate(go.GetComponent<Collider>());return go;}
    private static GameObject Empty(string name,Transform parent,Vector3 pos,Quaternion rotation)
    {GameObject go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.position=pos;go.transform.rotation=rotation;return go;}
    private static void DiagonalWall(string name,Vector3 center,float yaw)
    {GameObject go=Box(name,chamber,center,new Vector3(7.1f,24,.8f),graphite,true);go.transform.rotation=Quaternion.Euler(0,yaw,0);}
    private static GameObject Child(Transform parent,string name)
    {GameObject go=new GameObject(name);if(parent!=null)go.transform.SetParent(parent,false);return go;}
    private static void CreateLabel(string text,Vector3 pos,Vector3 normal)
    {GameObject go=new GameObject("Environmental label — "+text);go.transform.SetParent(routes,false);go.transform.position=pos;Vector3 up=Mathf.Abs(Vector3.Dot(normal,Vector3.up))>.9f?Vector3.forward:Vector3.up;go.transform.rotation=Quaternion.LookRotation(-normal,up);TextMesh m=go.AddComponent<TextMesh>();m.text=text;m.anchor=TextAnchor.MiddleCenter;m.alignment=TextAlignment.Center;m.characterSize=.085f;m.fontSize=60;m.color=new Color(.64f,.91f,.94f);m.richText=false;}
    private static void Glyph(string name,Transform parent,Vector3 pos,Quaternion rot,Material mat,float size)
    {Transform g=Empty(name,parent,pos,rot).transform;Box("Glyph spine",g,Vector3.zero,new Vector3(.14f,size,.14f),mat,false);Box("Glyph crossbar",g,new Vector3(0,size*.3f,0),new Vector3(size*.65f,.14f,.14f),mat,false);Box("Glyph foot",g,new Vector3(0,-size*.38f,0),new Vector3(size*.45f,.14f,.14f),mat,false);}
}
#endif
