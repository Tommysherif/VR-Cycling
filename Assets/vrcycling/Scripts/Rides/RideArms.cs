using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>First-person road bars and grip for free riding.</summary>
public sealed class RideArms : MonoBehaviour
{
    readonly List<SkinnedMeshRenderer> trackedHands = new List<SkinnedMeshRenderer>(2);

    public static void Attach(Transform rider)
    {
        // Authored in the rider's local metre space, after tyre height correction.
        // The bar tops sit at y=1.1045, z=0.381. The wrist and bar tape must turn
        // with the bars, independently of eye pose or tracked controller motion.
        // MountRider has attached just the cloned Body/base at this point.
        // Its original track bar is welded to the frame. Replace that mesh
        // on the clone only, retaining the original renderer and material.
        var bicycle = rider.GetComponentInChildren<MeshFilter>();
        var frameModel = Resources.Load<GameObject>("RideArms/RoadFrame");
        var frame = frameModel ? frameModel.GetComponentInChildren<MeshFilter>() : null;
        var model = Resources.Load<GameObject>("RideArms/DropGrip");
        var finish = Resources.Load<Material>("RideArms/CyclingKit");
        var source = model ? model.GetComponentInChildren<MeshFilter>() : null;
        if (!bicycle || !frame || !frame.sharedMesh || !source || !source.sharedMesh || !finish)
        {
            Debug.LogWarning("Missing bicycle, RoadFrame, DropGrip or CyclingKit. Check Resources/RideArms.");
            return;
        }
        bicycle.sharedMesh = frame.sharedMesh;

        // A single posed mesh, shared material and no per-frame bone evaluation.
        // Do not project a disembodied arm silhouette onto the road.
        var grip = new GameObject("Cycling gloves and sleeves", typeof(MeshFilter), typeof(MeshRenderer));
        grip.transform.SetParent(rider, false);
        grip.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
        var renderer = grip.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = finish;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        grip.AddComponent<RideArms>();
    }

    public static void Detach(Transform rider)
    {
        if (!rider) return;
        var grip = rider.GetComponentInChildren<RideArms>(true);
        // OnDisable restores the tracked meshes immediately, before the next
        // menu becomes visible. The world still owns the grip's lifetime.
        if (grip) grip.gameObject.SetActive(false);
    }

    // Hand tracking can become active after the ride has begun. Hide just the
    // two XR Hands meshes (including inactive ones), leaving rays, interaction
    // components and controller input untouched. Only restore what we changed.
    void OnEnable()
    {
        var session = SessionManager.Instance;
        if (!session || !session.XROrigin) return;
        foreach (var hand in session.XROrigin.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var parent = hand.transform.parent;
            if (hand.forceRenderingOff || !parent) continue;
            bool left = hand.name == "LeftHand" && parent.name == "Left Hand Interaction Visual";
            bool right = hand.name == "RightHand" && parent.name == "Right Hand Interaction Visual";
            if (!left && !right) continue;
            trackedHands.Add(hand);
            hand.forceRenderingOff = true;
        }
    }

    void OnDisable()
    {
        foreach (var hand in trackedHands)
            if (hand) hand.forceRenderingOff = false;
        trackedHands.Clear();
    }
}
