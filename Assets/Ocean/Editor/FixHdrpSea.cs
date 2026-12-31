using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// HDRP水に切り取りメッシュを渡し、一時カメラで両モードを撮る（ネム）
public static class FixHdrpSea
{
    public static void Fix()
    {
        var log = new StringBuilder();
        var scenePath = "Assets/Ocean/Scenes/OceanCompare.unity";
        EditorSceneManager.OpenScene(scenePath);
        var root = GameObject.Find("OceanRoot");
        var hdrp = root.transform.Find("HDRP_Water");
        var water = hdrp.GetComponent<WaterSurface>();
        var seaMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Ocean/Meshes/CustomSeaClipped.asset");
        log.AppendLine("seaMesh=" + (seaMesh != null));

        var so = new SerializedObject(water);
        var it = so.GetIterator();
        bool meshSet = false;
        while (it.NextVisible(true))
        {
            log.AppendLine("prop " + it.propertyPath + " type=" + it.propertyType);
            if (it.propertyType == SerializedPropertyType.ObjectReference &&
                it.propertyPath.ToLower().Contains("mesh"))
            {
                it.objectReferenceValue = seaMesh;
                meshSet = true;
                log.AppendLine("  -> set mesh");
            }
            if (it.propertyPath.ToLower().Contains("wind") && it.propertyType == SerializedPropertyType.Float)
            {
                log.AppendLine("  wind float=" + it.floatValue);
                it.floatValue = 30f;
            }
        }
        so.ApplyModifiedProperties();
        log.AppendLine("meshSet=" + meshSet);

        if (!meshSet)
        {
            // fallback: quad sized to beach bounds
            var gt = typeof(WaterSurface).GetField("geometryType");
            gt.SetValue(water, System.Enum.Parse(gt.FieldType, "Quad"));
            var so2 = new SerializedObject(water);
            var rep = so2.FindProperty("repetitionSize");
            if (rep != null) { rep.floatValue = 290f; so2.ApplyModifiedProperties(); }
            log.AppendLine("fallback quad repetition=" + (rep != null ? rep.floatValue.ToString() : "null"));
        }

        // temporary overview capture, camera restored before save
        var camObj = GameObject.Find("Main Camera");
        var cam = camObj.GetComponent<Camera>();
        var savedPos = camObj.transform.position;
        var savedRot = camObj.transform.rotation;
        camObj.transform.position = new Vector3(190f, 160f, -110f);
        camObj.transform.LookAt(new Vector3(20f, 0f, 86f));

        var custom = root.transform.Find("Custom_Water").gameObject;
        Capture(cam, hdrp.gameObject, custom, @"D:\NemuWorkspace\outbox\unity_realtime_ocean\overview_hdrp.png");
        Capture(cam, custom, hdrp.gameObject, @"D:\NemuWorkspace\outbox\unity_realtime_ocean\overview_custom.png");
        hdrp.gameObject.SetActive(true);
        custom.SetActive(false);

        camObj.transform.position = savedPos;
        camObj.transform.rotation = savedRot;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
        AssetDatabase.SaveAssets();
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\fix_hdrp_sea.log.txt", log.ToString());
    }

    static void Capture(Camera cam, GameObject on, GameObject off, string path)
    {
        on.SetActive(true);
        off.SetActive(false);
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
    }
}
