using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.Video;
using UnityEngine.XR;
using UnityEngine.XR.Management;

// Runs route selection and riding in the main scene. Device connections stay
// alive between rides, and simulated readings are only ever displayed.
[DefaultExecutionOrder(400)]
public sealed class RideLauncher : MonoBehaviour
{
    public enum Page { Choose, Loading, Riding }
    public Page State { get; private set; }
    public RideWorld World { get; private set; }
    public RideMotion Motion { get; private set; }
    public Camera View { get; private set; }
    public RideMenu Menu { get; private set; }
    public bool UsingBike { get; private set; }
    public int Selected { get; private set; }
    // Only the desktop display owns synthetic readings. A missing or stale
    // Polar reading in bike mode stays blank, even after a simulated ride.
    RideSimulatedPulse simulated;
    public int? DisplayBpm
    {
        get
        {
            if(!UsingBike) return simulated?.Bpm;
            var data=DataManager.Instance;
            if(!data || !data.HasFreshHeartRate || !DataManager.IsFinite(data.currentHeartRate)) return null;
            return Mathf.RoundToInt(data.currentHeartRate);
        }
    }
    [SerializeField] Material bicycleFinish;
    SessionManager session;
    Transform rider, model;
    Camera head;
    Transform rig;
    Pose priorRig;
    Vector3? priorMenuPosition;
    bool headsetView;
    readonly List<Behaviour> hidden=new List<Behaviour>();
    readonly List<Camera> cameras=new List<Camera>();
    RideLighting lighting;
    float far,near;
    CameraClearFlags clearFlags;
    bool mounted, suspendedXR, backHeld, primaryHeld;
    float nextRefresh;

    void Start()
    {
        session=GetComponent<SessionManager>();
        head=Camera.main;
        foreach(var bike in FindObjectsOfType<BicycleAI>())
            if(bike.GetAIType()==AIType.Player) { model=bike.transform.Find("Body/base"); break; }
        if(!model || !head || !session || !session.XROrigin)
        {
            Debug.LogError("Free ride requires the original player bicycle, XR rig and camera.");
            enabled=false;
            return;
        }
        Menu=new RideMenu(this);
        ShowRoutes();
    }

    void Update()
    {
        if(State==Page.Loading) return;
        var rightHand=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool press=rightHand.TryGetFeatureValue(CommonUsages.secondaryButton,out bool down) && down;
        bool primary=rightHand.TryGetFeatureValue(CommonUsages.primaryButton,out bool upper) && upper;
        bool toggle=Input.GetKeyDown(KeyCode.Tab) || (headsetView && primary && !primaryHeld);
        primaryHeld=primary;
        bool back=press && !backHeld || Input.GetKeyDown(KeyCode.Escape);
        backHeld=press;
        if(State==Page.Choose)
        {
            PositionMenu();
            if(Input.GetKeyDown(KeyCode.LeftArrow)) Select((Selected+4)%5);
            if(Input.GetKeyDown(KeyCode.RightArrow)) Select((Selected+1)%5);
            for(int i=0;i<5;i++) if(Input.GetKeyDown(KeyCode.Alpha1+i)) Select(i);
            if(Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Begin(false);
            else if(Input.GetKeyDown(KeyCode.V)) Begin(true);
            return;
        }
        if(back) { ShowRoutes(); return; }
        if(toggle) Menu.ToggleInstruments();
        if(UsingBike && Input.GetKeyDown(KeyCode.B)) ConnectBike();
        if(UsingBike && Input.GetKeyDown(KeyCode.H)) ConnectHeart();
        bool pedalling=false;
        if(UsingBike)
        {
            var data=DataManager.Instance;
            Motion.ReadBike(Time.unscaledDeltaTime,data && data.HasFreshBikeData,data ? data.CurrentSpeedKph : 0);
        }
        else
        {
            var keys=UnityEngine.InputSystem.Keyboard.current;
            float turn=(keys?.rightArrowKey.isPressed==true?1:0)-(keys?.leftArrowKey.isPressed==true?1:0);
            bool braking=keys?.downArrowKey.isPressed==true;
            pedalling=keys?.upArrowKey.isPressed==true && !braking;
            Motion.Pedal(Time.unscaledDeltaTime,pedalling,braking,turn,World.Width);
        }
        Place();
        simulated?.Step(Time.unscaledDeltaTime,Motion.Speed,pedalling,(rider.localRotation*Vector3.forward).y);
        if(Time.unscaledTime>=nextRefresh) { Menu.Refresh(); nextRefresh=Time.unscaledTime+.1f; }
    }

    void Place()
    {
        float s=Motion.Along(World.Length);
        World.UpdateScenery(s);
        rider.localPosition=World.Point(s,Motion.Offset);
        rider.localRotation=World.Frame(s)*Quaternion.Euler(0,Motion.Steering,-Motion.Steering*.22f);
    }

    public void Select(int index)
    {
        if(State!=Page.Choose || index<0 || index>=5) return;
        Selected=index;
        Menu.Select(index);
    }
    public void Begin(bool bike)
    {
        if(State!=Page.Choose) return;
        State=Page.Loading;
        UsingBike=bike;
        Menu.Busy();
        StartCoroutine(LoadRoute());
    }

    IEnumerator LoadRoute()
    {
        yield return null;
        var steps=PrepareRoute();
        while(true)
        {
            bool next;
            try { next=steps.MoveNext(); }
            catch(Exception e)
            {
                Debug.LogException(e);
                ShowRoutes();
                Menu.Error();
                yield break;
            }
            if(!next) yield break;
            yield return steps.Current;
        }
    }

    IEnumerator PrepareRoute()
    {
        World=new RideWorld((RideRoute)Selected);
        lighting=new RideLighting(World.Route);
        yield return null;
        var stages=World.BuildStages();
        while(stages.MoveNext()) yield return null;
        if(RideLighting.HeadsetQuality && World.Route!=RideRoute.Harbour)
        {
            var warm=WarmOutdoorViews();
            try { while(warm.MoveNext()) yield return null; }
            finally { warm.Dispose(); }
        }
        RestoreMenuPose();
        MountRider();
    }

    // Trees, billboards, grass and scanned rocks use different shader variants.
    // Render a few small, hidden views while the loading screen is still up.
    // Never move the XR origin, output to a headset eye or touch the bike clock.
    IEnumerator<object> WarmOutdoorViews()
    {
        var probe=new GameObject("Outdoor material warm-up").AddComponent<Camera>();
        probe.enabled=false;
        probe.transform.SetParent(World.Root,false);
        probe.stereoTargetEye=StereoTargetEyeMask.None;
        probe.fieldOfView=100;
        probe.farClipPlane=RideLighting.Sightline(World.Route);
        probe.clearFlags=CameraClearFlags.Skybox;
        probe.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        var output=RenderTexture.GetTemporary(288,288,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,2);
        var prior=RenderTexture.active;
        try
        {
            probe.targetTexture=output;
            float[] samples={.26f,.53f,.82f,0};
            foreach(float fraction in samples)
            {
                float s=World.Length*fraction;
                World.UpdateScenery(s);
                probe.transform.SetLocalPositionAndRotation(World.Point(s,0,1.54f),World.Frame(s));
                probe.Render();
                RenderTexture.active=prior;
                yield return null;
            }
        }
        finally
        {
            probe.targetTexture=null;
            RenderTexture.active=prior;
            RenderTexture.ReleaseTemporary(output);
            Destroy(probe.gameObject);
        }
    }

    void MountRider()
    {
        rider=new GameObject("Cyclist").transform;
        rider.SetParent(World.Root,false);
        var bike=Instantiate(model,rider,false);
        // Keep the authored scale and local orientation, but measure the
        // tyre contact plane rather than assuming a fixed ground height.
        float bottom=float.PositiveInfinity;
        foreach(var r in bike.GetComponentsInChildren<Renderer>())
        {
            if(bicycleFinish) r.sharedMaterial=bicycleFinish;
            bottom=Mathf.Min(bottom,r.bounds.min.y);
        }
        if(!float.IsInfinity(bottom)) bike.localPosition+=Vector3.up*(rider.position.y-bottom+.006f);
        RideArms.Attach(rider);
        // Start in the left lane on marked roads, away from the centre paint.
        Motion=new RideMotion(World.Route==RideRoute.Forest ? 0 : -World.Width*.52f);
        simulated=UsingBike ? null : new RideSimulatedPulse();
        Place();

        headsetView=UsingBike && XRSettings.isDeviceActive;
        if(UsingBike)
        {
            var origin=session.XROrigin.GetComponentInChildren<Unity.XR.CoreUtils.XROrigin>();
            if(origin && origin.transform!=session.XROrigin.transform)
            {
                rig=origin.transform;
                priorRig=new Pose(rig.localPosition,rig.localRotation);
                rig.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            }
            var anchor=new GameObject("Seated XR mount").transform;
            anchor.SetParent(rider,false);
            anchor.localPosition=new Vector3(0,.25f,-.15f);
            session.MoveToPose(session.XROrigin.transform,anchor,true);
            mounted=true;
        }
        if(headsetView)
        {
            View=head;
            near=head.nearClipPlane; far=head.farClipPlane; clearFlags=head.clearFlags;
        }
        else
        {
            var manager=XRGeneralSettings.Instance?.Manager;
            if(!UsingBike && XRSettings.isDeviceActive && manager!=null && manager.activeLoader!=null)
            {
                manager.StopSubsystems();
                suspendedXR=true;
            }
            foreach(var cam in Camera.allCameras) { cameras.Add(cam); cam.enabled=false; }
            View=new GameObject("Cycling camera").AddComponent<Camera>();
            View.tag="MainCamera";
            View.stereoTargetEye=StereoTargetEyeMask.None;
            View.transform.SetParent(rider,false);
            // A lower riding position keeps both drops in the field of view.
            // The tracked XR camera always uses the headset pose.
            View.transform.localPosition=new Vector3(0,1.483f,-.211f);
            View.transform.localRotation=Quaternion.Euler(9,0,0);
            View.fieldOfView=74;
            View.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        }
        View.nearClipPlane=.035f;
        View.farClipPlane=RideLighting.Sightline(World.Route);
        View.clearFlags=CameraClearFlags.Skybox;
        State=Page.Riding;
        Menu.Attach(View,headsetView);
        Menu.Ride();
        nextRefresh=0;
    }

    public void ConnectBike()
    {
        if(State==Page.Riding && UsingBike && WebSocketClient.Instance) WebSocketClient.Instance.ConnectBike();
    }
    public void ConnectHeart()
    {
        if(State!=Page.Riding || !UsingBike || !WebSocketClient.Instance) return;
        var hr=WebSocketClient.Instance.GetComponent<HeartRateMonitor_UI>();
        if(hr && !hr.connected) hr.BeginConnection();
    }

    public void ShowRoutes()
    {
        ReleaseRoute();
        State=Page.Choose;
        if(hidden.Count==0)
        {
            // Keep XR input and EventSystem active for tracked pointer and mouse.
            foreach(var canvas in FindObjectsOfType<Canvas>())
            {
                if(!canvas.isRootCanvas || canvas==Menu.Canvas) continue;
                foreach(var ray in canvas.GetComponentsInChildren<BaseRaycaster>(true)) Hide(ray);
                Hide(canvas);
            }
            foreach(var video in FindObjectsOfType<VideoPlayer>())
                if(video.isPlaying || video.isPrepared || video.playOnAwake) video.Pause();
            // Retain tracked hands, camera pose and pointer input, but prevent
            // gravity, teleportation or stick locomotion moving the seated rig.
            foreach(var provider in session.XROrigin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.LocomotionProvider>(true))
                Hide(provider);
        }
        PositionMenu();
        Menu.Choose();
        Select(Selected);
    }

    void PositionMenu()
    {
        // Put the headset menu clear of the scene's own objects and colliders.
        if(XRSettings.isDeviceActive && !priorMenuPosition.HasValue)
        {
            var wrapper=session.XROrigin.transform;
            priorMenuPosition=wrapper.position;
            wrapper.position+=Vector3.up*750;
        }
        else if(!XRSettings.isDeviceActive) RestoreMenuPose();
        Menu.Attach(head,XRSettings.isDeviceActive);
    }
    void RestoreMenuPose()
    {
        if(!priorMenuPosition.HasValue) return;
        session.XROrigin.transform.position=priorMenuPosition.Value;
        priorMenuPosition=null;
    }

    void Hide(Behaviour item)
    {
        if(!item || !item.enabled) return;
        item.enabled=false;
        hidden.Add(item);
    }
    void ReleaseRoute()
    {
        RideArms.Detach(rider);
        if(mounted)
        {
            if(headsetView) { head.nearClipPlane=near; head.farClipPlane=far; head.clearFlags=clearFlags; }
            session.SetUndecidedMode();
            if(rig) rig.SetLocalPositionAndRotation(priorRig.position,priorRig.rotation);
            rig=null;
            mounted=false;
        }
        if(suspendedXR)
        {
            XRGeneralSettings.Instance.Manager.StartSubsystems();
            suspendedXR=false;
        }
        foreach(var cam in cameras) if(cam) cam.enabled=true;
        cameras.Clear();
        View=null;
        World?.Dispose(); World=null;
        lighting?.Dispose(); lighting=null;
        Motion=null;
        simulated=null;
    }
    void OnDestroy()
    {
        RideArms.Detach(rider);
        Menu?.Dispose();
        if(World==null) return;
        World.Dispose();
        lighting?.Dispose();
        if(suspendedXR && XRGeneralSettings.Instance && XRGeneralSettings.Instance.Manager &&
            XRGeneralSettings.Instance.Manager.activeLoader!=null) XRGeneralSettings.Instance.Manager.StartSubsystems();
    }
}
