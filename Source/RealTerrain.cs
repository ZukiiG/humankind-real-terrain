using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RealTerrain
{
    [BepInPlugin(Id, "Humankind Real Terrain", "1.0.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "local.humankind.realterrain";
        internal static bool Enabled;
        internal static float MaxZoom;
        internal static BepInEx.Logging.ManualLogSource Log;
        private ConfigEntry<bool> enabledSetting;
        private ConfigEntry<float> zoom;
        private ConfigEntry<KeyCode> menuKey;
        private bool menu, draftEnabled;
        private float draftZoom;
        private Rect window = new Rect(24, 100, 330, 185);

        private void Awake()
        {
            Log = Logger;
            enabledSetting = Config.Bind("Terrain", "Enabled", true, "Keep realistic terrain visible up to MaxRealZoom.");
            zoom = Config.Bind("Terrain", "MaxRealZoom", 1f,
                new ConfigDescription("Maximum normalized camera zoom for realistic terrain. 1 = all zoom levels.",
                    new AcceptableValueRange<float>(0f, 1f)));
            menuKey = Config.Bind("Menu", "Key", KeyCode.F11, "Open the Real Terrain settings window.");
            Sync();
            var harmony = new Harmony(Id);
            try
            {
                CameraAccess.Initialize();
                harmony.PatchAll(typeof(Plugin).Assembly);
                Logger.LogInfo("Real Terrain loaded. Press " + menuKey.Value + " for settings.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                Logger.LogError("Real Terrain could not initialize. Its patches have been removed. " + ex);
            }
        }

        private void Sync()
        {
            Enabled = enabledSetting.Value;
            MaxZoom = Math.Max(0f, Math.Min(1f, zoom.Value));
        }
        private void Update()
        {
            if (Input.GetKeyDown(menuKey.Value))
            {
                menu = !menu;
                if (menu) { draftEnabled = Enabled; draftZoom = MaxZoom; }
            }
        }
        private void OnGUI()
        {
            if (menu) window = GUI.Window(872044, window, DrawWindow, "Humankind Real Terrain");
        }
        private void DrawWindow(int id)
        {
            draftEnabled = GUI.Toggle(new Rect(15, 26, 295, 23), draftEnabled, " Use realistic terrain");
            GUI.Label(new Rect(15, 52, 295, 22), "Maximum zoom ratio: " + draftZoom.ToString("0.00"));
            draftZoom = GUI.HorizontalSlider(new Rect(15, 78, 295, 22), draftZoom, 0f, 1f);
            GUI.Label(new Rect(15, 98, 295, 22), "1.00 keeps real terrain at all zoom levels.");
            if (GUI.Button(new Rect(15, 126, 145, 26), "Apply and save"))
            {
                enabledSetting.Value = draftEnabled;
                zoom.Value = draftZoom;
                Sync();
                Config.Save();
            }
            if (GUI.Button(new Rect(168, 126, 145, 26), "Restore vanilla"))
            {
                draftEnabled = false;
                enabledSetting.Value = false;
                Sync();
                Config.Save();
            }
            if (GUI.Button(new Rect(15, 156, 295, 22), "Close")) menu = false;
            GUI.DragWindow(new Rect(0, 0, 330, 22));
        }
    }

    internal static class CameraAccess
    {
        internal static Type Provider, Layers;
        internal static FieldInfo Sorted, ZoomProvider, FeatureFlags, SelectionFlags;
        internal static PropertyInfo ZoomRatio;
        internal static Func<object, object> ReadSorted, ReadProvider;
        internal static Func<object, float> ReadZoom;

        private static Func<object, object> Reader(FieldInfo field)
        {
            var obj = Expression.Parameter(typeof(object), "instance");
            var value = Expression.Field(Expression.Convert(obj, field.DeclaringType), field);
            return Expression.Lambda<Func<object, object>>(Expression.Convert(value, typeof(object)), obj).Compile();
        }
        private static ConditionalWeakTable<Array, LayerState> states = new ConditionalWeakTable<Array, LayerState>();
        internal static void Initialize()
        {
            var asm = Assembly.Load("Amplitude.Mercury.Terrain");
            Provider = asm.GetType("Amplitude.Mercury.Terrain.CameraLayersProvider", true);
            Layers = asm.GetType("Amplitude.Mercury.Terrain.CameraLayers", true);
            var layer = Layers.GetNestedType("Layer", BindingFlags.Public | BindingFlags.NonPublic);
            Sorted = AccessTools.Field(Provider, "sortedLayers");
            ZoomProvider = AccessTools.Field(Provider, "cameraZoomRatioProvider");
            ZoomRatio = AccessTools.Property(ZoomProvider.FieldType, "ZoomRatio");
            FeatureFlags = AccessTools.Field(layer, "RenderFeatureFlags");
            SelectionFlags = AccessTools.Field(FeatureFlags.FieldType, "SelectionFlags0");
            if (Sorted == null || ZoomRatio == null || SelectionFlags == null ||
                AccessTools.Method(Provider, "SetCurrentCameraLayer") == null ||
                AccessTools.Method(Layers, "FillLayersSortedCopy") == null)
                throw new MissingMemberException("Camera layer interface changed.");
            ReadSorted = Reader(Sorted);
            ReadProvider = Reader(ZoomProvider);
            var obj = Expression.Parameter(typeof(object), "provider");
            var value = Expression.Property(Expression.Convert(obj, ZoomRatio.DeclaringType), ZoomRatio);
            ReadZoom = Expression.Lambda<Func<object, float>>(value, obj).Compile();
        }

        internal sealed class LayerState
        {
            internal readonly uint[] Original;
            internal bool Applied;
            internal LayerState(Array layers)
            {
                Original = new uint[layers.Length];
                for (int i = 0; i < layers.Length; i++)
                    Original[i] = (uint)SelectionFlags.GetValue(FeatureFlags.GetValue(layers.GetValue(i)));
            }
            internal void Apply(Array layers, bool real)
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    object layer = layers.GetValue(i);
                    object flags = FeatureFlags.GetValue(layer);
                    // Bits 0-2 select realistic, topographic, and diplomatic terrain.
                    uint value = real ? ((Original[i] & ~7u) | 1u) : Original[i];
                    SelectionFlags.SetValue(flags, value);
                    FeatureFlags.SetValue(layer, flags);
                    layers.SetValue(layer, i);
                }
                Applied = real;
            }
        }
        internal static LayerState State(Array layers)
        {
            return states.GetValue(layers, a => new LayerState(a));
        }
        internal static void Forget(Array layers)
        {
            if (layers != null) states.Remove(layers);
        }
    }

    [HarmonyPatch]
    internal static class LayersCopied
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(CameraAccess.Layers, "FillLayersSortedCopy");
        }
        private static void Postfix(object __0)
        {
            CameraAccess.Forget(__0 as Array);
        }
    }

    [HarmonyPatch]
    internal static class ApplyTerrain
    {
        private static bool failed;
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(CameraAccess.Provider, "SetCurrentCameraLayer");
        }
        private static void Prefix(object __instance, ref bool __1)
        {
            if (failed) return;
            try
            {
                var layers = CameraAccess.ReadSorted(__instance) as Array;
                if (layers == null || layers.Length == 0) return;
                var state = CameraAccess.State(layers);
                bool real = false;
                if (Plugin.Enabled)
                {
                    object provider = CameraAccess.ReadProvider(__instance);
                    if (provider != null)
                        real = CameraAccess.ReadZoom(provider) <= Plugin.MaxZoom;
                }
                if (real != state.Applied)
                {
                    state.Apply(layers, real);
                    __1 = true;
                }
            }
            catch (Exception ex)
            {
                failed = true;
                if (Plugin.Log != null) Plugin.Log.LogError("Camera adjustment stopped. Restart with the plugin removed if needed. " + ex);
            }
        }
    }
}




