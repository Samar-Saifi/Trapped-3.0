using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

/// <summary>
/// A gravity-driven counterweight moves a cable drum and seats the reactor's transfer bridge.
/// The ballast is a real constrained Rigidbody; device gravity changes reverse its travel.
/// </summary>
public sealed class GravityReactorPuzzle : MonoBehaviour
{
    private const float BallastBottom = .78f;
    private const float BallastTop = 4.2f;
    private const float BridgeRaisedAngle = 72f;

    private GravityCalibrationSequence sequence;
    private GravityDeviceController device;
    private CalibrationGate exitGate;
    private Material metal;
    private Material screen;
    private Material cyan;
    private AudioClip feedbackClip;

    private Rigidbody ballastBody;
    private Transform ballast;
    private Transform cableDrum;
    private Transform bridgePivot;
    private Transform transferBridge;
    private Transform latchHandle;
    private BoxCollider bridgeCollider;
    private BoxCollider[] busContacts;
    private Renderer brakeLamp;
    private Renderer latchLamp;
    private Renderer sourceLens;
    private Renderer receiverLens;
    private Renderer reactorCore;
    private Renderer[] busLamps;
    private Light[] reactorLights;
    private LineRenderer[] energyLines;
    private LineRenderer ballastCable;
    private LineRenderer bridgeCable;
    private readonly List<Transform> gravityAlignedLabels = new List<Transform>();

    private bool inverted;
    private float verticalGravity = 1f;
    private bool brakeReleased;
    private bool ballastDocked;
    private bool bridgeReleased;
    private bool powered;
    private bool hasPlayedDockSound;
    private float bridgeAngle = BridgeRaisedAngle;
    private float feedbackUntil;
    private string feedback;
    private float pulse;
    private MaterialPropertyBlock block;

    public string CurrentHint
    {
        get
        {
            if (!string.IsNullOrEmpty(feedback) && Time.unscaledTime < feedbackUntil) return feedback;
            if (device == null || !device.IsUnlocked) return "Find the marked Gravity Device pickup to power its controls.";
            if (powered) return "The reactor is online. Follow the newly powered route to the ceiling switch.";
            if (!brakeReleased) return "The ballast is pinned below. Inspect the rail and its brake lever.";
            if (Mathf.Abs(verticalGravity) < .5f) return "Gravity is sideways; restore a vertical direction before moving the ballast.";
            if (!ballastDocked)
                return inverted
                    ? "The ballast is climbing the track. Watch the cable drum and let it seat in the upper catch."
                    : "The ballast rests at the lower stop. Press F to invert gravity and pull it up the track.";
            if (!bridgeReleased) return "The upper catch tensions a cable to the raised latch. Follow it to release the bridge.";
            return inverted
                ? "The ballast is holding the bridge high. Press F to restore normal gravity and seat the conductor."
                : "The ballast is descending. Watch the heavy bridge settle into both bus shoes.";
        }
    }

    public void Initialize(GravityCalibrationSequence owner, GravityDeviceController gravityDevice,
        CalibrationGate gate, Material labMetal, Material labScreen, Material energyCyan, AudioClip sound)
    {
        sequence = owner;
        device = gravityDevice;
        exitGate = gate;
        metal = labMetal;
        screen = labScreen;
        cyan = energyCyan;
        feedbackClip = sound;
        BuildReactorRoom();
        SetUnpoweredVisuals();
    }

    private void LateUpdate()
    {
        if (sequence == null || gravityAlignedLabels.Count == 0) return;

        // TextMesh faces the incoming room approach at its identity rotation. Roll it
        // around that fixed face normal so its baseline follows the player's current
        // gravity frame without turning the labels away from their panels.
        Vector3 textUp = Vector3.ProjectOnPlane(sequence.Player.Up, Vector3.forward);
        if (textUp.sqrMagnitude < .0001f) textUp = Vector3.up;
        Quaternion facing = Quaternion.LookRotation(Vector3.forward, textUp.normalized);
        for (int i = 0; i < gravityAlignedLabels.Count; i++)
        {
            Transform label = gravityAlignedLabels[i];
            if (label != null) label.rotation = facing;
        }
    }

    public void SyncGravity(Vector3 gravityUp)
    {
        verticalGravity = Vector3.Dot(gravityUp,Vector3.up);
        inverted = verticalGravity < -.5f;
    }

    public void OnGravityChanged(Vector3 gravityUp)
    {
        verticalGravity = Vector3.Dot(gravityUp,Vector3.up);
        inverted = verticalGravity < -.5f;
        if (!brakeReleased || powered) return;

        if (Mathf.Abs(verticalGravity) < .5f)
            ShowFeedback("SIDE LOAD  •  BALLAST HOLDS POSITION");
        else if (!ballastDocked)
            ShowFeedback(inverted ? "BALLAST RELEASED  •  FOLLOW THE CABLE" : "BALLAST RETURNED  •  INVERT TO LIFT");
        else if (bridgeReleased)
            ShowFeedback(inverted ? "TRANSFER BRIDGE HELD HIGH" : "COUNTERWEIGHT DROPPING  •  BRIDGE IN MOTION");

        sequence?.ObservatoryFeedbackChanged();
    }

    public bool CanInteract(GravityReactorInteraction.ActionType action)
    {
        if (device == null || !device.IsUnlocked || powered) return false;
        return action switch
        {
            GravityReactorInteraction.ActionType.ReleaseBrake => !brakeReleased,
            GravityReactorInteraction.ActionType.ReleaseBridge => ballastDocked && !bridgeReleased,
            GravityReactorInteraction.ActionType.Reset => brakeReleased,
            _ => false
        };
    }

    public string GetPrompt(GravityReactorInteraction.ActionType action) => action switch
    {
        GravityReactorInteraction.ActionType.ReleaseBrake => "Release ballast brake",
        GravityReactorInteraction.ActionType.ReleaseBridge => "Release transfer bridge latch",
        _ => "Reset reactor mechanism"
    };

    public void Interact(GravityReactorInteraction.ActionType action)
    {
        if (!CanInteract(action)) return;
        switch (action)
        {
            case GravityReactorInteraction.ActionType.ReleaseBrake:
                brakeReleased = true;
                SetLamp(brakeLamp, new Color(.08f,.9f,1f));
                SetKinematic(false);
                ShowFeedback("BRAKE RELEASED  •  THE BALLAST IS FREE");
                PlayFeedback(new Vector3(-5.4f, 1f, 48.5f), .32f);
                break;
            case GravityReactorInteraction.ActionType.ReleaseBridge:
                bridgeReleased = true;
                if (latchHandle != null) latchHandle.localRotation = Quaternion.Euler(0f, 0f, -58f);
                SetLamp(latchLamp, new Color(.08f,.9f,1f));
                SetKinematic(false);
                ShowFeedback("LATCH RELEASED  •  GRAVITY NOW LOADS THE BRIDGE");
                PlayFeedback(new Vector3(2.8f, 1f, 48.5f), .42f);
                break;
            case GravityReactorInteraction.ActionType.Reset:
                ResetMechanism();
                PlayFeedback(new Vector3(-5.4f,1f,50.4f),.28f);
                break;
        }
        sequence?.ObservatoryFeedbackChanged();
    }

    private void FixedUpdate()
    {
        if (!brakeReleased || powered || ballastBody == null || ballastBody.isKinematic) return;
        Vector3 velocity = ballastBody.linearVelocity;
        ballastBody.AddForce(Vector3.down * verticalGravity * 18f, ForceMode.Acceleration);

        if (inverted && ballast.position.y >= BallastTop)
        {
            ballastBody.position = new Vector3(ballastBody.position.x, BallastTop, ballastBody.position.z);
            ballastBody.linearVelocity = Vector3.zero;
            if (!ballastDocked)
            {
                ballastDocked = true;
                SetKinematic(true);
                SetLamp(brakeLamp, new Color(.08f,.9f,1f));
                ShowFeedback("UPPER CATCH ENGAGED  •  CABLE TENSION RESTORED");
                if (!hasPlayedDockSound) { PlayFeedback(ballast.position, .62f); hasPlayedDockSound = true; }
                sequence?.ObservatoryFeedbackChanged();
            }
        }
        else if (verticalGravity > .5f && ballast.position.y <= BallastBottom)
        {
            ballastBody.position = new Vector3(ballastBody.position.x, BallastBottom, ballastBody.position.z);
            velocity.y = 0f;
            ballastBody.linearVelocity = velocity;
            if (bridgeReleased) CheckBridgeSeat();
        }
        UpdateCable();
    }

    private void Update()
    {
        UpdateCable();
        if (powered) pulse += Time.deltaTime * 2.1f;

        if (ballastDocked && bridgePivot != null)
        {
            float target = !bridgeReleased || verticalGravity < -.5f ? BridgeRaisedAngle : verticalGravity > .5f ? 0f : bridgeAngle;
            bridgeAngle = Mathf.MoveTowards(bridgeAngle, target, Time.deltaTime * 62f);
            bridgePivot.localRotation = Quaternion.Euler(0f, 0f, bridgeAngle);
        }
        if(cableDrum!=null && ballast!=null)
        {
            float cableTravel=Mathf.InverseLerp(BallastBottom,BallastTop,ballast.position.y);
            cableDrum.localRotation=Quaternion.Euler(0f,0f,-cableTravel*52f);
        }

        if (powered)
        {
            float glow = 1.5f + .35f * Mathf.Sin(pulse);
            SetEmission(reactorCore, new Color(.08f,.9f,1f) * glow);
            if (receiverLens != null) receiverLens.transform.localScale = Vector3.one * (.32f + .025f * Mathf.Sin(pulse * 1.4f));
        }
        if (!string.IsNullOrEmpty(feedback) && Time.unscaledTime >= feedbackUntil)
        {
            feedback = null;
            sequence?.ObservatoryFeedbackChanged();
        }
    }

    private void CheckBridgeSeat()
    {
        if (powered || bridgeAngle > 2f || verticalGravity < .5f) return;
        if(bridgeCollider==null || busContacts==null || busContacts.Length!=2) return;
        Physics.SyncTransforms();
        bool sourceContact=bridgeCollider.bounds.Intersects(busContacts[0].bounds);
        bool receiverContact=bridgeCollider.bounds.Intersects(busContacts[1].bounds);
        if(!sourceContact || !receiverContact)
        {
            ShowFeedback(!sourceContact ? "SOURCE CONTACT OPEN  •  BRIDGE NOT SEATED" : "RECEIVER CONTACT OPEN  •  BRIDGE NOT SEATED");
            return;
        }
        powered = true;
        ballastBody.position = new Vector3(ballastBody.position.x, BallastBottom, ballastBody.position.z);
        SetKinematic(true);
        SetPoweredVisuals();
        ShowFeedback("REACTOR ONLINE  •  ENERGY TRANSFER RESTORED");
        PlayFeedback(new Vector3(0f, 1.8f, 49.2f), .9f);
        if (exitGate != null) exitGate.Open();
        sequence?.ReactorPowered();
    }

    private void ResetMechanism()
    {
        powered = false;
        brakeReleased = false;
        ballastDocked = false;
        bridgeReleased = false;
        hasPlayedDockSound = false;
        bridgeAngle = BridgeRaisedAngle;
        if (bridgePivot != null) bridgePivot.localRotation = Quaternion.Euler(0f, 0f, bridgeAngle);
        if (cableDrum != null) cableDrum.localRotation=Quaternion.identity;
        if (latchHandle != null) latchHandle.localRotation = Quaternion.identity;
        SetKinematic(true);
        if(ballastBody!=null)
        {
            Vector3 resetPosition=ballastBody.position;
            resetPosition.y=BallastBottom;
            ballastBody.position=resetPosition;
        }
        else if (ballast != null) ballast.position = new Vector3(ballast.position.x, BallastBottom, ballast.position.z);
        SetLamp(brakeLamp, new Color(1f,.35f,.08f));
        SetLamp(latchLamp, new Color(1f,.35f,.08f));
        SetUnpoweredVisuals();
        ShowFeedback("MECHANISM RESET  •  BALLAST BRAKED");
        sequence?.ObservatoryFeedbackChanged();
    }

    private void SetKinematic(bool value)
    {
        if (ballastBody == null) return;
        if (value) ballastBody.linearVelocity = Vector3.zero;
        ballastBody.isKinematic = value;
    }

    private void SetUnpoweredVisuals()
    {
        if (energyLines != null) foreach (LineRenderer line in energyLines) SetLine(line, false, new Color(.82f,.24f,.07f));
        SetLamp(sourceLens, new Color(1f,.28f,.07f));
        SetLamp(receiverLens, new Color(.18f,.22f,.24f));
        SetLamp(reactorCore, new Color(.22f,.27f,.29f));
        if (busLamps != null) foreach (Renderer lamp in busLamps) SetLamp(lamp, new Color(.18f,.22f,.24f));
        if (reactorLights != null) foreach (Light light in reactorLights) if (light != null) light.enabled = false;
    }

    private void SetPoweredVisuals()
    {
        if (energyLines != null) foreach (LineRenderer line in energyLines) SetLine(line, true, new Color(.05f,.9f,1f));
        SetLamp(sourceLens, new Color(.05f,.9f,1f));
        SetLamp(receiverLens, new Color(.05f,.9f,1f));
        SetLamp(reactorCore, new Color(.08f,.9f,1f));
        if (busLamps != null) foreach (Renderer lamp in busLamps) SetLamp(lamp, new Color(.05f,.9f,1f));
        if (reactorLights != null) foreach (Light light in reactorLights) if (light != null) light.enabled = true;
    }

    private void BuildReactorRoom()
    {
        // Machinery has a graphite/steel shell. Cyan is reserved for live circuitry and gravity hardware.
        CreateBox(transform, "Reactor floor plinth", new Vector3(0f,.18f,49.4f), new Vector3(7.8f,.32f,4.4f), metal);
        CreateBox(transform, "Front service curb", new Vector3(0f,.38f,47.25f), new Vector3(7.8f,.08f,.08f), screen);
        CreateBox(transform, "Rear service curb", new Vector3(0f,.38f,51.55f), new Vector3(7.8f,.08f,.08f), screen);

        // Central reactor core and restrained containment ring.
        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "Reactor containment core";
        core.transform.SetParent(transform, false);
        core.transform.position = new Vector3(0f,2.15f,49.5f);
        core.transform.localScale = Vector3.one * .72f;
        Destroy(core.GetComponent<Collider>());
        reactorCore = core.GetComponent<Renderer>();
        reactorCore.sharedMaterial = screen;
        GameObject ring = new GameObject("Graphite containment ring", typeof(MeshFilter), typeof(MeshRenderer));
        ring.transform.SetParent(transform, false);
        ring.transform.position = new Vector3(0f,2.15f,49.5f);
        ring.transform.rotation = Quaternion.Euler(90f,0f,0f);
        ring.transform.localScale = Vector3.one * 1.72f;
        ring.AddComponent<GravityTorusMesh>();
        ring.GetComponent<Renderer>().sharedMaterial = metal;
        CreateBox(transform, "Containment crossbar left", new Vector3(-.64f,2.15f,49.5f), new Vector3(.14f,1.65f,.2f), metal);
        CreateBox(transform, "Containment crossbar right", new Vector3(.64f,2.15f,49.5f), new Vector3(.14f,1.65f,.2f), metal);

        BuildBallastRail();
        BuildTransferBridge();
        BuildBusShoes();
        BuildPowerTerminals();
        BuildControls();
        BuildResearchDisplay();
        BuildConduitsAndLights();
    }

    private void BuildBallastRail()
    {
        float x = -4.1f, z = 49.45f;
        CreateBox(transform,"Ballast rail spine",new Vector3(x,2.48f,z),new Vector3(.22f,4.65f,.34f),metal);
        CreateBox(transform,"Ballast guide rail near",new Vector3(x-.48f,2.48f,z-.25f),new Vector3(.12f,4.65f,.12f),screen);
        CreateBox(transform,"Ballast guide rail far",new Vector3(x+.48f,2.48f,z-.25f),new Vector3(.12f,4.65f,.12f),screen);
        CreateBox(transform,"Upper ballast catch",new Vector3(x,4.7f,z-.25f),new Vector3(1.45f,.25f,.34f),metal);
        CreateBox(transform,"Lower ballast stop",new Vector3(x,.48f,z-.25f),new Vector3(1.45f,.25f,.34f),metal);
        CreateBox(transform,"Upper gravity marker",new Vector3(x,4.88f,z-.25f),new Vector3(.58f,.045f,.055f),cyan);
        CreateBox(transform,"Lower amber marker",new Vector3(x,.27f,z-.25f),new Vector3(.32f,.045f,.055f),screen);

        GameObject weight = GameObject.CreatePrimitive(PrimitiveType.Cube);
        weight.name = "Free moving reactor ballast";
        weight.transform.SetParent(transform,false);
        weight.transform.position = new Vector3(x,BallastBottom,z-.25f);
        weight.transform.localScale = new Vector3(.84f,.72f,.62f);
        ballast = weight.transform;
        Renderer weightRenderer = weight.GetComponent<Renderer>();
        weightRenderer.sharedMaterial = metal;
        ballastBody = weight.AddComponent<Rigidbody>();
        ballastBody.mass = 18f;
        ballastBody.useGravity = false;
        ballastBody.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        ballastBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        ballastBody.isKinematic = true;
        ballastBody.linearDamping = 1.5f;
        CreateBox(weight.transform,"Ballast face plate",new Vector3(0f,0f,-.33f),new Vector3(.52f,.35f,.035f),screen);
        CreateBox(weight.transform,"Ballast gravity stripe",new Vector3(0f,0f,-.36f),new Vector3(.28f,.035f,.045f),cyan);

        GameObject pulley = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pulley.name = "Counterweight cable drum";
        pulley.transform.SetParent(transform,false);
        pulley.transform.position = new Vector3(x,4.65f,z+.12f);
        pulley.transform.rotation = Quaternion.Euler(90f,0f,0f);
        pulley.transform.localScale = new Vector3(.56f,.12f,.56f);
        Destroy(pulley.GetComponent<Collider>());
        pulley.GetComponent<Renderer>().sharedMaterial = metal;
        cableDrum = pulley.transform;

        ballastCable = CreateLine("Tension cable", metal, .035f);
        UpdateCable();
        CreateText(transform,"BALLAST RAIL LABEL","COUNTERWEIGHT / FREE TRAVEL",new Vector3(x,5.12f,z-.35f),Quaternion.identity,15,.014f,new Color(.72f,.79f,.81f));
    }

    private void BuildTransferBridge()
    {
        GameObject pivot = new GameObject("Transfer bridge hinge");
        pivot.transform.SetParent(transform,false);
        pivot.transform.position = new Vector3(0f,1.65f,49.5f);
        bridgePivot = pivot.transform;
        GameObject bridge = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bridge.name = "Weighted conductive transfer bridge";
        bridge.transform.SetParent(bridgePivot,false);
        bridge.transform.localPosition = Vector3.zero;
        bridge.transform.localScale = new Vector3(3.85f,.22f,.38f);
        bridge.GetComponent<Renderer>().sharedMaterial = metal;
        bridgeCollider = bridge.GetComponent<BoxCollider>();
        CreateBox(bridge.transform,"Copper contact face",new Vector3(0f,-.13f,-.02f),new Vector3(3.45f,.035f,.32f),screen);
        CreateBox(bridge.transform,"Bridge warning stripe",new Vector3(0f,.14f,-.02f),new Vector3(.72f,.035f,.39f),screen);
        transferBridge = bridge.transform;
        bridgePivot.localRotation = Quaternion.Euler(0f,0f,BridgeRaisedAngle);
        bridgeCable = CreateLine("Bridge tension cable",metal,.035f);

        latchHandle = CreateBox(transform,"Transfer bridge latch handle",new Vector3(2.55f,4.72f,49.45f),new Vector3(.18f,.78f,.18f),metal).transform;
        CreateBox(transform,"Latch housing",new Vector3(2.55f,4.65f,49.25f),new Vector3(.72f,.58f,.2f),screen);
        latchLamp = CreateBox(transform,"Bridge latch status",new Vector3(2.55f,5.0f,49.11f),new Vector3(.22f,.09f,.045f),screen).GetComponent<Renderer>();
        AddInteraction("Transfer bridge release",new Vector3(2.55f,4.68f,48.25f),new Vector3(.72f,1.05f,.68f),Quaternion.identity,GravityReactorInteraction.ActionType.ReleaseBridge);
    }

    private void BuildBusShoes()
    {
        busLamps = new Renderer[2];
        busContacts = new BoxCollider[2];
        for (int side = 0; side < 2; side++)
        {
            float x = side == 0 ? -2.15f : 2.15f;
            GameObject shoe = CreateBox(transform,side == 0 ? "Source bus shoe" : "Receiver bus shoe",new Vector3(x,1.62f,49.5f),new Vector3(.55f,.24f,.65f),metal);
            busContacts[side]=shoe.AddComponent<BoxCollider>();
            CreateBox(transform,"Insulator block",new Vector3(x,1.38f,49.5f),new Vector3(.68f,.16f,.73f),screen);
            busLamps[side] = CreateBox(transform,"Bus contact indicator",new Vector3(x,1.8f,49.14f),new Vector3(.32f,.055f,.06f),screen).GetComponent<Renderer>();
            CreateBox(transform,"Bus terminal side rib",new Vector3(x,1.68f,49.05f),new Vector3(.06f,.4f,.1f),metal);
        }
    }

    private void BuildPowerTerminals()
    {
        GameObject source = CreateBox(transform,"Primary power source housing",new Vector3(-2.95f,1.35f,49.5f),new Vector3(1.15f,1.65f,1.15f),metal);
        CreateBox(source.transform,"Source face",new Vector3(0f,.12f,-.59f),new Vector3(.73f,.92f,.04f),screen);
        sourceLens = CreateBox(source.transform,"Source fault indicator",new Vector3(0f,.12f,-.63f),new Vector3(.2f,.2f,.045f),screen).GetComponent<Renderer>();
        CreateText(source.transform,"Source label","POWER IN",new Vector3(0f,-.42f,-.63f),Quaternion.identity,13,.012f,new Color(.76f,.81f,.82f));

        GameObject receiver = CreateBox(transform,"Reactor receiver housing",new Vector3(3.35f,1.35f,49.5f),new Vector3(1.15f,1.65f,1.15f),metal);
        CreateBox(receiver.transform,"Receiver face",new Vector3(0f,.12f,-.59f),new Vector3(.73f,.92f,.04f),screen);
        receiverLens = CreateBox(receiver.transform,"Receiver fault indicator",new Vector3(0f,.12f,-.63f),new Vector3(.2f,.2f,.045f),screen).GetComponent<Renderer>();
        CreateText(receiver.transform,"Receiver label","REACTOR IN",new Vector3(0f,-.42f,-.63f),Quaternion.identity,13,.012f,new Color(.76f,.81f,.82f));

        energyLines = new LineRenderer[3];
        energyLines[0] = CreateLine("Power lead A",cyan,.045f);
        energyLines[0].SetPosition(0,new Vector3(-2.78f,1.55f,48.88f));
        energyLines[0].SetPosition(1,new Vector3(-2.15f,1.62f,49.18f));
        energyLines[1] = CreateLine("Power lead B",cyan,.045f);
        energyLines[1].SetPosition(0,new Vector3(2.15f,1.62f,49.18f));
        energyLines[1].SetPosition(1,new Vector3(2.78f,1.55f,48.88f));
        energyLines[2] = CreateLine("Transfer bridge power path",cyan,.045f);
    }

    private void BuildControls()
    {
        GameObject brake = CreateBox(transform,"Ballast brake housing",new Vector3(-5.4f,.95f,48.55f),new Vector3(.9f,1.3f,.7f),metal);
        CreateBox(brake.transform,"Brake panel",new Vector3(0f,.18f,-.36f),new Vector3(.58f,.46f,.04f),screen);
        brakeLamp = CreateBox(brake.transform,"Brake status lamp",new Vector3(0f,.2f,-.395f),new Vector3(.18f,.12f,.04f),screen).GetComponent<Renderer>();
        CreateBox(brake.transform,"Brake release lever",new Vector3(.22f,-.28f,-.31f),new Vector3(.09f,.48f,.09f),metal);
        CreateText(brake.transform,"Brake label","BALLAST BRAKE",new Vector3(0f,.51f,-.39f),Quaternion.identity,13,.013f,new Color(.82f,.83f,.81f));
        AddInteraction("Ballast brake release",new Vector3(-5.4f,.98f,47.95f),new Vector3(.9f,1.25f,.75f),Quaternion.identity,GravityReactorInteraction.ActionType.ReleaseBrake);

        GameObject reset = CreateBox(transform,"Mechanism reset pedestal",new Vector3(-5.4f,.82f,50.4f),new Vector3(.75f,1.05f,.6f),metal);
        CreateBox(reset.transform,"Reset plate",new Vector3(0f,.18f,-.31f),new Vector3(.48f,.28f,.04f),screen);
        CreateBox(reset.transform,"Reset amber mark",new Vector3(0f,.18f,-.345f),new Vector3(.15f,.07f,.04f),screen);
        CreateText(reset.transform,"Reset label","RESET",new Vector3(0f,.39f,-.34f),Quaternion.identity,12,.012f,new Color(.88f,.54f,.27f));
        AddInteraction("Reactor reset",new Vector3(-5.4f,.88f,49.9f),new Vector3(.85f,1.05f,.8f),Quaternion.identity,GravityReactorInteraction.ActionType.Reset);
    }

    private void BuildResearchDisplay()
    {
        GameObject display = CreateBox(transform,"Reactor service diagram housing",new Vector3(0f,3.55f,52.45f),new Vector3(4.6f,1.65f,.18f),metal);
        CreateBox(display.transform,"Reactor diagram glass",new Vector3(0f,0f,-.105f),new Vector3(4.25f,1.35f,.035f),screen);
        CreateText(display.transform,"Reactor fault title","REACTOR TRANSFER / BALLAST LOCKED",new Vector3(0f,.46f,-.13f),Quaternion.identity,17,.017f,new Color(.78f,.88f,.88f));
        CreateText(display.transform,"Reactor operation schematic","RELEASE BRAKE  >  INVERT TO LIFT\nRELEASE BRIDGE  >  RESTORE GRAVITY TO SEAT",new Vector3(0f,-.23f,-.13f),Quaternion.identity,15,.017f,new Color(.62f,.72f,.75f));
        // Raised metallic marks draw the path without turning the entire wall into a glowing sign.
        float[] xs = {-1.55f,-.52f,.52f,1.55f};
        for (int i = 0; i < xs.Length; i++)
        {
            Material nodeMat = i == 0 || i == xs.Length - 1 ? screen : metal;
            CreateBox(display.transform,"Diagram mechanism node",new Vector3(xs[i],-.03f,-.132f),new Vector3(.22f,.22f,.035f),nodeMat);
            if (i < xs.Length - 1) CreateBox(display.transform,"Diagram connection",new Vector3((xs[i]+xs[i+1])*.5f,-.03f,-.132f),new Vector3(.76f,.035f,.03f),metal);
        }
    }

    private void BuildConduitsAndLights()
    {
        // Raised graphite channels, cable guides and a muted work light make the apparatus readable from the floor.
        CreateBox(transform,"Floor conduit source",new Vector3(-2.78f,.44f,49.5f),new Vector3(.18f,.12f,1.9f),metal);
        CreateBox(transform,"Floor conduit receiver",new Vector3(2.78f,.44f,49.5f),new Vector3(.18f,.12f,1.9f),metal);
        CreateBox(transform,"Overhead cable support",new Vector3(-4.1f,5.5f,49.45f),new Vector3(1.4f,.18f,.5f),metal);
        CreateBox(transform,"Suspended support strut",new Vector3(-4.6f,4.85f,49.45f),new Vector3(.1f,1.3f,.12f),metal);
        CreateBox(transform,"Suspended support strut",new Vector3(-3.6f,4.85f,49.45f),new Vector3(.1f,1.3f,.12f),metal);

        reactorLights = new Light[2];
        for (int i = 0; i < reactorLights.Length; i++)
        {
            GameObject lightObject = new GameObject("Reactor restored work light");
            lightObject.transform.SetParent(transform,false);
            lightObject.transform.position = new Vector3(i == 0 ? -2.3f : 2.3f,3.25f,49.4f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.16f,.7f,.76f);
            light.intensity = .38f;
            light.range = 3.8f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            reactorLights[i] = light;
        }
    }

    private void AddInteraction(string title,Vector3 position,Vector3 size,Quaternion rotation,GravityReactorInteraction.ActionType action)
    {
        GameObject root = new GameObject(title);
        root.transform.SetParent(transform,false);
        root.transform.position = position;
        root.transform.rotation = rotation;
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.size = size;
        root.AddComponent<GravityReactorInteraction>().Initialize(this,action);
    }

    private void UpdateCable()
    {
        if (ballastCable == null || ballast == null) return;
        ballastCable.SetPosition(0,ballast.position + new Vector3(0f,.32f,.05f));
        ballastCable.SetPosition(1,new Vector3(-4.1f,4.65f,49.58f));
        if(bridgeCable!=null && transferBridge!=null)
        {
            bridgeCable.SetPosition(0,new Vector3(-4.1f,4.65f,49.58f));
            bridgeCable.SetPosition(1,transferBridge.TransformPoint(new Vector3(-1.7f,0f,.06f)));
        }
        if(energyLines!=null && energyLines.Length>2 && transferBridge!=null)
        {
            energyLines[2].SetPosition(0,transferBridge.TransformPoint(new Vector3(-1.87f,.14f,-.21f)));
            energyLines[2].SetPosition(1,transferBridge.TransformPoint(new Vector3(1.87f,.14f,-.21f)));
        }
    }

    private LineRenderer CreateLine(string name,Material material,float width)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform,false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.startWidth = width;
        line.endWidth = width;
        line.numCapVertices = 3;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = material;
        return line;
    }

    private GameObject CreateBox(Transform parent,string name,Vector3 position,Vector3 size,Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent,false);
        box.transform.localPosition = position;
        box.transform.localScale = size;
        Renderer renderer = box.GetComponent<Renderer>();
        if (material != null) renderer.sharedMaterial = material;
        Destroy(box.GetComponent<Collider>());
        return box;
    }

    private void CreateText(Transform parent,string objectName,string value,Vector3 position,Quaternion rotation,int fontSize,float characterSize,Color color)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(parent,false);
        go.transform.localPosition = position;
        go.transform.localRotation = rotation;
        TextMesh text = go.AddComponent<TextMesh>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = fontSize;
        text.characterSize = characterSize;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = color;
        text.richText = false;
        gravityAlignedLabels.Add(go.transform);
    }

    private void ShowFeedback(string text)
    {
        feedback = text;
        feedbackUntil = Time.unscaledTime + 2.8f;
        sequence?.ObservatoryFeedbackChanged();
    }

    private void PlayFeedback(Vector3 position,float volume)
    {
        if (feedbackClip != null) AudioSource.PlayClipAtPoint(feedbackClip,position,volume);
    }

    private void SetLamp(Renderer renderer,Color color)
    {
        if (renderer == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetColor("_BaseColor",color);
        block.SetColor("_Color",color);
        block.SetColor("_EmissionColor",color * 1.7f);
        renderer.SetPropertyBlock(block);
    }

    private void SetEmission(Renderer renderer,Color color)
    {
        if (renderer == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        block.SetColor("_EmissionColor",color);
        renderer.SetPropertyBlock(block);
    }

    private void SetLine(LineRenderer line,bool active,Color color)
    {
        if (line == null) return;
        line.enabled = true;
        line.startColor = color * (active ? 1f : .32f);
        line.endColor = line.startColor;
        line.startWidth = active ? .06f : .026f;
        line.endWidth = line.startWidth;
    }
}
