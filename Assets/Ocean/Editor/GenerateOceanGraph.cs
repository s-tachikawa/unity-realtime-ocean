using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// OceanCustom.shadergraph を HDRPLit サンプルを土台にリフレクションで生成する（ネム）
public static class GenerateOceanGraph
{
    static StringBuilder Log;
    static Type FindType(string full)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType(full);
            if (t != null) return t;
        }
        throw new Exception("type not found " + full);
    }
    static object Get(object o, string name)
    {
        if (o == null) return null;
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (p != null) return p.GetValue(o);
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (f != null) return f.GetValue(o);
        }
        return null;
    }
    static void Set(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (f != null)
            {
                object v = value;
                if (f.FieldType.IsEnum && value is int) v = Enum.ToObject(f.FieldType, value);
                f.SetValue(o, v);
                return;
            }
            var p = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (p != null && p.SetMethod != null) { p.SetValue(o, value); return; }
        }
        throw new Exception("set failed " + o.GetType().Name + "." + name);
    }
    static object Call(object o, string name, params object[] args)
    {
        var m = o.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .First(x => x.Name == name && x.GetParameters().Length == args.Length && !x.IsGenericMethod);
        return m.Invoke(o, args);
    }
    static object Deref(object o) => Get(o, "value") ?? o;
    static List<object> ListOf(object enumerable)
    {
        var l = new List<object>();
        if (enumerable is IEnumerable e) foreach (var x in e) l.Add(x);
        return l;
    }

    public static void Generate()
    {
        Log = new StringBuilder();
        try { GenerateInner(); }
        catch (Exception e) { Log.AppendLine("EXC " + e); Debug.LogError(e); }
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\generate_graph.log.txt", Log.ToString());
        Debug.Log("[GenerateOceanGraph] done");
    }

    static void GenerateInner()
    {
        string pc = @"D:\NemuWorkspace\projects\unity_realtime_ocean\Library\PackageCache";
        string file = Directory.GetFiles(pc, "HDRPLit.shadergraph", SearchOption.AllDirectories).First();
        string json = File.ReadAllText(file);
        var graphType = FindType("UnityEditor.ShaderGraph.GraphData");
        var multiJson = FindType("UnityEditor.ShaderGraph.Serialization.MultiJson");
        object graph = Activator.CreateInstance(graphType, true);
        multiJson.GetMethods().First(m => m.Name == "Deserialize")
            .MakeGenericMethod(graphType).Invoke(null, new object[] { graph, json, null, false });
        Call(graph, "OnEnable");
        Log.AppendLine("loaded template");

        // --- strip edges / non-block nodes / inputs ---
        var edges = ListOf(Get(graph, "edges"));
        if (edges.Count > 0)
        {
            var arr = Array.CreateInstance(edges[0].GetType(), edges.Count);
            for (int i = 0; i < edges.Count; i++) arr.SetValue(edges[i], i);
            Call(graph, "RemoveEdges", arr);
        }
        Log.AppendLine("edges removed " + edges.Count);

        var blockType = FindType("UnityEditor.ShaderGraph.BlockNode");
        var nodes = ListOf(Get(graph, "m_Nodes")).Select(Deref).ToList();
        int removed = 0;
        foreach (var n in nodes)
        {
            if (n.GetType() == blockType) continue;
            Call(graph, "RemoveNode", n);
            removed++;
        }
        Log.AppendLine("nodes removed " + removed);

        foreach (string listName in new[] { "properties", "keywords" })
        {
            foreach (var input in ListOf(Get(graph, listName)))
                Call(graph, "RemoveGraphInput", input);
        }
        foreach (string field in new[] { "m_GroupDatas", "m_StickyNoteDatas", "m_CategoryData" })
        {
            var list = Get(graph, field) as IList;
            list?.Clear();
        }
        Log.AppendLine("inputs/groups cleared");

        // --- target settings ---
        var target = ListOf(Get(graph, "activeTargets"))[0];
        foreach (var d in ListOf(Get(target, "m_Datas")))
        {
            var data = Deref(d);
            string tn = data.GetType().Name;
            if (tn == "SystemData")
            {
                Set(data, "m_SurfaceType", 1); // Transparent (assumed; verified by log below)
                Log.AppendLine("surfaceType now " + Get(data, "m_SurfaceType"));
                Set(data, "m_AlphaTest", false);
                Set(data, "m_ZWrite", false);
            }
            if (tn == "LightingData")
            {
                Set(data, "m_BlendPreserveSpecular", false);
                Set(data, "m_ReceiveSSRTransparent", false);
            }
            if (tn == "HDLitData") Set(data, "m_RefractionModel", 0); Log.AppendLine("refractionModel set 1");
        }

        // --- properties ---
        var propNodes = new Dictionary<string, object>();
        void AddProperty(string typeName, string refName, object value)
        {
            var t = FindType(typeName);
            object prop = Activator.CreateInstance(t, true);
            Set(prop, "m_Name", refName.TrimStart('_'));
            Set(prop, "m_OverrideReferenceName", refName);
            Set(prop, "m_DefaultReferenceName", refName);
            Set(prop, "m_GeneratePropertyBlock", true);
            Set(prop, "m_Value", value);
            int index = ListOf(Get(graph, "properties")).Count;
            Call(graph, "AddGraphInput", prop, index);
            // property node
            var pnType = FindType("UnityEditor.ShaderGraph.PropertyNode");
            object pn = Activator.CreateInstance(pnType, true);
            var jsonRefType = FindType("UnityEditor.ShaderGraph.Serialization.JsonRef`1")
                .MakeGenericType(FindType("UnityEditor.ShaderGraph.Internal.AbstractShaderProperty"));
            object jsonRef = Activator.CreateInstance(jsonRefType);
            Set(jsonRef, "m_Value", prop);
            Set(jsonRef, "m_Id", Get(prop, "objectId"));
            Set(pn, "m_Property", jsonRef);
            Call(graph, "AddNode", pn);
            Log.AppendLine(refName + " property resolved=" + (Get(pn, "property") != null));
            var svt = FindType("UnityEditor.ShaderGraph.SlotValueType");
            var ste = FindType("UnityEditor.Graphing.SlotType");
            var scap = FindType("UnityEditor.ShaderGraph.ShaderStageCapability");
            var mslot = FindType("UnityEditor.ShaderGraph.MaterialSlot");
            var cs = mslot.GetMethods(BindingFlags.Public | BindingFlags.Static).First(m => m.Name == "CreateMaterialSlot");
            int vt = typeName.Contains("Color") ? 11 : 11; // Vector4 (color as float4)
            object slot = cs.Invoke(null, new object[] { Enum.ToObject(svt, vt), 0, refName, refName,
                Enum.ToObject(ste, 1), Vector4.zero, Enum.ToObject(scap, 3), false });
            Call(pn, "AddSlot", slot, false);
            propNodes[refName] = pn;
            Log.AppendLine("property " + refName + " node slots=" + ListOf(Get(pn, "m_Slots")).Count);
        }
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_Wave0", new Vector4(250, 14, 0.16f, 1));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_Wave1", new Vector4(285, 9, 0.11f, 1));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_Wave2", new Vector4(225, 5.5f, 0.08f, 1));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_Wave3", new Vector4(305, 3.2f, 0.05f, 1));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_WaveGlobal", new Vector4(1, 0.6f, 1, 0));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_DepthParams", new Vector4(3, 0.25f, 0.97f, 0.93f));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_DetailParams", new Vector4(0.12f, 1.6f, 0.45f, 120));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_FoamParams", new Vector4(0.25f, 0.6f, 3, 0));
        Color deep, shallow;
        ColorUtility.TryParseHtmlString("#063a5e", out deep);
        ColorUtility.TryParseHtmlString("#2e9db8", out shallow);
        AddProperty("UnityEditor.ShaderGraph.Internal.ColorShaderProperty", "_DeepColor", deep);
        AddProperty("UnityEditor.ShaderGraph.Internal.ColorShaderProperty", "_ShallowColor", shallow);
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_TuneParams", new Vector4(3, 1, 1, 1));
        Color spec; ColorUtility.TryParseHtmlString("#cfe8ff", out spec);
        AddProperty("UnityEditor.ShaderGraph.Internal.ColorShaderProperty", "_SpecularColor", spec);
        Color foamC; ColorUtility.TryParseHtmlString("#e8f2f2", out foamC);
        AddProperty("UnityEditor.ShaderGraph.Internal.ColorShaderProperty", "_FoamColor", foamC);
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_CausticParams", new Vector4(0.35f, 0.55f, 0.6f, 6f));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_RefractParams", new Vector4(1f, 1.333f, 4f, 0f));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector4ShaderProperty", "_AbsorbParams", new Vector4(0.45f, 0.09f, 0.11f, 0.8f));
        AddProperty("UnityEditor.ShaderGraph.Internal.Vector1ShaderProperty", "_OceanTime", 0f);

        // --- helper nodes ---
        object AddNode(string typeName, Action<object> configure = null)
        {
            var t = FindType("UnityEditor.ShaderGraph." + typeName);
            object node = Activator.CreateInstance(t, true);
            configure?.Invoke(node);
            Call(graph, "AddNode", node);
            return node;
        }
        var posOS = AddNode("PositionNode", n => Set(n, "m_Space", 0));       // Object
        var posWS = AddNode("PositionNode", n => Set(n, "m_Space", 4));       // AbsoluteWorld
        var time = AddNode("TimeNode");
        var screenPos = AddNode("ScreenPositionNode", n => Set(n, "m_ScreenSpaceType", 1)); // Raw
        var sceneDepth = AddNode("SceneDepthNode", n => Set(n, "m_DepthSamplingMode", 2));  // Eye
        var viewDir = AddNode("ViewDirectionNode", n => Set(n, "m_Space", 2)); // World
        var sceneColorR = AddNode("SceneColorNode");
        var sceneDepthR = AddNode("SceneDepthNode", n => Set(n, "m_DepthSamplingMode", 2));
        var sceneColorS = AddNode("SceneColorNode");
        var transform = AddNode("TransformNode", n =>
        {
            var convType = Get(n, "m_Conversion").GetType();
            object conv = Activator.CreateInstance(convType);
            Set(conv, "from", 2); // World
            Set(conv, "to", 3);   // Tangent
            Set(n, "m_Conversion", conv);
            Set(n, "m_ConversionType", 2); // Direction (assumed)
        });

        // --- custom function nodes ---
        string hlslGuid = AssetDatabase.AssetPathToGUID("Assets/Ocean/Shaders/GerstnerWaves.hlsl");
        Log.AppendLine("hlsl guid=" + hlslGuid);
        var slotValueType = FindType("UnityEditor.ShaderGraph.SlotValueType");
        var slotTypeEnum = FindType("UnityEditor.Graphing.SlotType");
        var stageCap = FindType("UnityEditor.ShaderGraph.ShaderStageCapability");
        var materialSlot = FindType("UnityEditor.ShaderGraph.MaterialSlot");
        var createSlot = materialSlot.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .First(m => m.Name == "CreateMaterialSlot");

        object CustomFunction(string funcName, (string name, int valueType, bool output)[] ports, int stage)
        {
            var t = FindType("UnityEditor.ShaderGraph.CustomFunctionNode");
            object node = Activator.CreateInstance(t, true);
            Set(node, "m_SourceType", 0); // File
            Set(node, "m_FunctionName", funcName);
            Set(node, "m_FunctionSource", hlslGuid);
            Call(graph, "AddNode", node);
            int id = 0;
            foreach (var port in ports)
            {
                object slot = createSlot.Invoke(null, new object[] {
                    Enum.ToObject(slotValueType, port.valueType), id, port.name, port.name,
                    Enum.ToObject(slotTypeEnum, port.output ? 1 : 0),
                    Vector4.zero, Enum.ToObject(stageCap, stage), false });
                Call(node, "AddSlot", slot, false);
                id++;
            }
            Log.AppendLine("custom function " + funcName + " ports=" + ports.Length);
            return node;
        }
        // SlotValueType: Vector4=11 Vector3=12 Vector1=14
        var oceanVertex = CustomFunction("OceanVertex", new[] {
            ("PositionOS", 12, false), ("PositionWS", 12, false), ("Time", 14, false),
            ("Wave0", 11, false), ("Wave1", 11, false), ("Wave2", 11, false), ("Wave3", 11, false),
            ("WaveGlobal", 11, false),
            ("OutPositionOS", 12, true), ("OutNormalOS", 12, true) }, 1); // Vertex stage
        var oceanSurface = CustomFunction("OceanSurface", new[] {
            ("PositionWS", 12, false), ("ScreenPositionRaw", 11, false), ("SceneEyeDepth", 14, false),
            ("ViewDirWS", 12, false), ("Time", 14, false),
            ("Wave0", 11, false), ("Wave1", 11, false), ("Wave2", 11, false), ("Wave3", 11, false),
            ("WaveGlobal", 11, false), ("DeepColor", 11, false), ("ShallowColor", 11, false),
            ("DepthParams", 11, false), ("DetailParams", 11, false), ("FoamParams", 11, false),
            ("TuneParams", 11, false), ("SpecularColor", 11, false), ("FoamColor", 11, false), ("CausticParams", 11, false),
            ("RefractedColor", 12, false), ("RefractedEyeDepth", 14, false), ("StraightColor", 12, false),
            ("RefractParams", 11, false), ("AbsorbParams", 11, false),
            ("BaseColor", 12, true), ("NormalWS", 12, true), ("Smoothness", 14, true), ("Alpha", 14, true), ("Thickness", 14, true), ("SpecularOut", 12, true), ("EmissionOut", 12, true) }, 2); // Fragment

        // --- connect ---
        var slotRefType = FindType("UnityEditor.Graphing.SlotReference");
        void Connect(object fromNode, int fromSlot, object toNode, int toSlot)
        {
            object a = Activator.CreateInstance(slotRefType, fromNode, fromSlot);
            object b = Activator.CreateInstance(slotRefType, toNode, toSlot);
            var edge = Call(graph, "Connect", a, b);
            Log.AppendLine("connect " + fromNode.GetType().Name + ":" + fromSlot + " -> " + toNode.GetType().Name + ":" + toSlot + " edge=" + (edge != null));
        }
        // OceanVertex inputs 0..7, outputs 8,9
        Connect(posOS, 0, oceanVertex, 0);
        Connect(posWS, 0, oceanVertex, 1);
        Connect(propNodes["_OceanTime"], 0, oceanVertex, 2);
        Connect(propNodes["_Wave0"], 0, oceanVertex, 3);
        Connect(propNodes["_Wave1"], 0, oceanVertex, 4);
        Connect(propNodes["_Wave2"], 0, oceanVertex, 5);
        Connect(propNodes["_Wave3"], 0, oceanVertex, 6);
        Connect(propNodes["_WaveGlobal"], 0, oceanVertex, 7);
        // OceanSurface inputs 0..14, outputs 15..18
        Connect(posWS, 0, oceanSurface, 0);
        Connect(screenPos, 0, oceanSurface, 1);
        Connect(sceneDepth, 1, oceanSurface, 2);
        Connect(viewDir, 0, oceanSurface, 3);
        Connect(propNodes["_OceanTime"], 0, oceanSurface, 4);
        Connect(propNodes["_Wave0"], 0, oceanSurface, 5);
        Connect(propNodes["_Wave1"], 0, oceanSurface, 6);
        Connect(propNodes["_Wave2"], 0, oceanSurface, 7);
        Connect(propNodes["_Wave3"], 0, oceanSurface, 8);
        Connect(propNodes["_WaveGlobal"], 0, oceanSurface, 9);
        Connect(propNodes["_DeepColor"], 0, oceanSurface, 10);
        Connect(propNodes["_ShallowColor"], 0, oceanSurface, 11);
        Connect(propNodes["_DepthParams"], 0, oceanSurface, 12);
        Connect(propNodes["_DetailParams"], 0, oceanSurface, 13);
        Connect(propNodes["_FoamParams"], 0, oceanSurface, 14);
        Connect(propNodes["_TuneParams"], 0, oceanSurface, 15);
        Connect(propNodes["_SpecularColor"], 0, oceanSurface, 16);
        Connect(propNodes["_FoamColor"], 0, oceanSurface, 17);
        Connect(propNodes["_CausticParams"], 0, oceanSurface, 18);
        // OceanRefractUV
        var refractUV = CustomFunction("OceanRefractUV", new[] {
            ("PositionWS", 12, false), ("ScreenPositionRaw", 11, false), ("SceneEyeDepth", 14, false),
            ("ViewDirWS", 12, false), ("Time", 14, false),
            ("Wave0", 11, false), ("Wave1", 11, false), ("Wave2", 11, false), ("Wave3", 11, false),
            ("WaveGlobal", 11, false), ("DetailParams", 11, false), ("RefractParams", 11, false), ("CausticParams", 11, false),
            ("UV", 11, true) }, 2);
        Connect(posWS, 0, refractUV, 0);
        Connect(screenPos, 0, refractUV, 1);
        Connect(sceneDepth, 1, refractUV, 2);
        Connect(viewDir, 0, refractUV, 3);
        Connect(propNodes["_OceanTime"], 0, refractUV, 4);
        Connect(propNodes["_Wave0"], 0, refractUV, 5);
        Connect(propNodes["_Wave1"], 0, refractUV, 6);
        Connect(propNodes["_Wave2"], 0, refractUV, 7);
        Connect(propNodes["_Wave3"], 0, refractUV, 8);
        Connect(propNodes["_WaveGlobal"], 0, refractUV, 9);
        Connect(propNodes["_DetailParams"], 0, refractUV, 10);
        Connect(propNodes["_RefractParams"], 0, refractUV, 11);
        Connect(propNodes["_CausticParams"], 0, refractUV, 12);
        Connect(refractUV, 13, sceneColorR, 0);
        Connect(refractUV, 13, sceneDepthR, 0);
        Connect(sceneColorR, 1, oceanSurface, 19);
        Connect(sceneDepthR, 1, oceanSurface, 20);
        Connect(sceneColorS, 1, oceanSurface, 21);
        Connect(propNodes["_RefractParams"], 0, oceanSurface, 22);
        Connect(propNodes["_AbsorbParams"], 0, oceanSurface, 23);
        // NormalWS -> Transform -> NormalTS block
        Connect(oceanSurface, 25, transform, 0);

        // blocks
        var blocks = new Dictionary<string, object>();
        foreach (string ctxName in new[] { "vertexContext", "fragmentContext" })
        {
            var ctx = Get(graph, ctxName);
            foreach (var blockRef in ListOf(Get(ctx, "blocks")))
            {
                var block = Deref(blockRef);
                blocks[(string)Get(block, "serializedDescriptor")] = block;
            }
        }
        Log.AppendLine("blocks: " + string.Join(", ", blocks.Keys));
        File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\blocks_dump.log.txt", string.Join("\n", blocks.Keys));
        Connect(oceanVertex, 8, blocks["VertexDescription.Position"], 0);
        Connect(oceanVertex, 9, blocks["VertexDescription.Normal"], 0);
        Connect(oceanSurface, 24, blocks["SurfaceDescription.BaseColor"], 0);
        Connect(transform, 1, blocks["SurfaceDescription.NormalTS"], 0);
        Connect(oceanSurface, 26, blocks["SurfaceDescription.Smoothness"], 0);
        Connect(oceanSurface, 27, blocks["SurfaceDescription.Alpha"], 0);
        if (blocks.ContainsKey("SurfaceDescription.Occlusion"))
            Connect(oceanSurface, 28, blocks["SurfaceDescription.Occlusion"], 0);
        else Log.AppendLine("NO Occlusion block");
        if (blocks.ContainsKey("SurfaceDescription.SpecularColor"))
            Log.AppendLine("SpecularColor block intentionally unconnected");
        else Log.AppendLine("NO SpecularColor block");
        if (blocks.ContainsKey("SurfaceDescription.Emission"))
            Connect(oceanSurface, 30, blocks["SurfaceDescription.Emission"], 0);
        else Log.AppendLine("NO Emission block");

        // slot dump for debug
        try {
            var dump = new System.Text.StringBuilder();
            foreach (var n in new object[]{ sceneColorR, sceneDepthR, sceneDepth, screenPos })
            {
                dump.AppendLine(n.GetType().Name);
                var slots = Get(n, "m_Slots");
                foreach (var sl in ListOf(slots))
                {
                    var slot = Deref(sl);
                    foreach (var f in slot.GetType().GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance))
                        dump.AppendLine("  " + f.Name + "=" + f.GetValue(slot));
                    dump.AppendLine("  --");
                }
            }
            File.WriteAllText(@"D:\NemuWorkspace\outbox\unity_realtime_ocean\slot_dump.log.txt", dump.ToString());
        } catch (Exception e) { Log.AppendLine("slot dump fail " + e.Message); }

        // --- serialize ---
        try { Call(graph, "ValidateGraph"); } catch (Exception e) { Log.AppendLine("ValidateGraph fail " + e.InnerException?.Message); }
        string outJson = (string)multiJson.GetMethods().First(m => m.Name == "Serialize" && m.GetParameters().Length == 1)
            .Invoke(null, new object[] { graph });
        string outPath = "Assets/Ocean/Shaders/OceanCustom.shadergraph";
        File.WriteAllText(outPath, outJson);
        AssetDatabase.ImportAsset(outPath);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(outPath);
        Log.AppendLine("written " + outPath + " bytes=" + outJson.Length + " shader=" + (shader != null ? shader.name : "null"));
    }
}
