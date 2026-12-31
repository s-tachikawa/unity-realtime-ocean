using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum OceanMode { HdrpWater, CustomShader }

[ExecuteAlways]
public class OceanModeSwitcher : MonoBehaviour
{
    [SerializeField] OceanMode mode = OceanMode.HdrpWater;
    [SerializeField] GameObject hdrpWater;
    [SerializeField] GameObject customWater;

    public void Bind(GameObject hdrp, GameObject custom)
    {
        hdrpWater = hdrp;
        customWater = custom;
        Apply();
    }

    void OnEnable() => Apply();

    void OnValidate()
    {
#if UNITY_EDITOR
        // OnValidate 中の SetActive は警告が出るため遅延実行する
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Apply(); };
#endif
    }

    void Update()
    {
        if (Application.isPlaying)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) mode = OceanMode.HdrpWater;
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) mode = OceanMode.CustomShader;
            }
#else
            if (Input.GetKeyDown(KeyCode.Alpha1)) mode = OceanMode.HdrpWater;
            if (Input.GetKeyDown(KeyCode.Alpha2)) mode = OceanMode.CustomShader;
#endif
        }
        Apply();
    }

    void Apply()
    {
        if (hdrpWater == null || customWater == null) return;
        bool useHdrp = mode == OceanMode.HdrpWater;
        if (hdrpWater.activeSelf != useHdrp) hdrpWater.SetActive(useHdrp);
        if (customWater.activeSelf == useHdrp) customWater.SetActive(!useHdrp);
    }
}
