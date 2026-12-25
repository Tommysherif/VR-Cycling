using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

// Rebuild the menu photography from real 3D routes in a temporary empty scene.
[InitializeOnLoad]
public static class RideViewGenerator
{
    const string Key="Rides.Photo";
    static int index, frame;
    static Camera camera;
    static RideWorld route;
    static RideLighting light;
    static RideViewGenerator()
    {
        EditorApplication.update+=Tick;
    }
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Run from Unity -batchmode -executeMethod RideViewGenerator.Run.");
        RideTreeSetup.Prepare();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void Tick()
    {
        if(!SessionState.GetBool(Key,false) || !EditorApplication.isPlaying || Time.frameCount<3) return;
        try
        {
            if(frame++==0)
            {
                if(index>=5) { SessionState.SetBool(Key,false); EditorApplication.Exit(0); return; }
                route=new RideWorld((RideRoute)index);
                light=new RideLighting(route.Route);
                route.Build();
                camera=new GameObject("Preview camera").AddComponent<Camera>();
                camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
                camera.clearFlags=CameraClearFlags.Skybox;
                camera.nearClipPlane=.04f; camera.farClipPlane=RideLighting.Sightline(route.Route);
                camera.fieldOfView=68;
                camera.transform.position=route.Root.TransformPoint(route.Point(0,route.Route==RideRoute.Forest?0:-route.Width*.52f,1.55f));
                camera.transform.rotation=route.Frame(0)*Quaternion.Euler(2,0,0);
                Debug.Log($"[Routes] {route.Route}: {route.Length:F2} m, {route.Root.childCount} children.");
            }
            if(frame<6) return;
            string dir="Assets/Resources/RideViews";
            Directory.CreateDirectory(dir);
            var rt=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var prev=RenderTexture.active;
            camera.targetTexture=rt;
            camera.aspect=16f/9;
            camera.Render();
            RenderTexture.active=rt;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            tex.Apply();
            File.WriteAllBytes(dir+"/"+route.Route+".jpg",tex.EncodeToJPG(93));
            RenderTexture.active=prev;
            camera.targetTexture=null;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(tex);
            Object.Destroy(camera.gameObject);
            route.Dispose(); light.Dispose();
            frame=0;
            index++;
        }
        catch(Exception ex)
        {
            Debug.LogException(ex);
            SessionState.SetBool(Key,false);
            EditorApplication.Exit(1);
        }
    }
}
