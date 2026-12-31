using UnityEditor;
public static class SetStartupScene
{
    public static void Set()
    {
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Ocean/Scenes/OceanCompare.unity", true) };
        AssetDatabase.SaveAssets();
    }
}
