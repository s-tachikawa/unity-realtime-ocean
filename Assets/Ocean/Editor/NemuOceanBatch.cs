using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// ネム用バッチ実行ブリッジ（自宅PC検証用）
public static class NemuOceanBatch
{
    const string ScenePath = "Assets/Ocean/Scenes/OceanCompare.unity";
    const string OutDir = @"../../outbox/unity_realtime_ocean";

    public static void RunSetupAndCapture()
    {
        bool ok = EditorApplication.ExecuteMenuItem("Tools/Ocean/Setup Comparison Scene");
        Debug.Log("[NemuBatch] setup menu executed=" + ok);
        CaptureBoth();
    }

    public static void CaptureBoth()
    {
        if (!File.Exists(ScenePath))
        {
            Debug.LogError("[NemuBatch] scene not found: " + ScenePath);
            return;
        }
        EditorSceneManager.OpenScene(ScenePath);
        var camGo = GameObject.Find("Main Camera");
        var root = GameObject.Find("OceanRoot");
        if (camGo == null || root == null)
        {
            Debug.LogError("[NemuBatch] camera or OceanRoot missing");
            return;
        }
        var cam = camGo.GetComponent<Camera>();
        var hdrp = root.transform.Find("HDRP_Water")?.gameObject;
        var custom = root.transform.Find("Custom_Water")?.gameObject;
        Directory.CreateDirectory(OutDir);
        Capture(cam, hdrp, custom, true, Path.Combine(OutDir, "capture_hdrp.png"));
        Capture(cam, hdrp, custom, false, Path.Combine(OutDir, "capture_custom.png"));
        Debug.Log("[NemuBatch] capture done");
    }

    public static void CaptureVideoBoth()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var cam = GameObject.Find("Main Camera").GetComponent<Camera>();
        var root = GameObject.Find("OceanRoot");
        var hdrp = root.transform.Find("HDRP_Water")?.gameObject;
        var custom = root.transform.Find("Custom_Water")?.gameObject;
        CaptureVideo(cam, hdrp, custom, true, Path.Combine(OutDir, "frames_hdrp"));
        CaptureVideo(cam, hdrp, custom, false, Path.Combine(OutDir, "frames_custom"));
        Debug.Log("[NemuBatch] video frames done");
    }

    public static void CaptureVideo4()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var cam = GameObject.Find("Main Camera").GetComponent<Camera>();
        var root = GameObject.Find("OceanRoot");
        var hdrp = root.transform.Find("HDRP_Water")?.gameObject;
        var custom = root.transform.Find("Custom_Water")?.gameObject;
        Vector3 farPos = cam.transform.position;
        Quaternion farRot = cam.transform.rotation;
        CaptureVideo(cam, hdrp, custom, true, Path.Combine(OutDir, "frames_hdrp_far"));
        CaptureVideo(cam, hdrp, custom, false, Path.Combine(OutDir, "frames_custom_far"));
        cam.transform.position = farPos + cam.transform.forward * 25f + Vector3.up * 12f;
        cam.transform.rotation = farRot;
        CaptureVideo(cam, hdrp, custom, true, Path.Combine(OutDir, "frames_hdrp_near"));
        CaptureVideo(cam, hdrp, custom, false, Path.Combine(OutDir, "frames_custom_near"));
        cam.transform.position = farPos;
        cam.transform.rotation = farRot;
        Debug.Log("[NemuBatch] video4 frames done");
    }

    public static void CaptureCustomNear()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var cam = GameObject.Find("Main Camera").GetComponent<Camera>();
        var root = GameObject.Find("OceanRoot");
        var hdrp = root.transform.Find("HDRP_Water")?.gameObject;
        var custom = root.transform.Find("Custom_Water")?.gameObject;
        cam.transform.position = cam.transform.position + cam.transform.forward * 25f + Vector3.up * 12f;
        CaptureVideo(cam, hdrp, custom, false, Path.Combine(OutDir, "frames_custom_near"));
        Debug.Log("[NemuBatch] custom near done");
    }

    static void CaptureVideo(Camera cam, GameObject hdrp, GameObject custom, bool useHdrp, string dir)
    {
        if (hdrp != null) hdrp.SetActive(useHdrp);
        if (custom != null) custom.SetActive(!useHdrp);
        Directory.CreateDirectory(dir);
        var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
        for (int w = 0; w < 60; w++) { cam.Render(); System.Threading.Thread.Sleep(33); }
        for (int i = 0; i < 300; i++)
        {
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) foreach (var m in r.sharedMaterials) if (m != null && m.HasProperty("_OceanTime")) m.SetFloat("_OceanTime", i / 30f);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, "frame_" + i.ToString("D3") + ".jpg"), tex.EncodeToJPG(88));
            System.Threading.Thread.Sleep(33);
        }
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        rt.Release();
    }

    static void Capture(Camera cam, GameObject hdrp, GameObject custom, bool useHdrp, string path)
    {
        if (hdrp != null) hdrp.SetActive(useHdrp);
        if (custom != null) custom.SetActive(!useHdrp);
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        for (int i = 0; i < 30; i++)
        {
            cam.Render();
            System.Threading.Thread.Sleep(50);
        }
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToJPG(88));
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("[NemuBatch] wrote " + path + " hdrp=" + useHdrp);
    }
}
