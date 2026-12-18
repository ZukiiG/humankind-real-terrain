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
    [BepInPlugin(Id, "Humankind Real Terrain", "1.0.3")]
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
                FimsFade.Initialize();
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
            GUI.Label(new Rect(15, 98, 295, 22), "1.00 keeps terrain at all zooms outside special views.");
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
        internal static Type Controller, FeatureProvider, TerrainProvider;
        internal static Func<object, object> ReadFeatureProvider, ReadTerrainFeatureProvider;
        internal static Func<object, float> ReadZoom;
        internal static Action<object, int, bool> SetFeature;
        internal static Action<object> RestoreLayer;
        internal static Func<object, int> ReadCurrentLayer;
        internal static Func<object, uint> ReadHidden, ReadCurrentHidden;
        internal static Func<object, int> ReadModifier;
        internal static Func<object, bool> ReadNativePaper;
        internal static bool OverrideActive;

        private static Func<object, T> ReadField<T>(FieldInfo field, FieldInfo nested = null)
        {
            var obj = Expression.Parameter(typeof(object), "instance");
            Expression value = Expression.Field(Expression.Convert(obj, field.DeclaringType), field);
            if (nested != null) value = Expression.Field(value, nested);
            return Expression.Lambda<Func<object, T>>(value, obj).Compile();
        }

        internal static void Initialize()
        {
            Controller = Assembly.Load("Assembly-CSharp")
                .GetType("Amplitude.Mercury.Presentation.PresentationCameraController", true);
            FeatureProvider = Assembly.Load("Amplitude.Mercury.Fx")
                .GetType("Amplitude.Mercury.Fx.RenderFeatureProvider", true);
            TerrainProvider = Assembly.Load("Amplitude.Mercury.Terrain")
                .GetType("Amplitude.Mercury.Terrain.CameraLayersProvider", true);
            var terrainFeatureField = AccessTools.Field(TerrainProvider, "renderFeatureProvider");
            var featureField = AccessTools.Field(Controller, "featureProvider");
            var ratio = AccessTools.Property(Controller, "ZoomRatio");
            var setter = AccessTools.Method(FeatureProvider, "SetRenderFeatureState");
            var restore = AccessTools.Method(Controller, "OnCameraLayerChanged");
            if (terrainFeatureField == null || featureField == null || ratio == null || setter == null || restore == null ||
                AccessTools.Method(Controller, "OnLateUpdate") == null)
                throw new MissingMemberException("Presentation camera interface changed.");

            var currentField = AccessTools.Field(TerrainProvider, "currentCameraLayer");
            var hiddenField = AccessTools.Field(TerrainProvider, "hiddenRenderFeatures");
            var currentHiddenField = AccessTools.Field(TerrainProvider, "currentHiddenRenderFeatures");
            if (currentField == null || hiddenField == null || currentHiddenField == null)
                throw new MissingFieldException("Terrain layer interface changed.");
            var flags = AccessTools.Field(hiddenField.FieldType, "SelectionFlags0");
            if (flags == null) throw new MissingFieldException("Terrain render flags changed.");
            ReadCurrentLayer = ReadField<int>(currentField);
            ReadHidden = ReadField<uint>(hiddenField, flags);
            ReadCurrentHidden = ReadField<uint>(currentHiddenField, flags);

            var obj = Expression.Parameter(typeof(object), "instance");
            var controller = Expression.Convert(obj, Controller);
            ReadFeatureProvider = Expression.Lambda<Func<object, object>>(
                Expression.Convert(Expression.Field(controller, featureField), typeof(object)), obj).Compile();
            ReadTerrainFeatureProvider = Expression.Lambda<Func<object, object>>(
                Expression.Convert(Expression.Field(Expression.Convert(obj, TerrainProvider), terrainFeatureField), typeof(object)), obj).Compile();
            ReadZoom = Expression.Lambda<Func<object, float>>(
                Expression.Property(controller, ratio), obj).Compile();
            RestoreLayer = Expression.Lambda<Action<object>>(
                Expression.Call(controller, restore), obj).Compile();

            var modifierField = AccessTools.Field(Controller, "CameraLayerModifier");
            var modifierId = AccessTools.Field(modifierField.FieldType, "ID");
            var profileField = AccessTools.Field(Controller, "currentProfile");
            var layerArrayField = AccessTools.Field(profileField.FieldType, "CameraLayers");
            var layerIndexField = AccessTools.Field(Controller, "currentLayerIndex");
            var layerFlagsField = AccessTools.Field(layerArrayField.FieldType.GetElementType(), "TerrainRenderFeatureFlags");
            var selectionField = AccessTools.Field(layerFlagsField.FieldType, "SelectionFlags0");
            if (modifierId == null || selectionField == null)
                throw new MissingFieldException("Camera view interface changed.");
            ReadModifier = Expression.Lambda<Func<object, int>>(
                Expression.Convert(Expression.Field(Expression.Field(controller, modifierField), modifierId), typeof(int)), obj).Compile();
            var array = Expression.Field(Expression.Field(controller, profileField), layerArrayField);
            var layerIndex = Expression.Field(controller, layerIndexField);
            var layer = Expression.ArrayIndex(array, layerIndex);
            var flagsValue = Expression.Field(Expression.Field(layer, layerFlagsField), selectionField);
            var valid = Expression.AndAlso(Expression.NotEqual(array, Expression.Constant(null, array.Type)),
                Expression.AndAlso(Expression.GreaterThanOrEqual(layerIndex, Expression.Constant(0)),
                    Expression.LessThan(layerIndex, Expression.ArrayLength(array))));
            ReadNativePaper = Expression.Lambda<Func<object, bool>>(
                Expression.AndAlso(valid, Expression.NotEqual(
                    Expression.And(flagsValue, Expression.Constant(6u)), Expression.Constant(0u))), obj).Compile();
            var index = Expression.Parameter(typeof(int), "index");
            var enabled = Expression.Parameter(typeof(bool), "enabled");
            var option = Expression.Constant(Enum.ToObject(setter.GetParameters()[2].ParameterType, 0));
            SetFeature = Expression.Lambda<Action<object, int, bool>>(
                Expression.Call(Expression.Convert(obj, FeatureProvider), setter, index, enabled, option),
                obj, index, enabled).Compile();
        }

        internal static bool ShouldOverride(bool enabled, float maximum, float ratio)
        {
            return enabled && (maximum >= 1f || ratio <= maximum);
        }

        internal static void ApplyFeature(int index, ref bool enabled)
        {
            if (!OverrideActive) return;
            if (index == 0) enabled = true;
            else if (index == 1 || index == 2) enabled = false;
        }
    }

    [HarmonyPatch]
    internal static class CameraLayerUpdate
    {
        private static bool failed, seen;
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(CameraAccess.Controller, "OnLateUpdate");
        }

        private static void Prefix(object __instance, out bool __state)
        {
            __state = false;
            if (failed) return;
            try
            {
                if (CameraAccess.ReadFeatureProvider(__instance) == null) return;
                float ratio = CameraAccess.ReadZoom(__instance);
                int modifier = CameraAccess.ReadModifier(__instance);
                bool special = modifier == 3 || modifier == 4;
                bool active = !special && CameraAccess.ShouldOverride(Plugin.Enabled, Plugin.MaxZoom, ratio);
                __state = active != CameraAccess.OverrideActive || (!seen && active);
                seen = true;
                if (__state)
                {
                    CameraAccess.OverrideActive = active;
                    if (Plugin.Log != null)
                        Plugin.Log.LogInfo("Terrain override " + (active ? "active" : "inactive") +
                            " at zoom " + ratio.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture));
                    seen = true;
                }
            }
            catch (Exception ex) { Stop(ex); }
        }

        private static void Postfix(object __instance, bool __state)
        {
            if (!__state || failed) return;
            try
            {
                if (CameraAccess.OverrideActive)
                {
                    object provider = CameraAccess.ReadFeatureProvider(__instance);
                    if (provider == null) return;
                    CameraAccess.SetFeature(provider, 0, true);
                    CameraAccess.SetFeature(provider, 1, false);
                    CameraAccess.SetFeature(provider, 2, false);
                }
                else
                {
                    TerrainLayerChanged.Restore();
                    CameraAccess.RestoreLayer(__instance);
                }
            }
            catch (Exception ex) { Stop(ex); }
        }

        private static void Stop(Exception ex)
        {
            failed = true;
            CameraAccess.OverrideActive = false;
            if (Plugin.Log != null) Plugin.Log.LogError("Terrain camera tracking stopped. " + ex);
        }
    }

    internal static class TerrainOverride
    {
        internal static void Apply(object provider)
        {
            if (!CameraAccess.OverrideActive || provider == null) return;
            CameraAccess.SetFeature(provider, 0, true);
            CameraAccess.SetFeature(provider, 1, false);
            CameraAccess.SetFeature(provider, 2, false);
        }
    }

    [HarmonyPatch]
    internal static class PresentationLayerChanged
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(CameraAccess.Controller, "OnCameraLayerChanged");
        }
        private static void Postfix(object __instance)
        {
            TerrainOverride.Apply(CameraAccess.ReadFeatureProvider(__instance));
        }
    }

    [HarmonyPatch]
    internal static class TerrainLayerChanged
    {
        private static WeakReference lastProvider;
        private static MethodInfo update;
        private static object normalOption;
        private static MethodBase TargetMethod()
        {
            update = AccessTools.Method(CameraAccess.TerrainProvider, "SetCurrentCameraLayer");
            if (update == null) throw new MissingMethodException("Terrain layer interface changed.");
            normalOption = Enum.ToObject(update.GetParameters()[0].ParameterType, 0);
            return update;
        }
        internal static void Restore()
        {
            object instance = lastProvider == null ? null : lastProvider.Target;
            lastProvider = null;
            if (instance == null) return;
            var unityObject = instance as UnityEngine.Object;
            if (instance is UnityEngine.Object && unityObject == null) return;
            update.Invoke(instance, new object[] { normalOption, true });
        }
        private static void Prefix(object __instance, bool __1, out int __state)
        {
            // The game resends the layer when its index or hidden features change.
            __state = __1 || CameraAccess.ReadHidden(__instance) != CameraAccess.ReadCurrentHidden(__instance)
                ? int.MinValue : CameraAccess.ReadCurrentLayer(__instance);
        }
        private static void Postfix(object __instance, int __state)
        {
            if (CameraAccess.OverrideActive && __state != CameraAccess.ReadCurrentLayer(__instance))
            {
                if (lastProvider == null || !ReferenceEquals(lastProvider.Target, __instance))
                    lastProvider = new WeakReference(__instance);
                TerrainOverride.Apply(CameraAccess.ReadTerrainFeatureProvider(__instance));
            }
        }
    }

    internal static class FimsFade
    {
        private static Func<object> readController;
        private static Func<object, bool> visible;
        private static Func<object, int> status;
        private static Func<object, object> renderer;
        private static Action<object, float, float> setOpacity;
        private static WeakReference fadedRenderer;

        internal static void Initialize()
        {
            var presentation = Assembly.Load("Assembly-CSharp")
                .GetType("Amplitude.Mercury.Presentation.Presentation", true);
            var controllerField = AccessTools.Field(presentation, "PresentationFimsController");
            var controller = controllerField.FieldType;
            var visibleField = AccessTools.Field(controller, "isFimsRendererVisible");
            var statusField = AccessTools.Field(controller, "fimsStatus");
            var rendererField = AccessTools.Field(controller, "fimsRenderer");
            var opacity = AccessTools.Method(rendererField.FieldType, "SetOpacity");
            if (!controllerField.IsStatic || visibleField == null || statusField == null || opacity == null)
                throw new MissingMemberException("FIMS interface changed.");
            var obj = Expression.Parameter(typeof(object), "instance");
            var instance = Expression.Convert(obj, controller);
            readController = Expression.Lambda<Func<object>>(
                Expression.Convert(Expression.Field(null, controllerField), typeof(object))).Compile();
            visible = Expression.Lambda<Func<object, bool>>(Expression.Field(instance, visibleField), obj).Compile();
            status = Expression.Lambda<Func<object, int>>(
                Expression.Convert(Expression.Field(instance, statusField), typeof(int)), obj).Compile();
            renderer = Expression.Lambda<Func<object, object>>(
                Expression.Convert(Expression.Field(instance, rendererField), typeof(object)), obj).Compile();
            var target = Expression.Parameter(typeof(float), "target");
            var speed = Expression.Parameter(typeof(float), "speed");
            setOpacity = Expression.Lambda<Action<object, float, float>>(
                Expression.Call(Expression.Convert(obj, rendererField.FieldType), opacity, target, speed),
                obj, target, speed).Compile();
        }

        private static bool Alive(object obj)
        {
            if (obj == null) return false;
            var unity = obj as UnityEngine.Object;
            return !(obj is UnityEngine.Object) || unity != null;
        }

        internal static void Update(object camera)
        {
            object control = readController();
            object effect = Alive(control) ? renderer(control) : null;
            bool showing = Alive(effect) && visible(control);
            // Status 1 means ordinary map yields only. Other bits include placement feedback.
            bool hide = Plugin.Enabled && CameraAccess.OverrideActive &&
                showing && status(control) == 1 && CameraAccess.ReadNativePaper(camera);
            object previous = fadedRenderer == null ? null : fadedRenderer.Target;
            if (hide && !ReferenceEquals(previous, effect))
            {
                setOpacity(effect, 0f, 5f);
                fadedRenderer = new WeakReference(effect);
            }
            else if (!hide && fadedRenderer != null)
            {
                fadedRenderer = null;
                if (ReferenceEquals(previous, effect) && showing)
                    setOpacity(effect, 1f, 5f);
            }
        }
    }

    [HarmonyPatch]
    internal static class FimsFadeUpdate
    {
        private static bool failed;
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(CameraAccess.Controller, "OnLateUpdate");
        }
        private static void Postfix(object __instance)
        {
            if (failed) return;
            try { FimsFade.Update(__instance); }
            catch (Exception ex)
            {
                failed = true;
                if (Plugin.Log != null) Plugin.Log.LogError("FIMS fade stopped. " + ex);
            }
        }
    }
}


