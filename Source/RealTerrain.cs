using System;
using System.Reflection;
using System.Linq.Expressions;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace RealTerrain
{
    [BepInPlugin(Id, "Humankind Real Terrain", "1.0.4")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "local.humankind.realterrain";
        internal static bool Enabled;
        internal static float MaxZoom;

        internal static BepInEx.Logging.ManualLogSource Log;
        private Harmony harmony;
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
            harmony = new Harmony(Id);
            try
            {
                CameraAccess.Initialize();
                // Icon fading is optional. A game update may change only the FIMS interface.
                try { FimsFade.Initialize(); }
                catch (Exception ex) { Logger.LogWarning("Yield fading unavailable. " + ex); }
                harmony.PatchAll(typeof(Plugin).Assembly);
                Logger.LogInfo("Real Terrain loaded. Press " + menuKey.Value + " for settings.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                harmony = null;
                Enabled = false;
                Logger.LogError("Real Terrain could not initialize. Its patches have been removed. " + ex);
            }
        }

        private void OnDestroy()
        {
            if (harmony == null) return;
            Enabled = false;
            CameraLayerUpdate.Reset();
            harmony.UnpatchSelf();
            Log = null;
        }

        private void Sync()
        {
            Enabled = enabledSetting.Value;
            float value = zoom.Value;
            MaxZoom = float.IsNaN(value) ? 1f : Math.Max(0f, Math.Min(1f, value));
        }

        private void SaveSettings()
        {
            // BepInEx normally rewrites the entire file on each setting assignment.
            bool autoSave = Config.SaveOnConfigSet;
            try
            {
                Config.SaveOnConfigSet = false;
                enabledSetting.Value = draftEnabled;
                zoom.Value = draftZoom;
                Sync();
                Config.Save();
            }
            catch (Exception ex) { Logger.LogError("Could not save terrain settings. " + ex); }
            finally { Config.SaveOnConfigSet = autoSave; }
        }

        private void Update()
        {
            CameraLayerUpdate.BeginFrame();
            if (harmony != null && Input.GetKeyDown(menuKey.Value))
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
                SaveSettings();
            if (GUI.Button(new Rect(168, 126, 145, 26), "Restore vanilla"))
            {
                draftEnabled = false;
                draftZoom = MaxZoom;
                SaveSettings();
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
        internal static bool OverrideActive;

        internal static bool Alive(object value)
        {
            // Unity destroys the native object before its managed wrapper is collected.
            if (value == null) return false;
            var unity = value as UnityEngine.Object;
            return ReferenceEquals(unity, null) || unity != null;
        }

        internal static FieldInfo RequireField(Type type, string name)
        {
            var field = AccessTools.Field(type, name);
            if (field == null) throw new MissingFieldException(type.FullName, name);
            return field;
        }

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
            var terrainFeatureField = RequireField(TerrainProvider, "renderFeatureProvider");
            var featureField = RequireField(Controller, "featureProvider");
            var ratio = AccessTools.Property(Controller, "ZoomRatio");
            var setter = AccessTools.Method(FeatureProvider, "SetRenderFeatureState");
            var restore = AccessTools.Method(Controller, "OnCameraLayerChanged", Type.EmptyTypes);
            if (ratio == null || setter == null || restore == null || AccessTools.Method(Controller, "OnLateUpdate") == null)
                throw new MissingMemberException("Presentation camera interface changed.");
            var args = setter.GetParameters();
            if (args.Length != 3 || args[0].ParameterType != typeof(int) ||
                args[1].ParameterType != typeof(bool) || !args[2].ParameterType.IsEnum)
                throw new MissingMethodException("Unexpected SetRenderFeatureState signature.");

            var currentField = RequireField(TerrainProvider, "currentCameraLayer");
            var hiddenField = RequireField(TerrainProvider, "hiddenRenderFeatures");
            var currentHiddenField = RequireField(TerrainProvider, "currentHiddenRenderFeatures");
            var flags = RequireField(hiddenField.FieldType, "SelectionFlags0");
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

            var modifier = Expression.Field(controller, RequireField(Controller, "CameraLayerModifier"));
            var id = RequireField(modifier.Type, "ID");
            Expression readId = Expression.Convert(Expression.Field(modifier, id), typeof(int));
            if (!modifier.Type.IsValueType)
                readId = Expression.Condition(Expression.ReferenceEqual(modifier, Expression.Constant(null, modifier.Type)),
                    Expression.Constant(0), readId);
            ReadModifier = Expression.Lambda<Func<object, int>>(readId, obj).Compile();

            var index = Expression.Parameter(typeof(int), "index");
            var enabled = Expression.Parameter(typeof(bool), "enabled");
            var option = Expression.Constant(Enum.ToObject(args[2].ParameterType, 0));
            SetFeature = Expression.Lambda<Action<object, int, bool>>(
                Expression.Call(Expression.Convert(obj, FeatureProvider), setter, index, enabled, option),
                obj, index, enabled).Compile();
        }

        internal static void Apply(object provider)
        {
            // Only the realistic, topographic and diplomatic terrain switches belong to us.
            SetFeature(provider, 0, true);
            SetFeature(provider, 1, false);
            SetFeature(provider, 2, false);
        }
    }

    [HarmonyPatch]
    internal static class CameraLayerUpdate
    {
        private static bool failed;
        private static WeakReference pendingRestore;
        private static object appliedCamera, appliedProvider;
        private static bool updated;

        // A scene may disappear without a final camera callback. Drop the fast identity
        // cache after a missed frame so the plugin cannot keep the old world alive.
        internal static void BeginFrame()
        {
            if (!updated && appliedCamera != null)
            {
                appliedCamera = appliedProvider = null;
                CameraAccess.OverrideActive = false;
                FimsFade.Suspend();
            }
            updated = false;
        }

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(CameraAccess.Controller, "OnLateUpdate");
        }

        private static void Prefix(object __instance)
        {
            // Layer callbacks can run inside OnLateUpdate, so decide before the original.
            CameraAccess.OverrideActive = false;
            if (failed || !Plugin.Enabled) return;
            try
            {
                if (!CameraAccess.Alive(CameraAccess.ReadFeatureProvider(__instance)))
                {
                    appliedProvider = null;
                    return;
                }
                int modifier = CameraAccess.ReadModifier(__instance);
                if (modifier == 3 || modifier == 4) return;
                CameraAccess.OverrideActive = Plugin.MaxZoom >= 1f ||
                    CameraAccess.ReadZoom(__instance) <= Plugin.MaxZoom;
            }
            catch (Exception ex) { Stop(ex); }
        }

        private static void Postfix(object __instance)
        {
            try
            {
                if (CameraAccess.OverrideActive)
                    Apply(__instance, false);
                else if (pendingRestore != null || TerrainLayerChanged.HasOverride)
                    Restore();
            }
            catch (Exception ex) { Stop(ex); }
            FimsFade.Update(__instance);
        }

        internal static void Apply(object camera, bool layerChanged)
        {
            // The game can replace the provider inside OnLateUpdate, even at constant zoom.
            var provider = CameraAccess.ReadFeatureProvider(camera);
            updated = true;
            bool newCamera = !ReferenceEquals(appliedCamera, camera);
            if (!newCamera && !layerChanged && provider != null && ReferenceEquals(appliedProvider, provider)) return;
            if (!CameraAccess.Alive(provider))
            {
                CameraAccess.OverrideActive = false;
                appliedProvider = null;
                return;
            }
            if (newCamera) pendingRestore = new WeakReference(camera);
            CameraAccess.Apply(provider);
            appliedCamera = camera;
            appliedProvider = provider;
        }

        private static void Restore()
        {
            TerrainLayerChanged.Restore();
            if (pendingRestore == null) return;
            // Refresh only the camera we changed, even if a different camera triggered this update.
            object camera = pendingRestore.Target;
            appliedCamera = appliedProvider = null;
            if (!CameraAccess.Alive(camera)) { pendingRestore = null; return; }
            if (!CameraAccess.Alive(CameraAccess.ReadFeatureProvider(camera))) return;
            pendingRestore = null;
            CameraAccess.RestoreLayer(camera);
        }

        internal static void Stop(Exception ex)
        {
            CameraAccess.OverrideActive = false;
            if (failed) return;
            failed = true;
            if (Plugin.Log != null) Plugin.Log.LogError("Terrain camera tracking stopped. " + ex);
        }

        internal static void Reset()
        {
            CameraAccess.OverrideActive = false;
            try { Restore(); }
            catch (Exception ex) { Stop(ex); }
            FimsFade.Update(null);
            pendingRestore = null;
            appliedCamera = appliedProvider = null;
            updated = failed = false;
        }
    }

    [HarmonyPatch]
    internal static class PresentationLayerChanged
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(CameraAccess.Controller, "OnCameraLayerChanged", Type.EmptyTypes);
        }

        private static void Postfix(object __instance)
        {
            if (!CameraAccess.OverrideActive) return;
            try { CameraLayerUpdate.Apply(__instance, true); }
            catch (Exception ex) { CameraLayerUpdate.Stop(ex); }
        }
    }

    [HarmonyPatch]
    internal static class TerrainLayerChanged
    {
        private static WeakReference lastProvider;
        private static MethodInfo update;
        private static object normalOption;
        internal static bool HasOverride { get { return lastProvider != null; } }

        private static MethodBase TargetMethod()
        {
            update = AccessTools.Method(CameraAccess.TerrainProvider, "SetCurrentCameraLayer");
            if (update == null) throw new MissingMethodException("Terrain layer interface changed.");
            var args = update.GetParameters();
            if (args.Length != 2 || !args[0].ParameterType.IsEnum || args[1].ParameterType != typeof(bool))
                throw new MissingMethodException("Unexpected SetCurrentCameraLayer signature.");
            normalOption = Enum.ToObject(args[0].ParameterType, 0);
            return update;
        }

        internal static void Restore()
        {
            object instance = lastProvider == null ? null : lastProvider.Target;
            lastProvider = null;
            if (CameraAccess.Alive(instance))
                update.Invoke(instance, new object[] { normalOption, true });
        }

        private static void Prefix(object __instance, bool __1, out int __state)
        {
            // Forced refreshes and hidden-feature changes resend even an unchanged layer.
            __state = int.MinValue;
            if (!CameraAccess.OverrideActive || __1) return;
            try
            {
                if (CameraAccess.ReadHidden(__instance) == CameraAccess.ReadCurrentHidden(__instance))
                    __state = CameraAccess.ReadCurrentLayer(__instance);
            }
            catch (Exception ex) { CameraLayerUpdate.Stop(ex); }
        }

        private static void Postfix(object __instance, int __state)
        {
            if (!CameraAccess.OverrideActive) return;
            try
            {
                if (__state == CameraAccess.ReadCurrentLayer(__instance)) return;
                var provider = CameraAccess.ReadTerrainFeatureProvider(__instance);
                if (!CameraAccess.Alive(provider)) return;
                if (lastProvider == null || !ReferenceEquals(lastProvider.Target, __instance))
                    lastProvider = new WeakReference(__instance);
                CameraAccess.Apply(provider);
            }
            catch (Exception ex) { CameraLayerUpdate.Stop(ex); }
        }
    }

    internal static class FimsFade
    {
        private static Func<object, bool> readNativePaper;
        private static Func<object> readController;
        private static Func<object, bool> visible;
        private static Func<object, int> status;
        private static Func<object, object> renderer;
        private static Action<object, float, float> setOpacity;
        private static object fadedRenderer;
        private static WeakReference suspendedRenderer;

        internal static void Suspend()
        {
            if (fadedRenderer == null) return;
            suspendedRenderer = new WeakReference(fadedRenderer);
            fadedRenderer = null;
        }

        // Guard reference types only. Comparing a struct to null is invalid in an expression tree.
        private static Expression Guard(Expression value, Expression body)
        {
            if (value.Type.IsValueType) return body;
            return Expression.AndAlso(Expression.ReferenceNotEqual(value, Expression.Constant(null, value.Type)), body);
        }

        private static Func<object, bool> CompilePaperReader()
        {
            var obj = Expression.Parameter(typeof(object), "camera");
            var camera = Expression.Convert(obj, CameraAccess.Controller);
            var profile = Expression.Field(camera, CameraAccess.RequireField(camera.Type, "currentProfile"));
            var layers = Expression.Field(profile, CameraAccess.RequireField(profile.Type, "CameraLayers"));
            var index = Expression.Field(camera, CameraAccess.RequireField(camera.Type, "currentLayerIndex"));
            var layer = Expression.ArrayIndex(layers, index);
            var flags = Expression.Field(layer, CameraAccess.RequireField(layer.Type, "TerrainRenderFeatureFlags"));
            var bits = Expression.Field(flags, CameraAccess.RequireField(flags.Type, "SelectionFlags0"));
            var paper = Expression.NotEqual(Expression.And(bits, Expression.Constant(6u)), Expression.Constant(0u));
            var inRange = Expression.AndAlso(Expression.GreaterThanOrEqual(index, Expression.Constant(0)),
                Expression.LessThan(index, Expression.ArrayLength(layers)));
            // A profile may be absent temporarily while loading or switching maps.
            var valid = Guard(profile, Guard(layers, Expression.AndAlso(inRange, Guard(layer, Guard(flags, paper)))));
            return Expression.Lambda<Func<object, bool>>(valid, obj).Compile();
        }

        internal static void Initialize()
        {
            setOpacity = null;
            fadedRenderer = null;
            suspendedRenderer = null;
            readNativePaper = CompilePaperReader();
            var presentation = Assembly.Load("Assembly-CSharp")
                .GetType("Amplitude.Mercury.Presentation.Presentation", true);
            var controllerField = CameraAccess.RequireField(presentation, "PresentationFimsController");
            var controller = controllerField.FieldType;
            var visibleField = CameraAccess.RequireField(controller, "isFimsRendererVisible");
            var statusField = CameraAccess.RequireField(controller, "fimsStatus");
            var rendererField = CameraAccess.RequireField(controller, "fimsRenderer");
            var opacity = AccessTools.Method(rendererField.FieldType, "SetOpacity", new[] { typeof(float), typeof(float) });
            if (!controllerField.IsStatic || opacity == null)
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

        internal static void Update(object camera)
        {
            if (setOpacity == null) return;
            try
            {
                bool paper = CameraAccess.OverrideActive && readNativePaper(camera);
                if (!paper && fadedRenderer == null && suspendedRenderer == null) return;
                object control = readController();
                object effect = CameraAccess.Alive(control) && visible(control) ? renderer(control) : null;
                if (!CameraAccess.Alive(effect))
                {
                    // The game owns visibility. Defer our restore until it shows this renderer again.
                    Suspend();
                    if (suspendedRenderer != null && !CameraAccess.Alive(suspendedRenderer.Target))
                        suspendedRenderer = null;
                    return;
                }

                // Only status 1 is ordinary yields. Placement feedback must remain visible.
                if (paper && status(control) == 1)
                {
                    if (ReferenceEquals(fadedRenderer, effect)) return;
                    setOpacity(effect, 0f, 5f);
                    fadedRenderer = effect;
                }
                else
                {
                    if (ReferenceEquals(fadedRenderer, effect) ||
                        (suspendedRenderer != null && ReferenceEquals(suspendedRenderer.Target, effect)))
                        setOpacity(effect, 1f, 5f);
                    fadedRenderer = null;
                }
                suspendedRenderer = null;
            }
            catch (Exception ex)
            {
                setOpacity = null;
                fadedRenderer = null;
                suspendedRenderer = null;
                if (Plugin.Log != null) Plugin.Log.LogWarning("FIMS fade stopped. " + ex);
            }
        }
    }
}
