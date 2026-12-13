using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Reflection.Emit;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System;
using HarmonyLib;
using MelonLoader;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.NVIDIA;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine;

[assembly: MelonInfo(typeof(StellarDriveDLSS.Plugin), "Stellar Drive DLSS", "0.8.9", "StellarDriveDLSS")]
[assembly: MelonGame(null, "StellarDrive")]

namespace StellarDriveDLSS
{
    // -----------------------------------------------------------------------------

    // AdvancedRendering.cs

    // -----------------------------------------------------------------------------

    internal static class AdvancedRendering
    {
        private static int _lastCameraId;
        private static int _lastPipelineId;
        private static string _state = "waiting for camera";
        internal static string State { get { return _state; } }
        internal static void Apply(Camera camera)
        {
            if (camera == null) return;
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            int cameraId = camera.GetInstanceID();
            int pipelineId = pipeline == null ? 0 : pipeline.GetInstanceID();
            if (cameraId == _lastCameraId && pipelineId == _lastPipelineId) return;
            _lastCameraId = cameraId;
            _lastPipelineId = pipelineId;
            int applied = 0;
            try
            {
                camera.allowHDR = true;
                camera.allowMSAA = false;
                camera.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.MotionVectors;
                applied += 3;
            }
            catch { }
            try
            {
                QualitySettings.shadowResolution = GraphicsTier.QualityShadowResolution;
                QualitySettings.shadowCascades = GraphicsTier.ShadowCascades;
                QualitySettings.shadowDistance = GraphicsTier.ShadowDistance;
                QualitySettings.shadowProjection = ShadowProjection.StableFit;
                applied += 4;
            }
            catch { }
            try
            {
                QualitySettings.lodBias = 2.5f;
                QualitySettings.maximumLODLevel = 0;
                QualitySettings.softParticles = true;
                QualitySettings.realtimeReflectionProbes = true;
                QualitySettings.billboardsFaceCameraPosition = true;
                QualitySettings.shadowCascade4Split = new Vector3(0.05f, 0.15f, 0.4f);
                applied += 6;
            }
            catch { }
            if (pipeline != null)
            {
                applied += Set(pipeline, "supportsHDR", true) ? 1 : 0;
                applied += Set(pipeline, "cascade4Split", new Vector3(0.05f, 0.15f, 0.4f)) ? 1 : 0;
                applied += SetEnum(pipeline, "colorGradingMode", "HighDynamicRange") ? 1 : 0;
                applied += Set(pipeline, "reflectionProbeBlending", true) ? 1 : 0;
                applied += Set(pipeline, "reflectionProbeBoxProjection", true) ? 1 : 0;
                applied += Set(pipeline, "supportsLightCookies", true) ? 1 : 0;
                applied += Set(pipeline, "supportsMainLightShadows", true) ? 1 : 0;
                applied += Set(pipeline, "supportsCameraOpaqueTexture", true) ? 1 : 0;
                applied += Set(pipeline, "supportsSoftShadows", true) ? 1 : 0;
                applied += Set(pipeline, "supportsAdditionalLightShadows", false) ? 1 : 0;
                applied += Set(pipeline, "supportsCameraDepthTexture", true) ? 1 : 0;
                applied += Set(pipeline, "shadowCascadeCount", GraphicsTier.ShadowCascades) ? 1 : 0;
                applied += Set(pipeline, "additionalLightsPerObjectLimit", 4) ? 1 : 0;
                applied += SetEnum(pipeline, "additionalLightsRenderingMode", "PerPixel") ? 1 : 0;
                applied += SetEnum(pipeline, "softShadowQuality", GraphicsTier.SoftShadowName) ? 1 : 0;
            }
            try
            {
                Type dataType = FindType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
                if (dataType != null)
                {
                    Component data = camera.GetComponent(dataType);
                    if (data == null) data = camera.gameObject.AddComponent(dataType);
                    if (data != null)
                    {
                        Set(data, "renderPostProcessing", true);
                        Set(data, "requiresDepthTexture", true);
                        Set(data, "requiresColorTexture", true);
                        Set(data, "renderShadows", true);
                        applied += 4;
                    }
                }
            }
            catch { }
            _state = "advanced renderer settings applied (" + applied + ")";
            Plugin.SetStatus("ADVANCED GRAPHICS CONFIGURED", _state + "; " + GraphicsTier.Summary + ", per-pixel lights, probe blending, LOD bias, HDR/depth and native planet LOD. Expensive additional-light shadows and forced reflection captures are disabled.");
        }
        private static Type FindType(string fullName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(fullName, false);
                if (type != null) return type;
            }
            return null;
        }
        private static bool Set(object target, string name, object value)
        {
            if (target == null) return false;
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            try
            {
                if (property != null && property.CanWrite && property.PropertyType.IsAssignableFrom(value.GetType()))
                {
                    property.SetValue(target, value, null);
                    return true;
                }
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType.IsAssignableFrom(value.GetType()))
                {
                    field.SetValue(target, value);
                    return true;
                }
            }
            catch { }
            return false;
        }
        private static bool SetEnum(object target, string name, string value)
        {
            if (target == null) return false;
            try
            {
                Type type = target.GetType();
                PropertyInfo property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (property != null && property.CanWrite && property.PropertyType.IsEnum)
                {
                    object parsed = Enum.Parse(property.PropertyType, value, true);
                    property.SetValue(target, parsed, null);
                    return true;
                }
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType.IsEnum)
                {
                    field.SetValue(target, Enum.Parse(field.FieldType, value, true));
                    return true;
                }
            }
            catch { }
            return false;
        }
    }

    // -----------------------------------------------------------------------------

    // DLSSController.cs

    // -----------------------------------------------------------------------------
    public sealed class DLSSController : MonoBehaviour
    {
        private static readonly FieldInfo RendererFeaturesField = typeof(ScriptableRenderer).GetField("m_RendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo JitterMatrixField = typeof(UniversalCameraData).GetField("m_JitterMatrix", BindingFlags.Instance | BindingFlags.NonPublic);
        private GraphicsDevice _device;
        private DLSSRendererFeature _feature;
        private ScriptableRenderer _renderer;
        private Camera _camera;
        private UniversalRenderPipelineAsset _pipelineAsset;
        private float _originalRenderScale = 1f;
        private int _originalMsaa = 1;
        private AntialiasingMode _originalAntialiasing = (AntialiasingMode)0;
        private UpscalingFilterSelection _originalUpscalingFilter = (UpscalingFilterSelection)0;
        private bool _originalRequiresColorTexture;
        private bool _originalRequiresDepthTexture;
        private DepthTextureMode _originalDepthTextureMode;
        private bool _savedPipelineSettings;
        private bool _savedCameraSettings;
        private bool _enabled = true;
        private bool _evaluatedlss = true;
        private readonly Dictionary<Texture2D, float> _originalmipbias = new Dictionary<Texture2D, float>();
        private bool _mipbiasapplied;
        private float _mipbiasvalue;
        private bool _mipdirty;
        private float _mipdirtytime;
        private int _motionmode;
        private int _presetmode = 1;
        private int _jittermode;
        private bool _deviceReady;
        private bool _setupFailed;
        private bool _hasValidUrpInputs;
        private int _quality = 2;
        private float _sharpness = 0.35f;
        private float _nextRefresh;
        private int _jitterIndex;
        private float _currentJitterX;
        private float _currentJitterY;
        private Matrix4x4 _savedProjectionMatrix;
        private Camera _jitteredCamera;
        private bool _jitterApplied;
        private const float JitterStrength = 1f;
        private static readonly float[] HaltonX = GenerateHalton(2, 32);
        private static readonly float[] HaltonY = GenerateHalton(3, 32);
        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "SetDllDirectoryW", SetLastError = true)]
        private static extern bool SetDllDirectory(string path);
        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "LoadLibraryW", SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RestoreJitteredProjection();
        }
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _mipdirty = true;
            _mipdirtytime = Time.unscaledTime + 3f;
        }
        private void UpdateMipBias()
        {
            if (_pipelineAsset == null) return;
            bool wanted = _enabled && _deviceReady && _hasValidUrpInputs && _evaluatedlss && _pipelineAsset.renderScale < 0.99f;
            float value = 0f;
            if (wanted)
            {
                float ratio = Mathf.Clamp(_pipelineAsset.renderScale, 0.25f, 1f);
                value = Mathf.Clamp(Mathf.Log(ratio, 2f), -1f, 0f);
            }
            bool changed = wanted != _mipbiasapplied || (wanted && Mathf.Abs(value - _mipbiasvalue) > 0.01f);
            if (!changed) return;
            ApplyMipBias(wanted, value);
        }
        private void ApplyMipBias(bool apply, float value)
        {
            Texture2D[] textures = Resources.FindObjectsOfTypeAll<Texture2D>();
            for (int index = 0; index < textures.Length; index++)
            {
                Texture2D texture = textures[index];
                if (texture == null || texture.mipmapCount <= 1) continue;
                if (apply)
                {
                    if (!_originalmipbias.ContainsKey(texture)) _originalmipbias[texture] = texture.mipMapBias;
                    texture.mipMapBias = value;
                }
                else
                {
                    float original;
                    if (_originalmipbias.TryGetValue(texture, out original)) texture.mipMapBias = original;
                }
            }
            if (!apply) _originalmipbias.Clear();
            _mipbiasapplied = apply;
            _mipbiasvalue = value;
            Plugin.SetStatus(apply ? "TEXTURE MIP BIAS ON" : "TEXTURE MIP BIAS OFF", apply ? "Applied bias " + value.ToString("0.00") + " to " + textures.Length + " textures for sharper DLSS output." : "Restored original texture mip bias.");
        }
        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _jitteredCamera) RestoreJitteredProjection();
        }
        internal void ApplyJitter(UniversalCameraData cameradata)
        {
            if (!_enabled || !_evaluatedlss || !_deviceReady || !_hasValidUrpInputs)
            {
                _currentJitterX = 0f;
                _currentJitterY = 0f;
                return;
            }
            int scaledwidth = Math.Max(cameradata.cameraTargetDescriptor.width, 1);
            int scaledheight = Math.Max(cameradata.cameraTargetDescriptor.height, 1);
            if (scaledwidth >= cameradata.camera.pixelWidth && _quality != 3)
            {
                _currentJitterX = 0f;
                _currentJitterY = 0f;
                return;
            }
            _jitterIndex = (_jitterIndex + 1) % HaltonX.Length;
            _currentJitterX = (HaltonX[_jitterIndex] - 0.5f) * JitterStrength;
            _currentJitterY = (HaltonY[_jitterIndex] - 0.5f) * JitterStrength;
            if (JitterMatrixField == null)
            {
                _currentJitterX = 0f;
                _currentJitterY = 0f;
                Plugin.SetStatus("JITTER UNAVAILABLE", "Could not find URP's jitter matrix field. DLSS is being given zero jitter rather than mismatched jitter metadata.");
                return;
            }
            float jitterX = CurrentJitterX;
            float jitterY = CurrentJitterY;
            Matrix4x4 jittermatrix = Matrix4x4.Translate(new Vector3(jitterX * 2f / scaledwidth, jitterY * 2f / scaledheight, 0f));
            try
            {
                JitterMatrixField.SetValue(cameradata, jittermatrix);
            }
            catch (Exception ex)
            {
                _currentJitterX = 0f;
                _currentJitterY = 0f;
                Plugin.SetStatus("JITTER APPLY FAILED", ex.GetType().Name + ": " + ex.Message + ". Zero jitter will be submitted to DLSS.");
            }
        }
        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _jitteredCamera) RestoreJitteredProjection();
        }
        private void RestoreJitteredProjection()
        {
            if (_jitterApplied && _jitteredCamera != null)
            {
                _jitteredCamera.projectionMatrix = _savedProjectionMatrix;
                _jitteredCamera.nonJitteredProjectionMatrix = _savedProjectionMatrix;
            }
            _jitteredCamera = null;
            _jitterApplied = false;
            _currentJitterX = 0f;
            _currentJitterY = 0f;
        }
        private static float[] GenerateHalton(int radix, int count)
        {
            float[] values = new float[count];
            for (int i = 0; i < count; i++)
            values[i] = Halton(i + 1, radix);
            return values;
        }
        private static float Halton(int index, int radix)
        {
            float result = 0f;
            float fraction = 1f / radix;
            while (index > 0)
            {
                result += (index % radix) * fraction;
                index /= radix;
                fraction /= radix;
            }
            return result;
        }
        public void Start()
        {
            RefreshSetupInternal(true);
        }
        public void Update()
        {
            if (_mipdirty && Time.unscaledTime >= _mipdirtytime)
            {
                _mipdirty = false;
                if (_mipbiasapplied) ApplyMipBias(true, _mipbiasvalue);
            }
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 1.5f;
                RefreshSetupInternal(false);
            }
        }
        public void Toggle()
        {
            SetEnabled(!_enabled);
        }
        internal void SetEnabled(bool enabled)
        {
            if (_enabled == enabled) return;
            _enabled = enabled;
            _jitterIndex = 0;
            RestoreJitteredProjection();
            ApplySettings();
            if (_feature != null) _feature.SetDLSSActive(_enabled && _deviceReady);
            if (_feature != null) _feature.ResetHistory();
            ResetCameraHistory();
            Plugin.SetStatus(_enabled ? "DLSS ENABLE REQUESTED" : "DLSS DISABLED",
            _enabled ? "Waiting for a valid URP color/depth/motion-vector set." : "Native-resolution rendering restored.");
        }
        public void ToggleEvaluate()
        {
            _evaluatedlss = !_evaluatedlss;
            UpdateMipBias();
            if (_feature != null) _feature.ResetHistory();
            Plugin.SetStatus(_evaluatedlss ? "DLSS EVALUATION ON" : "SPATIAL UPSCALE ONLY",
            _evaluatedlss ? "DLSS output is now used." : "DLSS evaluation is skipped; the reduced-resolution image is upscaled with a plain blit.");
        }
        public void CycleMotionMode()
        {
            _motionmode = (_motionmode + 1) % 4;
            if (_feature != null) _feature.ResetHistory();
            Plugin.SetStatus("MOTION VECTOR MODE " + _motionmode, "scale signs x=" + MotionSignX + " y=" + MotionSignY + ". Watch the clouds and edges while moving.");
        }
        public void CyclePreset()
        {
            _presetmode = (_presetmode + 1) % 5;
            if (_feature != null) { _feature.ResetHistory(); _feature.RetryAfterFailure(); }
            Plugin.SetStatus("DLSS PRESET " + PresetName, "DLSS context will be recreated with this model preset.");
        }
        public void CycleJitterMode()
        {
            _jittermode = (_jittermode + 1) % 4;
            if (_feature != null) _feature.ResetHistory();
            Plugin.SetStatus("JITTER SIGN MODE " + _jittermode, "jitter signs x=" + JitterSignX + " y=" + JitterSignY + ". Watch the clouds and edges while moving.");
        }
        public void NextQuality()
        {
            int[] order = { 3, 4, 2, 1, 0 };
            int current = 0;
            for (int i = 0; i < order.Length; i++) if (order[i] == _quality) current = i;
            SetQuality(order[(current + 1) % order.Length]);
        }
        internal void SetQuality(int quality)
        {
            quality = Mathf.Clamp(quality, 0, 4);
            if (_quality == quality) return;
            _quality = quality;
            _jitterIndex = 0;
            RestoreJitteredProjection();
            ApplySettings();
            if (_feature != null)
            {
                _feature.ResetHistory();
                _feature.RetryAfterFailure();
            }
            ResetCameraHistory();
            Plugin.SetStatus("DLSS MODE: " + QualityName, "Render scale updated. DLSS history and context will be recreated for the selected mode.");
        }
        internal void SetSharpness(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Abs(_sharpness - value) < 0.005f) return;
            _sharpness = value;
            Plugin.SetStatus("DLSS SHARPNESS SETTING", "Sharpness metadata updated.");
        }
        internal void SetPresetIndex(int index)
        {
            index = Mathf.Clamp(index, 0, 4);
            if (_presetmode == index) return;
            _presetmode = index;
            if (_feature != null)
            {
                _feature.ResetHistory();
                _feature.RetryAfterFailure();
            }
            Plugin.SetStatus("DLSS PRESET: " + PresetName, "The DLSS context will be recreated with the selected model preset.");
        }
        internal int PresetIndex { get { return _presetmode; } }
        internal bool IsDeviceReady { get { return _deviceReady; } }
        internal bool HasValidInputs { get { return _hasValidUrpInputs; } }
        internal string GraphicsApi { get { return SystemInfo.graphicsDeviceType.ToString(); } }
        internal string GpuName { get { return SystemInfo.graphicsDeviceName; } }
        internal float RenderScale { get { return _pipelineAsset == null ? 1f : _pipelineAsset.renderScale; } }
        private void ResetCameraHistory()
        {
            if (_camera == null) return;
            UniversalAdditionalCameraData cameraData = _camera.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData != null) cameraData.resetHistory = true;
        }
        private string QualityName
        {
            get { return _quality == 3 ? "DLAA (NATIVE)" : (_quality == 4 ? "ULTRA QUALITY" : (_quality == 2 ? "QUALITY" : (_quality == 1 ? "BALANCED" : "PERFORMANCE"))); }
        }
        public void RefreshSetup()
        {
            RefreshSetupInternal(true);
        }
        private void RefreshSetupInternal(bool force)
        {
            if (!_deviceReady)
            {
                if (_setupFailed && !force) return;
                _setupFailed = false;
                InitializeNvidia();
                if (!_deviceReady) return;
            }
            Camera candidate = Camera.main;
            if (candidate == null)
            {
                Plugin.SetStatus("WAITING FOR MAIN CAMERA", "NVIDIA DLSS is ready; waiting for the active gameplay camera.");
                return;
            }
            UniversalAdditionalCameraData cameraData = candidate.GetComponent<UniversalAdditionalCameraData>();
            if (cameraData == null)
            {
                Plugin.SetStatus("URP CAMERA DATA MISSING", "The selected camera does not have UniversalAdditionalCameraData. DLSS is not being applied.");
                return;
            }
            ScriptableRenderer currentRenderer = cameraData.scriptableRenderer;
            if (currentRenderer == null)
            {
                Plugin.SetStatus("URP RENDERER UNAVAILABLE", "The main camera has no active ScriptableRenderer.");
                return;
            }
            if (_feature == null)
            {
                _feature = ScriptableObject.CreateInstance<DLSSRendererFeature>();
                _feature.name = "Stellar Drive DLSS Super Resolution";
                _feature.Initialize(_device, this);
                _feature.Create();
                _feature.SetActive(false);
            }
            List<ScriptableRendererFeature> currentFeatures = GetFeatures(currentRenderer);
            if (currentFeatures == null)
            {
                Plugin.SetStatus("URP FEATURE INJECTION FAILED", "Could not access the renderer feature list in this URP renderer.");
                return;
            }
            if (_renderer != currentRenderer || !currentFeatures.Contains(_feature))
            {
                if (_renderer != null)
                {
                    List<ScriptableRendererFeature> oldFeatures = GetFeatures(_renderer);
                    if (oldFeatures != null) oldFeatures.Remove(_feature);
                }
                if (!currentFeatures.Contains(_feature)) currentFeatures.Add(_feature);
                _renderer = currentRenderer;
                _feature.SetTargetCamera(candidate);
                Plugin.SetStatus("URP DLSS FEATURE INSTALLED", "Requesting camera color, depth and motion vectors; waiting for valid RenderGraph resources.");
            }
            if (_camera != candidate)
            {
                _camera = candidate;
                if (!_savedCameraSettings)
                {
                    _originalRequiresColorTexture = cameraData.requiresColorTexture;
                    _originalRequiresDepthTexture = cameraData.requiresDepthTexture;
                    _originalDepthTextureMode = _camera.depthTextureMode;
                    _savedCameraSettings = true;
                }
                cameraData.requiresColorTexture = true;
                cameraData.requiresDepthTexture = true;
                cameraData.resetHistory = true;
                _camera.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.MotionVectors;
                _feature.SetTargetCamera(_camera);
                SavePipelineSettings();
            }
            ApplySettings();
            _feature.SetDLSSActive(_enabled);
        }
        internal void ReportPassStatus(string status, string detail)
        {
            Plugin.SetStatus(status, detail);
        }
        internal void MarkValidUrpInputs()
        {
            if (_hasValidUrpInputs) return;
            _hasValidUrpInputs = true;
            ApplySettings();
            Plugin.SetStatus("URP INPUTS READY", "Camera color, depth and motion vectors are present. Applying DLSS render scale.");
        }
        internal void MarkMissingUrpInputs()
        {
            if (!_hasValidUrpInputs) return;
            _hasValidUrpInputs = false;
            if (_feature != null) _feature.ResetHistory();
            ApplySettings();
            Plugin.SetStatus("URP INPUTS UNAVAILABLE", "Disabled the reduced render scale to preserve native-resolution rendering; waiting for color, depth and motion vectors.");
        }
        internal GraphicsDevice Device { get { return _device; } }
        internal bool IsEnabled { get { return _enabled; } }
        internal bool EvaluateDlss { get { return _evaluatedlss; } }
        internal int Quality { get { return _quality; } }
        internal float Sharpness { get { return _sharpness; } }
        internal string QualityMode { get { return QualityName; } }
        internal string PresetName { get { return _presetmode == 1 ? "K" : (_presetmode == 2 ? "J" : (_presetmode == 3 ? "L" : (_presetmode == 4 ? "M" : "DEFAULT"))); } }
        internal DLSSPreset Preset { get { return _presetmode == 1 ? DLSSPreset.Preset_K : (_presetmode == 2 ? DLSSPreset.Preset_J : (_presetmode == 3 ? DLSSPreset.Preset_L : (_presetmode == 4 ? DLSSPreset.Preset_M : DLSSPreset.Preset_Default))); } }
        internal float MotionSignX { get { return (_motionmode == 1 || _motionmode == 3) ? 1f : -1f; } }
        internal float MotionSignY { get { return (_motionmode == 1 || _motionmode == 2) ? 1f : -1f; } }
        internal float JitterSignX { get { return (_jittermode == 1 || _jittermode == 2) ? -1f : 1f; } }
        internal float JitterSignY { get { return (_jittermode == 1 || _jittermode == 3) ? -1f : 1f; } }
        internal float CurrentJitterX { get { return _currentJitterX * JitterSignX; } }
        internal float CurrentJitterY { get { return _currentJitterY * JitterSignY; } }
        private void InitializeNvidia()
        {
            try
            {
                if (!NativeRuntime.Install())
                {
                    Fail("NATIVE RUNTIME UNAVAILABLE", "The embedded NVIDIA runtime could not be installed.");
                    return;
                }
                if (!SystemInfo.graphicsDeviceVendor.ToLowerInvariant().Contains("nvidia"))
                {
                    Fail("NVIDIA GPU NOT ACTIVE", "Unity reports GPU '" + SystemInfo.graphicsDeviceName + "'. Start the game using a supported NVIDIA GPU.");
                    return;
                }
                int api = (int)SystemInfo.graphicsDeviceType;
                if (api != 2 && api != 18)
                {
                    Fail("UNSUPPORTED GRAPHICS API", "Unity reports " + SystemInfo.graphicsDeviceType + ". This integration requires Direct3D 11 or Direct3D 12.");
                    return;
                }
                string gameRoot = Path.GetDirectoryName(Application.dataPath);
                string nvPlugin = Path.Combine(gameRoot, "NVUnityPlugin.dll");
                string ngx = Path.Combine(gameRoot, "nvngx_dlss.dll");
                if (!File.Exists(nvPlugin))
                {
                    string pluginDir = Path.Combine(Application.dataPath, "Plugins", "x86_64");
                    string alternate = Path.Combine(pluginDir, "NVUnityPlugin.dll");
                    if (File.Exists(alternate)) File.Copy(alternate, nvPlugin, false);
                }
                if (!File.Exists(ngx))
                {
                    string pluginDir = Path.Combine(Application.dataPath, "Plugins", "x86_64");
                    string alternate = Path.Combine(pluginDir, "nvngx_dlss.dll");
                    if (File.Exists(alternate)) File.Copy(alternate, ngx, false);
                }
                if (!File.Exists(nvPlugin) || !File.Exists(ngx))
                {
                    Fail("NVIDIA NATIVE RUNTIME MISSING", "Expected NVUnityPlugin.dll and nvngx_dlss.dll beside StellarDrive.exe. Rebuild the mod with its embedded native runtime.");
                    return;
                }
                SetDllDirectory(gameRoot);
                IntPtr ngxHandle = LoadLibrary(ngx);
                if (ngxHandle == IntPtr.Zero)
                {
                    Fail("DLSS RUNTIME LOAD FAILED", "Windows could not load nvngx_dlss.dll. Win32 error " + Marshal.GetLastWin32Error() + ". Check the native package, its dependencies and file version.");
                    return;
                }
                bool loaded = NVUnityPlugin.IsLoaded();
                if (!loaded)
                loaded = NVUnityPlugin.Load() || NVUnityPlugin.IsLoaded();
                if (!loaded)
                {
                    Fail("NVUNITYPLUGIN LOAD FAILED", "NVUnityPlugin.dll exists, but Unity's NVIDIA module did not load it. Native DLL version or dependency mismatch is likely.");
                    return;
                }
                string nativeDirectory = gameRoot;
                if (!nativeDirectory.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                nativeDirectory += Path.DirectorySeparatorChar;
                _device = GraphicsDevice.device;
                if (_device == null)
                _device = GraphicsDevice.CreateGraphicsDevice("4689730", nativeDirectory);
                if (_device == null)
                {
                    Fail("NVIDIA GRAPHICS DEVICE FAILED", "GraphicsDevice.CreateGraphicsDevice returned null.");
                    return;
                }
                if (!_device.IsFeatureAvailable(GraphicsDeviceFeature.DLSS))
                {
                    Fail("DLSS NOT AVAILABLE", "Unity's NVIDIA device did not report DLSS support. Check driver and NGX runtime compatibility.");
                    return;
                }
                _deviceReady = true;
                _setupFailed = false;
                Plugin.SetStatus("DLSS FEATURE AVAILABLE", SystemInfo.graphicsDeviceName + " | " + SystemInfo.graphicsDeviceType + " | Unity NVIDIA plugin " + GraphicsDevice.version + ". Preparing URP render pass.");
            }
            catch (Exception ex)
            {
                Fail("NVIDIA INITIALISATION EXCEPTION", ex.GetType().Name + ": " + ex.Message);
            }
        }
        private void Fail(string status, string detail)
        {
            _setupFailed = true;
            _deviceReady = false;
            Plugin.SetStatus(status, detail);
        }
        private List<ScriptableRendererFeature> GetFeatures(ScriptableRenderer renderer)
        {
            if (renderer == null || RendererFeaturesField == null) return null;
            return RendererFeaturesField.GetValue(renderer) as List<ScriptableRendererFeature>;
        }
        private void SavePipelineSettings()
        {
            _pipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipelineAsset == null || _savedPipelineSettings) return;
            _originalRenderScale = _pipelineAsset.renderScale;
            _originalMsaa = _pipelineAsset.msaaSampleCount;
            _originalUpscalingFilter = _pipelineAsset.upscalingFilter;
            if (_camera != null)
            {
                UniversalAdditionalCameraData data = _camera.GetComponent<UniversalAdditionalCameraData>();
                if (data != null) _originalAntialiasing = data.antialiasing;
            }
            _savedPipelineSettings = true;
        }
        private void ApplySettings()
        {
            if (_pipelineAsset == null)
            _pipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipelineAsset == null) return;
            if (!_savedPipelineSettings) SavePipelineSettings();
            if (_enabled && _deviceReady && _hasValidUrpInputs)
            {
                _pipelineAsset.renderScale = _quality == 3 ? 1f : (_quality == 4 ? 0.7778f : (_quality == 2 ? 0.6667f : (_quality == 1 ? 0.58f : 0.5f)));
                _pipelineAsset.msaaSampleCount = 1;
                _pipelineAsset.upscalingFilter = (UpscalingFilterSelection)1;
                if (_camera != null)
                {
                    UniversalAdditionalCameraData data = _camera.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null) data.antialiasing = (AntialiasingMode)0;
                }
            }
            else if (_savedPipelineSettings)
            {
                _pipelineAsset.renderScale = _originalRenderScale;
                _pipelineAsset.msaaSampleCount = _originalMsaa;
                _pipelineAsset.upscalingFilter = _originalUpscalingFilter;
                if (_camera != null)
                {
                    UniversalAdditionalCameraData data = _camera.GetComponent<UniversalAdditionalCameraData>();
                    if (data != null) data.antialiasing = _originalAntialiasing;
                }
            }
            UpdateMipBias();
        }
        private void OnDestroy()
        {
            RestoreJitteredProjection();
            if (_mipbiasapplied) ApplyMipBias(false, 0f);
            if (_feature != null)
            {
                _feature.SetDLSSActive(false);
                if (_renderer != null)
                {
                    List<ScriptableRendererFeature> features = GetFeatures(_renderer);
                    if (features != null) features.Remove(_feature);
                }
                _feature.DisposeFeature();
                Destroy(_feature);
            }
            if (_savedPipelineSettings) ApplyRestoreSettings();
        }
        private void ApplyRestoreSettings()
        {
            if (_pipelineAsset != null)
            {
                _pipelineAsset.renderScale = _originalRenderScale;
                _pipelineAsset.msaaSampleCount = _originalMsaa;
                _pipelineAsset.upscalingFilter = _originalUpscalingFilter;
            }
            if (_camera != null)
            {
                UniversalAdditionalCameraData data = _camera.GetComponent<UniversalAdditionalCameraData>();
                if (data != null)
                {
                    data.antialiasing = _originalAntialiasing;
                    if (_savedCameraSettings)
                    {
                        data.requiresColorTexture = _originalRequiresColorTexture;
                        data.requiresDepthTexture = _originalRequiresDepthTexture;
                    }
                }
                if (_savedCameraSettings) _camera.depthTextureMode = _originalDepthTextureMode;
            }
        }
    }

    // -----------------------------------------------------------------------------

    // DLSSMenu.cs

    // -----------------------------------------------------------------------------

    internal static class DLSSMenu
    {
        private const int WindowId = 0x53444C;
        private static bool _open;
        private static bool _positioned;
        private static int _tab;
        private static Rect _window = new Rect(180f, 100f, 480f, 300f);
        private static Vector2 _scroll;
        private static DLSSController _controller;
        private static bool _savedCursorVisible;
        private static CursorLockMode _savedCursorLock;
        private static bool _hasSavedCursorState;
        private static Mouse _capturedMouse;
        private static bool _mouseWasEnabled;
        private static readonly string[] Tabs = { "Upscaling", "Graphics" };
        private static readonly string[] QualityLabels = { "DLAA", "Ultra Quality", "Quality", "Balanced", "Performance" };
        private static readonly int[] QualityValues = { 3, 4, 2, 1, 0 };
        private static readonly string[] PresetLabels = { "Default", "K", "J", "L", "M" };
        private static readonly string[] CloudLabels = { "50%", "75%", "100%" };
        private static readonly string[] ThemeLabels = { "Original", "Cinematic", "Vibrant", "Cold", "Warm", "Sci-Fi", "Noir" };
        internal static bool IsOpen { get { return _open; } }
        internal static void Toggle()
        {
            if (_open) { Close(); return; }
            _savedCursorVisible = Cursor.visible;
            _savedCursorLock = Cursor.lockState;
            _hasSavedCursorState = true;
            _capturedMouse = Mouse.current;
            _mouseWasEnabled = _capturedMouse != null && _capturedMouse.enabled;
            if (_mouseWasEnabled) InputSystem.DisableDevice(_capturedMouse);
            _open = true;
            _positioned = false;
            MaintainCursor();
        }
        internal static void Close()
        {
            if (!_open) return;
            _open = false;
            if (_capturedMouse != null && _mouseWasEnabled && !_capturedMouse.enabled)
            {
                try { InputSystem.EnableDevice(_capturedMouse); } catch { }
            }
            _capturedMouse = null;
            if (_hasSavedCursorState)
            {
                Cursor.lockState = _savedCursorLock;
                Cursor.visible = _savedCursorVisible;
                _hasSavedCursorState = false;
            }
        }
        internal static void MaintainCursor()
        {
            if (!_open) return;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }
        internal static void Draw(DLSSController controller)
        {
            _controller = controller;
            MaintainCursor();
            if (!_open) return;
            if (!_positioned)
            {
                float width = Mathf.Min(480f, Mathf.Max(360f, Screen.width - 32f));
                float height = Mathf.Min(300f, Mathf.Max(240f, Screen.height - 32f));
                _window = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
                _positioned = true;
            }
            _window.width = Mathf.Min(_window.width, Screen.width - 24f);
            _window.height = Mathf.Min(_window.height, Screen.height - 24f);
            _window.x = Mathf.Clamp(_window.x, 12f, Mathf.Max(12f, Screen.width - _window.width - 12f));
            _window.y = Mathf.Clamp(_window.y, 12f, Mathf.Max(12f, Screen.height - _window.height - 12f));
            _window = GUI.Window(WindowId, _window, DrawWindow, "Stellar Drive  /  DLSS");
        }
        private static void DrawWindow(int id)
        {
            GUILayout.BeginHorizontal();
            _tab = GUILayout.Toolbar(_tab, Tabs, GUILayout.Height(24f));
            if (GUILayout.Button("×", GUILayout.Width(28f), GUILayout.Height(24f))) Close();
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);
            _scroll = GUILayout.BeginScrollView(_scroll);
            if (_tab == 0) DrawUpscaling();
            else DrawGraphics();
            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
        }
        private static void DrawUpscaling()
        {
            GUILayout.Label("DLSS SUPER RESOLUTION", GUI.skin.label);
            if (_controller == null) return;
            bool enabled = GUILayout.Toggle(_controller.IsEnabled, "Enable NVIDIA DLSS / DLAA");
            if (enabled != _controller.IsEnabled) _controller.SetEnabled(enabled);
            GUILayout.Space(8f);
            GUILayout.Label("Quality mode");
            int selected = 0;
            for (int i = 0; i < QualityValues.Length; i++) if (QualityValues[i] == _controller.Quality) selected = i;
            int next = GUILayout.SelectionGrid(selected, QualityLabels, 5);
            if (next != selected) _controller.SetQuality(QualityValues[next]);
            GUILayout.Space(8f);
            GUILayout.Label("Model preset");
            next = GUILayout.SelectionGrid(_controller.PresetIndex, PresetLabels, 5);
            if (next != _controller.PresetIndex) _controller.SetPresetIndex(next);
        }
        private static void DrawGraphics()
        {
            bool cinematic = GUILayout.Toggle(GraphicsOverhaul.Enabled, "Cinematic colour");
            if (cinematic != GraphicsOverhaul.Enabled) GraphicsOverhaul.SetEnabled(cinematic);
            bool shaderpack = GUILayout.Toggle(ShaderPack.Enabled, "Shader pack (motion blur, lens flare)");
            if (shaderpack != ShaderPack.Enabled) ShaderPack.SetEnabled(shaderpack);
            GUILayout.Space(8f);
            GUILayout.Label("Colour profile");
            int index = Mathf.Clamp(VisualThemes.ThemeIndex, 0, ThemeLabels.Length - 1);
            int next = GUILayout.SelectionGrid(index, ThemeLabels, 4);
            if (next != index) VisualThemes.SetTheme(next);
            GUILayout.Space(8f);
            GUILayout.Label("Cloud resolution");
            index = Mathf.Clamp(QualityBoost.CloudIndex, 0, CloudLabels.Length - 1);
            next = GUILayout.SelectionGrid(index, CloudLabels, 3);
            if (next != index) QualityBoost.SetCloudIndex(next);
            GUILayout.Space(8f);
            GUILayout.Label("Quality tier: " + GraphicsTier.Name + "  |  next launch: " + GraphicsTier.NextName);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Raise tier next launch")) GraphicsTier.RequestHigher();
            if (GUILayout.Button("Lower tier next launch")) GraphicsTier.RequestLower();
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            if (GUILayout.Button("Refresh planet materials and lighting")) PlanetRenderingOverhaul.Refresh();
            GUILayout.Label("Planet rendering: " + PlanetRenderingOverhaul.State, GUI.skin.label);
        }
    }

    // -----------------------------------------------------------------------------

    // DLSSRendererFeature.cs

    // -----------------------------------------------------------------------------
    public sealed class DLSSRendererFeature : ScriptableRendererFeature
    {
        private static readonly PropertyInfo UniversalCameraDataProperty = typeof(CameraData).GetProperty("universalCameraData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private Camera _targetCamera;
        private DLSSController _owner;
        private DLSSPass _pass;
        private bool _isActive;
        public void Initialize(GraphicsDevice device, DLSSController owner)
        {
            _owner = owner;
            _pass = new DLSSPass(device, owner);
        }
        public void SetTargetCamera(Camera camera) { _targetCamera = camera; }
        public override void Create()
        {
            if (_pass == null && _owner != null)
            _pass = new DLSSPass(_owner.Device, _owner);
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_targetCamera != null && renderingData.cameraData.camera == _targetCamera)
            {
                RenderTextureDescriptor targetDescriptor = renderingData.cameraData.cameraTargetDescriptor;
                FarDepthFix.RecordTargetSize(_targetCamera, targetDescriptor.width, targetDescriptor.height);
            }
            if (_pass == null || _pass.IsFailed || _targetCamera == null || _owner == null || !_owner.IsEnabled)
            return;
            if (renderingData.cameraData.camera != _targetCamera)
            return;
            if (UniversalCameraDataProperty != null)
            {
                object boxedcameradata = renderingData.cameraData;
                UniversalCameraData universalcameradata = UniversalCameraDataProperty.GetValue(boxedcameradata, null) as UniversalCameraData;
                if (universalcameradata != null) _owner.ApplyJitter(universalcameradata);
            }
            renderer.EnqueuePass(_pass);
        }
        public void SetDLSSActive(bool active)
        {
            if (_isActive == active) return;
            _isActive = active;
            SetActive(active);
            if (_pass != null)
            {
                if (!active) _pass.DisposeContext();
                else _pass.ClearFailure();
            }
        }
        public void ResetHistory()
        {
            if (_pass != null) _pass.ResetHistory();
        }
        public void RetryAfterFailure()
        {
            if (_pass != null) _pass.ClearFailure();
        }
        public void DisposeFeature()
        {
            if (_pass != null) _pass.DisposeContext();
        }
        protected override void Dispose(bool disposing)
        {
            if (_pass != null) _pass.DisposeContext();
            base.Dispose(disposing);
        }
        private sealed class DLSSPass : ScriptableRenderPass
        {
            private sealed class PassData
            {
                public DLSSPass Owner;
                public bool ReinitializeContext;
                public uint InputWidth;
                public uint InputHeight;
                public uint OutputWidth;
                public uint OutputHeight;
                public bool InputIsHDR;
                public GraphicsFormat InputFormat;
                public bool InvertedDepth;
                public bool MotionVectorsLowResolution;
                public int Quality;
                public DLSSPreset Preset;
                public float JitterX;
                public float JitterY;
                public TextureHandle ColorInput;
                public TextureHandle Depth;
                public TextureHandle MotionVectors;
                public TextureHandle ColorOutput;
                public TextureHandle ColorCopy;
                public TextureHandle ColorFinal;
            }
            private readonly GraphicsDevice _device;
            private readonly DLSSController _owner;
            private DLSSContext _context;
            private uint _inputWidth;
            private uint _inputHeight;
            private uint _outputWidth;
            private uint _outputHeight;
            private int _quality = -1;
            private DLSSPreset _preset = DLSSPreset.Preset_Default;
            private bool _hdr;
            private GraphicsFormat _inputFormat;
            private bool _motionVectorsLowResolution;
            private bool _resetHistory = true;
            private bool _reportedNoResources;
            private bool _reportedspatialonly;
            private bool _executionFailed;
            private int _executedFrames;
            public DLSSPass(GraphicsDevice device, DLSSController owner)
            {
                _device = device;
                _owner = owner;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                profilingSampler = new ProfilingSampler("Stellar Drive DLSS Super Resolution");
                ConfigureInput((ScriptableRenderPassInput)9);
                requiresIntermediateTexture = true;
            }
            public bool IsFailed { get { return _executionFailed; } }
            public void ResetHistory() { _resetHistory = true; }
            public void ClearFailure() { _executionFailed = false; _reportedNoResources = false; }
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_owner == null || !_owner.IsEnabled || _device == null || _executionFailed)
                return;
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer)
                {
                    _owner.MarkMissingUrpInputs();
                    return;
                }
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                TextureHandle color = resources.activeColorTexture;
                TextureHandle depth = resources.cameraDepthTexture.IsValid() ? resources.cameraDepthTexture : resources.cameraDepth;
                TextureHandle motion = resources.motionVectorColor;
                if (!color.IsValid() || !depth.IsValid() || !motion.IsValid())
                {
                    if (!_reportedNoResources)
                    {
                        _reportedNoResources = true;
                        _owner.MarkMissingUrpInputs();
                        _owner.ReportPassStatus("WAITING FOR URP INPUTS", "URP has not supplied camera color, depth and motion vectors together. Native-resolution fallback is active.");
                    }
                    return;
                }
                _reportedNoResources = false;
                TextureDesc sourceDesc = color.GetDescriptor(renderGraph);
                int inputWidth = Math.Max(sourceDesc.width, 1);
                int inputHeight = Math.Max(sourceDesc.height, 1);
                int outputWidth = Math.Max(cameraData.camera.pixelWidth, 1);
                int outputHeight = Math.Max(cameraData.camera.pixelHeight, 1);
                if ((int)sourceDesc.msaaSamples > 1)
                {
                    _owner.MarkMissingUrpInputs();
                    _owner.ReportPassStatus("MSAA INPUT UNSUPPORTED", "DLSS needs a resolved single-sample color input. URP still exposes " + sourceDesc.msaaSamples + ". MSAA has been disabled for the next frame; native-resolution fallback is active.");
                    return;
                }
                TextureDesc depthDesc = depth.GetDescriptor(renderGraph);
                TextureDesc motionDesc = motion.GetDescriptor(renderGraph);
                if (depthDesc.width != inputWidth || depthDesc.height != inputHeight)
                {
                    _owner.MarkMissingUrpInputs();
                    _owner.ReportPassStatus("DEPTH RESOLUTION MISMATCH", "DLSS requires depth at the same resolution as the input color. Color=" + inputWidth + "x" + inputHeight + ", depth=" + depthDesc.width + "x" + depthDesc.height + ". Native-resolution fallback is active.");
                    return;
                }
                bool inputIsUpscaled = inputWidth < outputWidth || inputHeight < outputHeight;
                bool motionMatchesInput = motionDesc.width == inputWidth && motionDesc.height == inputHeight;
                bool motionMatchesOutput = motionDesc.width == outputWidth && motionDesc.height == outputHeight;
                bool motionLowResolution = inputIsUpscaled && motionMatchesInput;
                bool motionFullResolution = motionMatchesOutput;
                if (!motionLowResolution && !motionFullResolution)
                {
                    _owner.MarkMissingUrpInputs();
                    _owner.ReportPassStatus("MOTION VECTOR RESOLUTION UNSUPPORTED", "Motion vectors must match either input color or output resolution. Motion=" + motionDesc.width + "x" + motionDesc.height + ". Native-resolution fallback is active.");
                    return;
                }
                _owner.MarkValidUrpInputs();
                bool dlaa = _owner.Quality == 3;
                bool sizesReady = dlaa ? (inputWidth == outputWidth && inputHeight == outputHeight)
                : (inputWidth < outputWidth && inputHeight < outputHeight);
                if (!sizesReady)
                {
                    if (_context == null)
                    _owner.ReportPassStatus("DLSS READY; WAITING FOR UPSCALED INPUT", "URP render scale has just been applied. The matching input size arrives on the next frame.");
                    return;
                }
                GraphicsFormat sourceformat = sourceDesc.colorFormat;
                if (sourceformat == GraphicsFormat.None || GraphicsFormatUtility.IsDepthStencilFormat(sourceformat))
                sourceformat = cameraData.cameraTargetDescriptor.graphicsFormat;
                if (sourceformat == GraphicsFormat.None || GraphicsFormatUtility.IsDepthStencilFormat(sourceformat))
                {
                    _owner.MarkMissingUrpInputs();
                    _owner.ReportPassStatus("DLSS INPUT FORMAT UNSUPPORTED", "URP's active camera color texture did not expose a valid color format. Native-resolution rendering remains active.");
                    return;
                }
                bool hdr = GraphicsFormatUtility.IsHDRFormat(sourceformat);
                GraphicsFormat outputformat = GraphicsFormat.R16G16B16A16_SFloat;
                bool reinitialize = NeedsReinitialize((uint)inputWidth, (uint)inputHeight, (uint)outputWidth, (uint)outputHeight, _owner.Quality, hdr, sourceformat, motionLowResolution, _owner.Preset);
                TextureDesc outputDesc = sourceDesc;
                outputDesc.width = outputWidth;
                outputDesc.height = outputHeight;
                outputDesc.format = outputformat;
                if (outputDesc.format == GraphicsFormat.None ||
                GraphicsFormatUtility.IsDepthStencilFormat(outputDesc.format) ||
                !SystemInfo.IsFormatSupported(outputDesc.format, FormatUsage.LoadStore))
                {
                    SuspendForInvalidOutput("DLSS OUTPUT FORMAT UNSUPPORTED",
                    "Camera target format " + sourceformat + " produced output format " + outputDesc.format +
                    ". Depth/stencil formats and formats without LoadStore support cannot be DLSS color outputs.");
                    return;
                }
                outputDesc.msaaSamples = (MSAASamples)1;
                outputDesc.useMipMap = false;
                outputDesc.autoGenerateMips = false;
                outputDesc.useDynamicScale = false;
                outputDesc.enableRandomWrite = true;
                outputDesc.clearBuffer = false;
                outputDesc.discardBuffer = false;
                outputDesc.anisoLevel = 0;
                outputDesc.filterMode = FilterMode.Bilinear;
                outputDesc.name = "_StellarDriveDLSSOutput";
                TextureHandle output = renderGraph.CreateTexture(outputDesc);
                if (!output.IsValid())
                {
                    SuspendForInvalidOutput("DLSS OUTPUT ALLOCATION FAILED",
                    "URP RenderGraph could not allocate a color UAV for " + outputWidth + "x" + outputHeight +
                    " using " + outputDesc.format + ". The pass has been disabled to prevent per-frame allocation errors.");
                    return;
                }
                TextureDesc copydesc = outputDesc;
                copydesc.width = inputWidth;
                copydesc.height = inputHeight;
                copydesc.enableRandomWrite = false;
                copydesc.name = "_StellarDriveDLSSInput";
                TextureHandle colorcopy = renderGraph.CreateTexture(copydesc);
                TextureDesc finaldesc = outputDesc;
                finaldesc.enableRandomWrite = false;
                finaldesc.name = "_StellarDriveDLSSColor";
                TextureHandle colorfinal = renderGraph.CreateTexture(finaldesc);
                PassData passData;
                using (var builder = renderGraph.AddUnsafePass<PassData>("Stellar Drive DLSS", out passData, profilingSampler))
                {
                    passData.Owner = this;
                    passData.ReinitializeContext = reinitialize;
                    passData.InputWidth = (uint)inputWidth;
                    passData.InputHeight = (uint)inputHeight;
                    passData.OutputWidth = (uint)outputWidth;
                    passData.OutputHeight = (uint)outputHeight;
                    passData.InputIsHDR = hdr;
                    passData.InputFormat = sourceformat;
                    passData.InvertedDepth = SystemInfo.usesReversedZBuffer;
                    passData.MotionVectorsLowResolution = motionLowResolution;
                    passData.Quality = _owner.Quality;
                    passData.Preset = _owner.Preset;
                    passData.JitterX = _owner.CurrentJitterX;
                    passData.JitterY = _owner.CurrentJitterY;
                    passData.ColorInput = color;
                    passData.Depth = depth;
                    passData.MotionVectors = motion;
                    passData.ColorOutput = output;
                    passData.ColorCopy = colorcopy;
                    passData.ColorFinal = colorfinal;
                    builder.UseTexture(passData.ColorInput, AccessFlags.Read);
                    builder.UseTexture(passData.Depth, AccessFlags.Read);
                    builder.UseTexture(passData.MotionVectors, AccessFlags.Read);
                    builder.UseTexture(passData.ColorOutput, AccessFlags.WriteAll);
                    builder.UseTexture(passData.ColorCopy, AccessFlags.WriteAll);
                    builder.UseTexture(passData.ColorFinal, AccessFlags.WriteAll);
                    builder.AllowGlobalStateModification(true);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc<PassData>(ExecutePass);
                }
                resources.cameraColor = colorfinal;
            }
            private void SuspendForInvalidOutput(string status, string detail)
            {
                _executionFailed = true;
                _owner.MarkMissingUrpInputs();
                _owner.ReportPassStatus(status, detail + " DLSS is suspended and native-resolution rendering has been restored. Toggle DLSS off and on from the F8 Upscaling page only after correcting the source format.");
            }
            private bool NeedsReinitialize(uint iw, uint ih, uint ow, uint oh, int quality, bool hdr, GraphicsFormat format, bool motionLowResolution, DLSSPreset preset)
            {
                return _context == null || _inputWidth != iw || _inputHeight != ih || _outputWidth != ow || _outputHeight != oh ||
                _quality != quality || _preset != preset || _hdr != hdr || _inputFormat != format || _motionVectorsLowResolution != motionLowResolution;
            }
            private static void ExecutePass(PassData data, UnsafeGraphContext context)
            {
                data.Owner.Execute(data, context);
            }
            private void Execute(PassData data, UnsafeGraphContext context)
            {
                CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                try
                {
                    RTHandle colorHandle = data.ColorInput;
                    RTHandle depthHandle = data.Depth;
                    RTHandle motionHandle = data.MotionVectors;
                    RTHandle outputHandle = data.ColorOutput;
                    RTHandle copyhandle = data.ColorCopy;
                    if (colorHandle == null || depthHandle == null || motionHandle == null || outputHandle == null || copyhandle == null ||
                    copyhandle.rt == null || colorHandle.rt == null || depthHandle.rt == null || motionHandle.rt == null || outputHandle.rt == null)
                    throw new InvalidOperationException("RenderGraph did not resolve one or more DLSS textures to RenderTextures.");
                    Texture colorTexture = colorHandle.rt;
                    Texture depthTexture = depthHandle.rt;
                    Texture motionTexture = motionHandle.rt;
                    Texture outputTexture = outputHandle.rt;
                    if (outputHandle.rt.graphicsFormat == GraphicsFormat.None ||
                    GraphicsFormatUtility.IsDepthStencilFormat(outputHandle.rt.graphicsFormat) ||
                    outputHandle.rt.depth > 0)
                    throw new InvalidOperationException("DLSS output resolved to a depth/stencil texture instead of a color UAV (" +
                    outputHandle.rt.graphicsFormat + ", depth bits=" + outputHandle.rt.depth + ").");
                    cmd.Blit(colorTexture, outputTexture);
                    if (!_owner.EvaluateDlss)
                    {
                        if (!_reportedspatialonly)
                        {
                            _reportedspatialonly = true;
                            _owner.ReportPassStatus("SPATIAL UPSCALE ONLY", "DLSS evaluation is off. Enable the NVIDIA reconstruction path in the F8 menu. color=" + colorHandle.rt.graphicsFormat + " " + colorHandle.rt.width + "x" + colorHandle.rt.height + ", depth=" + depthHandle.rt.graphicsFormat + " " + depthHandle.rt.width + "x" + depthHandle.rt.height + ", motion=" + motionHandle.rt.graphicsFormat + " " + motionHandle.rt.width + "x" + motionHandle.rt.height + ", output=" + outputHandle.rt.graphicsFormat + " " + outputHandle.rt.width + "x" + outputHandle.rt.height + ", hdr=" + data.InputIsHDR + ", mvlowres=" + data.MotionVectorsLowResolution);
                        }
                        return;
                    }
                    _reportedspatialonly = false;
                    cmd.Blit(colorTexture, copyhandle.rt);
                    if (data.ReinitializeContext)
                    {
                        DestroyContext(cmd);
                        CreateContext(cmd, data);
                    }
                    if (_context == null || _device == null)
                    return;
                    DLSSCommandExecutionData execution = default(DLSSCommandExecutionData);
                    float mvwidth = data.MotionVectorsLowResolution ? (float)data.InputWidth : (float)data.OutputWidth;
                    float mvheight = data.MotionVectorsLowResolution ? (float)data.InputHeight : (float)data.OutputHeight;
                    execution.mvScaleX = _owner.MotionSignX * mvwidth;
                    execution.mvScaleY = _owner.MotionSignY * mvheight;
                    execution.subrectOffsetX = 0;
                    execution.subrectOffsetY = 0;
                    execution.subrectWidth = data.InputWidth;
                    execution.subrectHeight = data.InputHeight;
                    execution.jitterOffsetX = data.JitterX;
                    execution.jitterOffsetY = data.JitterY;
                    execution.sharpness = _owner.Sharpness;
                    execution.preExposure = 1f;
                    execution.invertYAxis = SystemInfo.graphicsUVStartsAtTop ? 1u : 0u;
                    execution.invertXAxis = 0u;
                    execution.reset = _resetHistory ? 1 : 0;
                    _context.executeData = execution;
                    DLSSTextureTable table = default(DLSSTextureTable);
                    table.colorInput = copyhandle.rt;
                    table.depth = depthTexture;
                    table.motionVectors = motionTexture;
                    table.colorOutput = outputTexture;
                    _device.ExecuteDLSS(cmd, _context, ref table);
                    _resetHistory = false;
                    _executedFrames++;
                    if (_executedFrames == 1)
                    {
                        _owner.ReportPassStatus("DLSS COMMAND RECORDED", "Unity's NVIDIA module accepted the DLSS command for the GPU command buffer. " + data.InputWidth + "x" + data.InputHeight + " -> " + data.OutputWidth + "x" + data.OutputHeight + ". GPU output still requires in-game visual validation.");
                    }
                }
                catch (Exception ex)
                {
                    try { DestroyContext(cmd); } catch { }
                    _executionFailed = true;
                    _owner.MarkMissingUrpInputs();
                    _owner.ReportPassStatus("DLSS PASS FAILED - SAFE FALLBACK", ex.GetType().Name + ": " + ex.Message + ". DLSS was suspended; a spatial fallback copy was recorded and native-resolution rendering restored.");
                }
                finally
                {
                    RTHandle finalhandle = data.ColorFinal;
                    RTHandle producedhandle = data.ColorOutput;
                    if (finalhandle != null && producedhandle != null && finalhandle.rt != null && producedhandle.rt != null)
                    cmd.Blit(producedhandle.rt, finalhandle.rt);
                }
            }
            private void CreateContext(CommandBuffer cmd, PassData data)
            {
                if (_device == null) return;
                DLSSCommandInitializationData init = default(DLSSCommandInitializationData);
                init.inputRTWidth = data.InputWidth;
                init.inputRTHeight = data.InputHeight;
                init.outputRTWidth = data.OutputWidth;
                init.outputRTHeight = data.OutputHeight;
                init.quality = data.Quality == 3 ? DLSSQuality.DLAA : ((data.Quality == 4 || data.Quality == 2) ? DLSSQuality.MaximumQuality : (data.Quality == 1 ? DLSSQuality.Balanced : DLSSQuality.MaximumPerformance));
                init.presetQualityMode = data.Preset;
                init.presetBalancedMode = data.Preset;
                init.presetPerformanceMode = data.Preset;
                init.presetUltraPerformanceMode = data.Preset;
                init.presetDlaaMode = data.Preset;
                init.SetFlag(DLSSFeatureFlags.IsHDR, data.InputIsHDR);
                init.SetFlag(DLSSFeatureFlags.MVLowRes, data.MotionVectorsLowResolution);
                init.SetFlag(DLSSFeatureFlags.DepthInverted, data.InvertedDepth);
                _context = _device.CreateFeature(cmd, ref init);
                if (_context == null)
                {
                    _executionFailed = true;
                    _owner.MarkMissingUrpInputs();
                    _owner.ReportPassStatus("DLSS CONTEXT CREATION FAILED - SAFE FALLBACK", "GraphicsDevice.CreateFeature returned null for " + data.InputWidth + "x" + data.InputHeight + " -> " + data.OutputWidth + "x" + data.OutputHeight + ". DLSS was suspended; a spatial fallback copy was recorded.");
                    return;
                }
                _inputWidth = data.InputWidth;
                _inputHeight = data.InputHeight;
                _outputWidth = data.OutputWidth;
                _outputHeight = data.OutputHeight;
                _quality = data.Quality;
                _preset = data.Preset;
                _hdr = data.InputIsHDR;
                _inputFormat = data.InputFormat;
                _motionVectorsLowResolution = data.MotionVectorsLowResolution;
                _resetHistory = true;
                _owner.ReportPassStatus("DLSS CONTEXT CREATED", "DLSS context created for " + data.InputWidth + "x" + data.InputHeight + " -> " + data.OutputWidth + "x" + data.OutputHeight + ". Evaluation is recorded in the same RenderGraph command buffer.");
            }
            private void DestroyContext(CommandBuffer cmd)
            {
                if (_context != null && _device != null)
                {
                    _device.DestroyFeature(cmd, _context);
                    _context = null;
                    _resetHistory = true;
                }
            }
            public void DisposeContext()
            {
                if (_context == null || _device == null) return;
                CommandBuffer cmd = new CommandBuffer();
                cmd.name = "Stellar Drive DLSS Feature Dispose";
                try
                {
                    _device.DestroyFeature(cmd, _context);
                    Graphics.ExecuteCommandBuffer(cmd);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[StellarDriveDLSS] DLSS context cleanup failed: " + ex.Message);
                }
                finally
                {
                    cmd.Release();
                    _context = null;
                    _resetHistory = true;
                }
            }
        }
    }

    // -----------------------------------------------------------------------------

    // FarDepthFix.cs

    // -----------------------------------------------------------------------------

    internal static class FarDepthFix
    {
        private const string TypeFullName = "Rendering.Features.FarDepthTextureHandler";
        private static readonly int FarDepthId = Shader.PropertyToID("_FarDepth");
        private static HarmonyLib.Harmony _harmony;
        private static int _attempts;
        private static bool _recorded;
        private static int _recPixelW, _recPixelH, _recW, _recH;
        private static float _recScale;
        internal static bool Applied;
        internal static string State = "not applied";
        internal static void TryApply()
        {
            if (Applied || _attempts >= 5) return;
            _attempts++;
            try
            {
                Type type = FindType();
                if (type == null)
                {
                    State = "handler type not found";
                    return;
                }
                MethodInfo update = type.GetMethod("Update", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo allocate = type.GetMethod("AllocateFarDepthTexture", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (update == null || allocate == null)
                {
                    State = "handler methods not found";
                    return;
                }
                MethodInfo transpiler = typeof(FarDepthFix).GetMethod("Transpiler", BindingFlags.Static | BindingFlags.NonPublic);
                MethodInfo postfix = typeof(FarDepthFix).GetMethod("AllocatePostfix", BindingFlags.Static | BindingFlags.NonPublic);
                _harmony = new HarmonyLib.Harmony("StellarDriveDLSS.FarDepthFix");
                _harmony.Patch(update, null, null, new HarmonyMethod(transpiler));
                _harmony.Patch(allocate, null, new HarmonyMethod(postfix), new HarmonyMethod(transpiler));
                Applied = true;
                State = "active";
                Plugin.SetStatus("CLOUD FIX ACTIVE", "FarDepthTextureHandler now follows the DLSS render scale, so the game's clouds keep rendering.");
            }
            catch (Exception ex)
            {
                State = "FAILED: " + ex.GetType().Name;
                Plugin.SetStatus("CLOUD FIX FAILED", ex.GetType().Name + ": " + ex.Message);
            }
        }
        private static Type FindType()
        {
            Type direct = null;
            try { direct = Assembly.Load("Rendering").GetType(TypeFullName, false); } catch { }
            if (direct != null) return direct;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types; }
                catch { continue; }
                if (types == null) continue;
                foreach (Type t in types)
                if (t != null && t.Name == "FarDepthTextureHandler") return t;
            }
            return null;
        }
        internal static void RecordTargetSize(Camera camera, int scaledWidth, int scaledHeight)
        {
            if (camera == null) return;
            _recPixelW = camera.pixelWidth;
            _recPixelH = camera.pixelHeight;
            _recScale = CurrentScale();
            _recW = Math.Max(scaledWidth, 1);
            _recH = Math.Max(scaledHeight, 1);
            _recorded = true;
        }
        private static float CurrentScale()
        {
            UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return asset == null ? 1f : asset.renderScale;
        }
        public static int ScaledWidth(Camera camera)
        {
            int pixel = camera.pixelWidth;
            float scale = CurrentScale();
            if (Mathf.Abs(scale - 1f) < 0.0001f) return pixel;
            if (_recorded && _recPixelW == pixel && Mathf.Abs(_recScale - scale) < 0.0001f) return _recW;
            return Math.Max(1, (int)(pixel * scale));
        }
        public static int ScaledHeight(Camera camera)
        {
            int pixel = camera.pixelHeight;
            float scale = CurrentScale();
            if (Mathf.Abs(scale - 1f) < 0.0001f) return pixel;
            if (_recorded && _recPixelH == pixel && Mathf.Abs(_recScale - scale) < 0.0001f) return _recH;
            return Math.Max(1, (int)(pixel * scale));
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo width = typeof(FarDepthFix).GetMethod("ScaledWidth", BindingFlags.Static | BindingFlags.Public);
            MethodInfo height = typeof(FarDepthFix).GetMethod("ScaledHeight", BindingFlags.Static | BindingFlags.Public);
            foreach (CodeInstruction instruction in instructions)
            {
                MethodInfo called = instruction.operand as MethodInfo;
                if (called != null && called.DeclaringType == typeof(Camera) &&
                (instruction.opcode == OpCodes.Callvirt || instruction.opcode == OpCodes.Call))
                {
                    if (called.Name == "get_pixelWidth")
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = width;
                    }
                    else if (called.Name == "get_pixelHeight")
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = height;
                    }
                }
                yield return instruction;
            }
        }
        private static void AllocatePostfix(object __instance)
        {
            try
            {
                FieldInfo field = __instance.GetType().GetField("_farDepthTexture", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                RenderTexture texture = field != null ? field.GetValue(__instance) as RenderTexture : null;
                if (texture == null) return;
                Material[] materials = Resources.FindObjectsOfTypeAll<Material>();
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null || material.shader == null || material.shader.FindPropertyIndex("_FarDepth") < 0) continue;
                    Texture current = material.GetTexture(FarDepthId);
                    if (current == null || current == texture || current.name == "FarDepthTexture")
                    material.SetTexture(FarDepthId, texture);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[StellarDriveDLSS] Far-depth material refresh failed: " + ex.Message);
            }
        }
    }

    // -----------------------------------------------------------------------------

    // GraphicsOverhaul.cs

    // -----------------------------------------------------------------------------

    internal static class GraphicsOverhaul
    {
        private static GameObject _host;
        private static Volume _volume;
        private static VolumeProfile _profile;
        private static bool _enabled = false;
        private static bool _ready;
        internal static string State { get { return !_ready ? "initialising" : (_enabled ? "cinematic stack ON" : "cinematic stack OFF"); } }
        internal static bool Enabled { get { return _enabled; } }
        internal static void SetEnabled(bool enabled)
        {
            if (!_ready) Initialize();
            if (!_ready || _enabled == enabled) return;
            _enabled = enabled;
            ApplyEnabled();
            Plugin.SetStatus("CINEMATIC GRAPHICS " + (_enabled ? "ON" : "OFF"), "Post-processing stack state changed from the F8 graphics menu.");
        }
        internal static void Initialize()
        {
            if (_ready) return;
            try
            {
                _host = new GameObject("StellarDrive_GraphicsOverhaul");
                UnityEngine.Object.DontDestroyOnLoad(_host);
                _volume = _host.AddComponent<Volume>();
                _volume.isGlobal = true;
                _volume.priority = 1100f;
                _volume.weight = 1f;
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _profile.name = "StellarDrive Cinematic Graphics";
                Tonemapping tone = _profile.Add<Tonemapping>(true);
                tone.mode.overrideState = true;
                tone.mode.value = TonemappingMode.ACES;
                Bloom bloom = _profile.Add<Bloom>(true);
                bloom.threshold.overrideState = true;
                bloom.threshold.value = 0.9f;
                bloom.intensity.overrideState = true;
                bloom.intensity.value = 0.8f;
                bloom.scatter.overrideState = true;
                bloom.scatter.value = 0.82f;
                bloom.highQualityFiltering.overrideState = true;
                bloom.highQualityFiltering.value = true;
                bloom.downscale.overrideState = true;
                bloom.downscale.value = BloomDownscaleMode.Half;
                bloom.maxIterations.overrideState = true;
                bloom.maxIterations.value = 8;
                bloom.tint.overrideState = true;
                bloom.tint.value = new Color(1f, 0.96f, 0.92f, 1f);
                Vignette vignette = _profile.Add<Vignette>(true);
                vignette.intensity.overrideState = true;
                vignette.intensity.value = 0.2f;
                vignette.smoothness.overrideState = true;
                vignette.smoothness.value = 0.5f;
                ChromaticAberration chromatic = _profile.Add<ChromaticAberration>(true);
                chromatic.intensity.overrideState = true;
                chromatic.intensity.value = 0.012f;
                FilmGrain grain = _profile.Add<FilmGrain>(true);
                grain.intensity.overrideState = true;
                grain.intensity.value = 0.015f;
                grain.type.overrideState = true;
                grain.type.value = FilmGrainLookup.Thin1;
                _volume.sharedProfile = _profile;
                _ready = true;
                ApplyEnabled();
                Plugin.SetStatus("CINEMATIC GRAPHICS READY", "ACES tonemapping, HDR bloom, vignette, lens aberration and film grain. Configure it in the F8 graphics menu.");
            }
            catch (Exception ex)
            {
                if (_host != null) UnityEngine.Object.Destroy(_host);
                _ready = false;
                Plugin.SetStatus("GRAPHICS STACK UNAVAILABLE", ex.GetType().Name + ": " + ex.Message);
            }
        }
        internal static void Toggle()
        {
            if (!_ready) Initialize();
            if (!_ready) return;
            SetEnabled(!_enabled);
            Plugin.SetStatus("CINEMATIC GRAPHICS " + (_enabled ? "ON" : "OFF"), "Post-processing stack state changed from the F8 graphics menu.");
        }
        private static void ApplyEnabled()
        {
            if (_volume != null) _volume.weight = _enabled ? 1f : 0f;
        }
    }

    // -----------------------------------------------------------------------------

    // GraphicsTier.cs

    // -----------------------------------------------------------------------------

    internal static class GraphicsTier
    {
        private const int _lowesttier = 2;
        private const float _stablesecondsrequired = 90f;
        private static readonly string[] _names = { "Ultra", "High", "Safe" };
        private static readonly int[] _shadowresolutions = { 4096, 2048, 2048 };
        private static readonly int[] _shadowcascades = { 4, 4, 2 };
        private static readonly float[] _shadowdistances = { 400f, 300f, 180f };
        private static readonly int[] _cloudindexes = { 2, 1, 0 };
        private static readonly float[] _atmospherefactors = { 1.75f, 1.4f, 1.15f };
        private static readonly int[] _atmospheremaximums = { 96, 64, 48 };
        private static readonly float[] _texturefactors = { 2f, 1.4f, 1.4f };
        private static readonly int[] _texturemaximums = { 4096, 2048, 2048 };
        private static readonly float[] _pointsfactors = { 2f, 1.5f, 1.5f };
        private static readonly int[] _pointsmaximums = { 256, 128, 128 };
        private static readonly int[] _scatteringmaximums = { 128, 64, 64 };
        private static readonly string[] _softshadownames = { "High", "Medium", "Medium" };
        private static readonly float[] _motionblurintensities = { 0.3f, 0.22f, 0f };
        private static readonly string[] _motionblurqualities = { "High", "Medium", "Low" };
        private static readonly float[] _flareintensities = { 0.9f, 0.6f, 0f };
        private static int _tier = 1;
        private static int _nexttier = 1;
        private static bool _loaded;
        private static bool _markedclean;
        private static string _path;
        internal static string Name { get { Initialize(); return _names[_tier]; } }
        internal static string NextName { get { Initialize(); return _names[_nexttier]; } }
        internal static int ShadowMapResolution { get { Initialize(); return _shadowresolutions[_tier]; } }
        internal static int ShadowCascades { get { Initialize(); return _shadowcascades[_tier]; } }
        internal static float ShadowDistance { get { Initialize(); return _shadowdistances[_tier]; } }
        internal static int CloudIndex { get { Initialize(); return _cloudindexes[_tier]; } }
        internal static float AtmosphereFactor { get { Initialize(); return _atmospherefactors[_tier]; } }
        internal static int AtmosphereMaximum { get { Initialize(); return _atmospheremaximums[_tier]; } }
        internal static float TextureFactor { get { Initialize(); return _texturefactors[_tier]; } }
        internal static int TextureMaximum { get { Initialize(); return _texturemaximums[_tier]; } }
        internal static float PointsFactor { get { Initialize(); return _pointsfactors[_tier]; } }
        internal static int PointsMaximum { get { Initialize(); return _pointsmaximums[_tier]; } }
        internal static int ScatteringMaximum { get { Initialize(); return _scatteringmaximums[_tier]; } }
        internal static string SoftShadowName { get { Initialize(); return _softshadownames[_tier]; } }
        internal static float MotionBlurIntensity { get { Initialize(); return _motionblurintensities[_tier]; } }
        internal static string MotionBlurQuality { get { Initialize(); return _motionblurqualities[_tier]; } }
        internal static float FlareIntensity { get { Initialize(); return _flareintensities[_tier]; } }
        internal static UnityEngine.ShadowResolution QualityShadowResolution
        {
            get
            {
                Initialize();
                return _shadowresolutions[_tier] >= 4096 ? UnityEngine.ShadowResolution.VeryHigh : UnityEngine.ShadowResolution.High;
            }
        }
        internal static string Summary
        {
            get
            {
                Initialize();
                return _names[_tier] + " tier: " + _shadowdistances[_tier].ToString("0") + " m shadows, " +
                _shadowcascades[_tier] + " cascades, " + _shadowresolutions[_tier] + " shadow map";
            }
        }
        internal static void Initialize()
        {
            if (_loaded) return;
            _loaded = true;
            _path = Path.Combine(Environment.CurrentDirectory, "StellarDriveDLSS_graphics_tier.txt");
            bool crashed = false;
            try
            {
                if (File.Exists(_path))
                {
                    string[] parts = File.ReadAllText(_path).Trim().Split('|');
                    int parsed;
                    if (parts.Length == 2 && int.TryParse(parts[0], out parsed))
                    {
                        _tier = ClampTier(parsed);
                        if (parts[1] == "running")
                        {
                            _tier = ClampTier(_tier + 1);
                            crashed = true;
                        }
                    }
                }
            }
            catch { }
            _nexttier = _tier;
            WriteState("running");
            if (Plugin.Instance != null)
            {
                Plugin.SetStatus("GRAPHICS TIER: " + _names[_tier],
                crashed ? "The previous session did not exit cleanly, so quality was lowered one tier." : "Using the saved quality tier.");
            }
        }
        internal static void Tick()
        {
            if (!_loaded || _markedclean) return;
            if (Time.realtimeSinceStartup >= _stablesecondsrequired) MarkClean();
        }
        internal static void MarkClean()
        {
            if (!_loaded || _markedclean) return;
            _markedclean = true;
            WriteState("clean");
        }
        internal static void RequestHigher()
        {
            Initialize();
            _nexttier = ClampTier(_nexttier - 1);
            if (_markedclean) WriteState("clean");
        }
        internal static void RequestLower()
        {
            Initialize();
            _nexttier = ClampTier(_nexttier + 1);
            if (_markedclean) WriteState("clean");
        }
        private static int ClampTier(int value)
        {
            if (value < 0) return 0;
            if (value > _lowesttier) return _lowesttier;
            return value;
        }
        private static void WriteState(string state)
        {
            try
            {
                int written = state == "clean" ? _nexttier : _tier;
                File.WriteAllText(_path, written + "|" + state);
            }
            catch { }
        }
    }

    // -----------------------------------------------------------------------------

    // NativeRuntime.cs

    // -----------------------------------------------------------------------------

    internal static class NativeRuntime
    {
        private static bool _ready;
        private static bool _attempted;
        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "SetDllDirectoryW", SetLastError = true)]
        private static extern bool SetDllDirectory(string path);
        [DllImport("kernel32", CharSet = CharSet.Unicode, EntryPoint = "LoadLibraryW", SetLastError = true)]
        private static extern IntPtr LoadLibrary(string path);
        internal static bool Install()
        {
            if (_attempted) return _ready;
            _attempted = true;
            try
            {
                string gameRoot = Path.GetDirectoryName(Application.dataPath);
                if (string.IsNullOrEmpty(gameRoot)) return false;
                string[] names = { "NVUnityPlugin.dll", "nvngx_dlss.dll" };
                Assembly assembly = typeof(NativeRuntime).Assembly;
                foreach (string name in names)
                {
                    string destination = Path.Combine(gameRoot, name);
                    if (File.Exists(destination)) continue;
                    string resourceName = "StellarDriveDLSS.Native." + name;
                    using (Stream input = assembly.GetManifestResourceStream(resourceName))
                    {
                        if (input == null)
                        {
                            Plugin.SetStatus("NATIVE FILE MISSING", name + " is not embedded in this build.");
                            return false;
                        }
                        string temporary = destination + ".tmp";
                        using (FileStream output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                        input.CopyTo(output);
                        if (File.Exists(destination)) File.Delete(temporary);
                        else File.Move(temporary, destination);
                    }
                }
                SetDllDirectory(gameRoot);
                string ngxPath = Path.Combine(gameRoot, "nvngx_dlss.dll");
                if (LoadLibrary(ngxPath) == IntPtr.Zero)
                {
                    Plugin.SetStatus("NATIVE LOAD FAILED", "nvngx_dlss.dll could not be loaded. Windows error " + Marshal.GetLastWin32Error() + ".");
                    return false;
                }
                _ready = true;
                return true;
            }
            catch (Exception ex)
            {
                Plugin.SetStatus("NATIVE INSTALL FAILED", ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }
    }

    // -----------------------------------------------------------------------------

    // PlanetRenderingOverhaul.cs

    // -----------------------------------------------------------------------------

    internal static class PlanetRenderingOverhaul
    {
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly HashSet<int> AdjustedAtmospheres = new HashSet<int>();
        private static readonly HashSet<int> AdjustedGenerators = new HashSet<int>();
        private static readonly HashSet<int> TunedMaterials = new HashSet<int>();
        private static readonly HashSet<int> TunedTextures = new HashSet<int>();
        private static HarmonyLib.Harmony _harmony;
        private static Assembly _planetsAssembly;
        private static float _nextScan;
        private static int _atmosphereCount;
        private static int _ringTextureCount;
        private static int _materialCount;
        private static int _bakeGeneratorCount;
        private static int _patchCount;
        private static string _patchState = "not installed";
        private static bool _initialized;
        internal static string State
        {
            get
            {
                return "terrain LOD unchanged | atmosphere " + _atmosphereCount +
                " | planet textures " + _ringTextureCount + " | cloud sampling native | materials " + _materialCount + " | lighting bakers " + _bakeGeneratorCount +
                " | bake hook " + _patchState;
            }
        }
        internal static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            try
            {
                _planetsAssembly = Assembly.Load("Planets");
                InstallHooks();
                Log("Native cloud ray-march step sizes preserved to avoid multiplying ground-level GPU cost.");
                Scan();
                _nextScan = Time.unscaledTime + 30f;
                Plugin.SetStatus("PLANET RENDERING OVERHAUL READY",
                "Native terrain LOD/culling and cloud ray steps are preserved; atmospheric sampling is raised modestly and baked-light quality remains higher. Planet scans are throttled to 30 seconds; Use the planet refresh button in the F8 graphics menu.");
            }
            catch (Exception ex)
            {
                _patchState = "assembly unavailable: " + ex.GetType().Name;
                Plugin.SetStatus("PLANET RENDERING OVERHAUL PARTIAL", ex.GetType().Name + ": " + ex.Message);
            }
        }
        internal static void Update()
        {
            if (!_initialized) Initialize();
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 30f;
                Scan();
            }
        }
        internal static void Refresh()
        {
            _nextScan = 0f;
            Scan();
            Plugin.SetStatus("PLANET QUALITY RESCAN", State);
        }
        private static void InstallHooks()
        {
            _harmony = new HarmonyLib.Harmony("StellarDriveDLSS.PlanetRenderingOverhaul");
            Type baker = FindType("Planets.Lighting.PlanetTexturesBaker");
            Type atmosphere = FindType("Planets.Lighting.AtmosphereShaderConfigurer");
            _patchCount += PatchAll(baker, "GenerateTextures", "BakeTexturesPrefix");
            _patchCount += PatchAll(atmosphere, "Setup", "AtmosphereSetupPrefix");
            _patchState = _patchCount > 0 ? (_patchCount + " hooks active") : "no supported hooks";
        }
        private static int PatchAll(Type type, string methodName, string prefixName)
        {
            if (type == null || _harmony == null) return 0;
            MethodInfo prefix = typeof(PlanetRenderingOverhaul).GetMethod(prefixName, BindingFlags.Static | BindingFlags.NonPublic);
            if (prefix == null) return 0;
            int count = 0;
            foreach (MethodInfo target in type.GetMethods(InstanceFlags | BindingFlags.DeclaredOnly))
            {
                if (target.Name != methodName) continue;
                try
                {
                    _harmony.Patch(target, new HarmonyMethod(prefix));
                    count++;
                }
                catch (Exception ex)
                {
                    Log("Could not patch " + type.FullName + "." + methodName + ": " + ex.GetType().Name);
                }
            }
            return count;
        }
        private static void BakeTexturesPrefix(object __instance)
        {
            try
            {
                object generator = ReadField(__instance, "_textureGenerator");
                if (generator != null) ApplyBakeQuality(generator);
            }
            catch (Exception ex) { Log("Bake hook: " + ex.GetType().Name); }
        }
        private static void AtmosphereSetupPrefix(object __instance)
        {
            try { ApplyAtmosphereQuality(__instance); }
            catch (Exception ex) { Log("Atmosphere hook: " + ex.GetType().Name); }
        }
        private static void Scan()
        {
            if (_planetsAssembly == null)
            {
                try { _planetsAssembly = Assembly.Load("Planets"); }
                catch { return; }
            }
            ScanType("Planets.Lighting.AtmosphereShaderConfigurer", ApplyAtmosphereQuality, ref _atmosphereCount);
            ScanType("Planets.Lighting.PlanetLightTextureGenerator", ApplyBakeQuality, ref _bakeGeneratorCount);
            ScanType("Planets.Rings.PlanetRing", ApplyRingQuality, ref _ringTextureCount);
            ScanType("Planets.Terrain.Meshes.PlanetMeshRenderer", ApplyTerrainRendererMaterials, ref _materialCount);
            ScanType("Planets.Terrain.Meshes.PlanetChunkMeshObject", ApplyChunkMaterials, ref _materialCount);
            ScanType("Planets.Lighting.AtmosphereShaderConfigurer", ApplyAtmosphereMaterials, ref _materialCount);
            _atmosphereCount = AdjustedAtmospheres.Count;
            _ringTextureCount = TunedTextures.Count;
            _materialCount = TunedMaterials.Count;
            _bakeGeneratorCount = AdjustedGenerators.Count;
        }
        private static void ScanType(string fullName, Action<object> action, ref int count)
        {
            Type type = FindType(fullName);
            if (type == null) return;
            UnityEngine.Object[] objects;
            try { objects = Resources.FindObjectsOfTypeAll(type); }
            catch { return; }
            if (objects == null) return;
            foreach (UnityEngine.Object item in objects)
            {
                if (item == null) continue;
                try
                {
                    action(item);
                    count++;
                }
                catch (Exception ex) { Log(fullName + ": " + ex.GetType().Name); }
            }
        }
        private static void ApplyAtmosphereQuality(object atmosphere)
        {
            int id = GetIdentity(atmosphere);
            if (AdjustedAtmospheres.Contains(id)) return;
            FieldInfo samples = FindField(atmosphere.GetType(), "numberOfSamplingPoints");
            if (samples == null || samples.FieldType != typeof(int)) return;
            int original = (int)samples.GetValue(atmosphere);
            if (original < 1) return;
            int improved = Mathf.Clamp(RoundUp(original * GraphicsTier.AtmosphereFactor, 4), 12, GraphicsTier.AtmosphereMaximum);
            if (improved > original)
            {
                samples.SetValue(atmosphere, improved);
                Log("Atmosphere ray-march sample count: " + original + " -> " + improved + " (" + GraphicsTier.Name + " tier, performance bounded).");
            }
            AdjustedAtmospheres.Add(id);
        }
        private static void ApplyBakeQuality(object generator)
        {
            if (generator == null) return;
            int id = GetIdentity(generator);
            AdjustedGenerators.Add(id);
            int changes = 0;
            changes += RaiseInt(generator, "bakeDensitiesBufferSize", 1.25f, 4096);
            changes += RaiseInt(generator, "opticalDepthTextureSize", GraphicsTier.TextureFactor, GraphicsTier.TextureMaximum);
            changes += RaiseInt(generator, "bakedMaxDistancesTextureSize", GraphicsTier.TextureFactor, GraphicsTier.TextureMaximum);
            changes += RaiseInt(generator, "bakedLightTextureSize", GraphicsTier.TextureFactor, GraphicsTier.TextureMaximum);
            changes += RaiseInt(generator, "reflectedLightTextureSize", GraphicsTier.TextureFactor, GraphicsTier.TextureMaximum);
            changes += RaiseInt(generator, "numOpticalDepthPoints", GraphicsTier.PointsFactor, GraphicsTier.PointsMaximum);
            object lightBaker = ReadField(generator, "lightBakerShader");
            if (lightBaker != null) changes += RaiseInt(lightBaker, "numScatteringPoints", GraphicsTier.PointsFactor, GraphicsTier.ScatteringMaximum);
            if (changes > 0)
            Log("Raised " + changes + " baked atmosphere-lighting quality settings before texture generation.");
        }
        private static int RaiseInt(object target, string fieldName, float factor, int maximum)
        {
            FieldInfo field = FindField(target.GetType(), fieldName);
            if (field == null || field.FieldType != typeof(int)) return 0;
            int oldValue = (int)field.GetValue(target);
            if (oldValue <= 0 || oldValue >= maximum) return 0;
            int newValue = Math.Min(maximum, RoundUp(oldValue * factor, 16));
            if (newValue <= oldValue) return 0;
            field.SetValue(target, newValue);
            return 1;
        }
        private static int RoundUp(float value, int multiple)
        {
            int raw = Mathf.CeilToInt(value);
            return ((raw + multiple - 1) / multiple) * multiple;
        }
        private static void ApplyRingQuality(object ring)
        {
            object config = ReadField(ring, "ringConfig");
            if (config == null) return;
            TuneTexture(ReadField(config, "ringTexture"));
            TuneTexture(ReadField(config, "ringAsteroidsTexture"));
        }
        private static void ApplyTerrainRendererMaterials(object renderer)
        {
            TuneObjectMaterials(ReadField(renderer, "planetTerrainMaterial"));
            TuneObjectMaterials(ReadField(renderer, "_terrainMatCache"));
        }
        private static void ApplyChunkMaterials(object chunk)
        {
            TuneObjectMaterials(ReadField(chunk, "_materialInstance"));
        }
        private static void ApplyAtmosphereMaterials(object atmosphere)
        {
            TuneObjectMaterials(ReadField(atmosphere, "_material"));
            TuneObjectMaterials(ReadField(atmosphere, "_cloudsRenderMaterial"));
        }
        private static void TuneObjectMaterials(object value)
        {
            if (value == null) return;
            Material material = value as Material;
            if (material != null)
            {
                TuneMaterial(material);
                return;
            }
            IDictionary dictionary = value as IDictionary;
            if (dictionary != null)
            {
                foreach (DictionaryEntry entry in dictionary) TuneObjectMaterials(entry.Value);
                return;
            }
            IEnumerable enumerable = value as IEnumerable;
            if (enumerable != null && !(value is string))
            {
                foreach (object item in enumerable) TuneObjectMaterials(item);
            }
        }
        private static void TuneMaterial(Material material)
        {
            if (material == null) return;
            int id = material.GetInstanceID();
            if (!TunedMaterials.Add(id)) return;
            try
            {
                string[] textureProperties = material.GetTexturePropertyNames();
                if (textureProperties != null)
                {
                    foreach (string propertyName in textureProperties)
                    {
                        Texture texture = material.GetTexture(propertyName);
                        if (texture != null) TuneTexture(texture);
                    }
                }
            }
            catch { }
            _materialCount++;
        }
        private static void TuneTexture(object value)
        {
            Texture texture = value as Texture;
            if (texture == null) return;
            int id = texture.GetInstanceID();
            if (!TunedTextures.Add(id)) return;
            try
            {
                texture.filterMode = FilterMode.Trilinear;
                texture.anisoLevel = 16;
                texture.mipMapBias = Mathf.Min(texture.mipMapBias, 0f);
                _ringTextureCount++;
            }
            catch { }
        }
        private static Type FindType(string fullName)
        {
            if (_planetsAssembly != null)
            {
                Type found = _planetsAssembly.GetType(fullName, false);
                if (found != null) return found;
            }
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = assembly.GetType(fullName, false);
                if (found != null) return found;
            }
            return null;
        }
        private static FieldInfo FindField(Type type, string name)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(name, InstanceFlags | BindingFlags.Static | BindingFlags.DeclaredOnly);
                if (field != null) return field;
                type = type.BaseType;
            }
            return null;
        }
        private static object ReadField(object instance, string name)
        {
            if (instance == null) return null;
            FieldInfo field = FindField(instance.GetType(), name);
            return field == null ? null : field.GetValue(instance);
        }
        private static int GetIdentity(object value)
        {
            UnityEngine.Object unityObject = value as UnityEngine.Object;
            if (unityObject != null) return unityObject.GetInstanceID();
            return RuntimeHelpers.GetHashCode(value);
        }
        private static void Log(string message)
        {
            if (Plugin.Instance != null) Plugin.Instance.LoggerInstance.Msg("[PlanetQuality] " + message);
        }
    }

    // -----------------------------------------------------------------------------

    // Plugin.cs

    // -----------------------------------------------------------------------------
    public sealed class Plugin : MelonMod
    {
        internal static Plugin Instance;
        internal static string Status = "Waiting for Unity scene";
        internal static string Detail = "Waiting for the NVIDIA native runtime and the active URP camera.";
        private DLSSController _controller;
        public override void OnInitializeMelon()
        {
            Instance = this;
            LoggerInstance.Msg("Stellar Drive DLSS 0.8.9");
            SetStatus("STARTING", "Checking GPU, NVIDIA native runtime and URP.");
            GraphicsTier.Initialize();
            FarDepthFix.TryApply();
            QualityBoost.TryPatchClouds();
            VisualThemes.Initialize();
            GraphicsOverhaul.Initialize();
            PlanetRenderingOverhaul.Initialize();
            ShaderPack.Initialize();
        }
        internal static void SetStatus(string status, string detail)
        {
            bool changed = Status != status || Detail != detail;
            Status = status;
            Detail = detail;
            if (changed && Instance != null)
            Instance.LoggerInstance.Msg("[DLSS] " + status + " | " + detail);
        }
        public override void OnUpdate()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.f8Key.wasPressedThisFrame)
                DLSSMenu.Toggle();
                else if (DLSSMenu.IsOpen && keyboard.escapeKey.wasPressedThisFrame)
                DLSSMenu.Close();
            }
            GraphicsTier.Tick();
            DLSSMenu.MaintainCursor();
            if (DLSSMenu.IsOpen) Input.ResetInputAxes();
            if (!FarDepthFix.Applied) FarDepthFix.TryApply();
            QualityBoost.TryPatchClouds();
            PlanetRenderingOverhaul.Update();
            if (Camera.main != null)
            {
                QualityBoost.ApplyTextureAndShadowQuality();
                AdvancedRendering.Apply(Camera.main);
            }
            if (_controller == null && Camera.main != null)
            {
                GameObject host = new GameObject("StellarDrive_DLSS_Controller");
                UnityEngine.Object.DontDestroyOnLoad(host);
                _controller = host.AddComponent<DLSSController>();
            }
        }
        public override void OnApplicationQuit()
        {
            GraphicsTier.MarkClean();
        }
        public override void OnGUI()
        {
            DLSSMenu.Draw(_controller);
        }
    }

    // -----------------------------------------------------------------------------

    // QualityBoost.cs

    // -----------------------------------------------------------------------------

    internal static class QualityBoost
    {
        private static readonly float[] CloudScales = { 0.5f, 0.75f, 1.0f };
        private static int _cloudIndex = GraphicsTier.CloudIndex;
        private static bool _cloudPatchApplied;
        private static bool _cloudScaleFound;
        private static int _cloudAttempts;
        private static bool _boostApplied;
        internal static string CloudState = "not patched";
        internal static string BoostState = "pending";
        internal static string CloudLabel
        {
            get { return _cloudPatchApplied ? Mathf.RoundToInt(CloudScales[_cloudIndex] * 100f) + "%" : CloudState; }
        }
        internal static int CloudIndex { get { return _cloudIndex; } }
        internal static int CloudCount { get { return CloudScales.Length; } }
        internal static void SetCloudIndex(int index)
        {
            _cloudIndex = Math.Max(0, Math.Min(CloudScales.Length - 1, index));
            Plugin.SetStatus("CLOUD RESOLUTION " + CloudLabel, _cloudPatchApplied
            ? "Volumetric clouds now render at " + CloudLabel + " of screen resolution."
            : "Cloud resolution patch is not active: " + CloudState);
        }
        public static float CloudDivisor()
        {
            return 1f / CloudScales[_cloudIndex];
        }
        internal static void CycleCloudScale()
        {
            SetCloudIndex((_cloudIndex + 1) % CloudScales.Length);
        }
        internal static void TryPatchClouds()
        {
            if (_cloudPatchApplied || _cloudAttempts >= 5) return;
            _cloudAttempts++;
            try
            {
                Type type = null;
                Assembly rendering = Assembly.Load("Rendering");
                foreach (Type t in rendering.GetTypes())
                {
                    if (t.Name == "FullscreenCloudsRenderPass") { type = t; break; }
                }
                if (type == null) { CloudState = "pass type not found"; return; }
                MethodInfo target = null;
                foreach (MethodInfo m in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (m.Name == "RecordRenderGraph" && m.GetParameters().Length == 2) { target = m; break; }
                }
                if (target == null) { CloudState = "RecordRenderGraph not found"; return; }
                MethodInfo transpiler = typeof(QualityBoost).GetMethod("CloudTranspiler", BindingFlags.Static | BindingFlags.NonPublic);
                HarmonyLib.Harmony harmony = new HarmonyLib.Harmony("StellarDriveDLSS.CloudResolution");
                _cloudScaleFound = false;
                harmony.Patch(target, null, null, new HarmonyMethod(transpiler));
                if (!_cloudScaleFound)
                {
                    CloudState = "expected scale constant not found";
                    Plugin.SetStatus("CLOUD SCALE PATCH NOT APPLIED", "The cloud render pass did not contain the expected scale constant. Native cloud resolution is unchanged.");
                    return;
                }
                _cloudPatchApplied = true;
                CloudState = "active";
                Plugin.SetStatus("CLOUD RESOLUTION CONTROL READY", "Cloud resolution can be changed from the F8 graphics menu.");
            }
            catch (Exception ex)
            {
                CloudState = "FAILED: " + ex.GetType().Name;
                Plugin.SetStatus("CLOUD RESOLUTION PATCH FAILED", ex.GetType().Name + ": " + ex.Message);
            }
        }
        private static IEnumerable<CodeInstruction> CloudTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo divisor = typeof(QualityBoost).GetMethod("CloudDivisor", BindingFlags.Static | BindingFlags.Public);
            bool replacedScale = false;
            foreach (CodeInstruction instruction in instructions)
            {
                if (!replacedScale && instruction.opcode == OpCodes.Ldc_R4 && instruction.operand is float &&
                    Math.Abs((float)instruction.operand - 2f) < 0.0001f)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = divisor;
                    replacedScale = true;
                    _cloudScaleFound = true;
                }
                yield return instruction;
            }
            if (!replacedScale)
                Plugin.SetStatus("CLOUD SCALE PATCH NOT APPLIED", "The cloud render pass no longer contains the expected scale constant. Native cloud resolution is unchanged.");
        }
        internal static void ApplyTextureAndShadowQuality()
        {
            if (_boostApplied) return;
            _boostApplied = true;
            string result = "";
            try
            {
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                Texture.SetGlobalAnisotropicFilteringLimits(16, 16);
                result += "AF16 native-mip-streaming max-shadows ";
            }
            catch (Exception ex) { result += "texture-fail(" + ex.GetType().Name + ") "; }
            try
            {
                UniversalRenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (asset != null)
                {
                    asset.mainLightShadowmapResolution = GraphicsTier.ShadowMapResolution;
                    asset.shadowCascadeCount = GraphicsTier.ShadowCascades;
                    asset.shadowDistance = GraphicsTier.ShadowDistance;
                    result += "shadows";
                }
            }
            catch (Exception ex) { result += "shadow-fail(" + ex.GetType().Name + ")"; }
            BoostState = result.Length == 0 ? "none" : result.Trim();
            Plugin.SetStatus("QUALITY BOOST APPLIED", BoostState);
        }
    }

    // -----------------------------------------------------------------------------

    // ShaderPack.cs

    // -----------------------------------------------------------------------------

    internal static class ShaderPack
    {
        private const BindingFlags _memberflags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string _motionblurtypename = "UnityEngine.Rendering.Universal.MotionBlur";
        private const string _lensflaretypename = "UnityEngine.Rendering.Universal.ScreenSpaceLensFlare";
        private static GameObject _host;
        private static Volume _volume;
        private static VolumeProfile _profile;
        private static bool _enabled = false;
        private static bool _ready;
        private static string _state = "starting";
        internal static bool Enabled { get { return _enabled; } }
        internal static string State { get { return _state; } }
        internal static void Initialize()
        {
            if (_ready) return;
            try
            {
                _host = new GameObject("StellarDrive_ShaderPack");
                UnityEngine.Object.DontDestroyOnLoad(_host);
                _volume = _host.AddComponent<Volume>();
                _volume.isGlobal = true;
                _volume.priority = 1200f;
                _volume.weight = _enabled ? 1f : 0f;
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _profile.name = "StellarDrive Shader Pack Profile";
                string effects = "";
                if (GraphicsTier.MotionBlurIntensity > 0f)
                {
                    object motionblur = AddComponent(_motionblurtypename);
                    if (motionblur != null)
                    {
                        SetParameter(motionblur, "mode", "CameraOnly");
                        SetParameter(motionblur, "quality", GraphicsTier.MotionBlurQuality);
                        SetParameter(motionblur, "intensity", GraphicsTier.MotionBlurIntensity);
                        SetParameter(motionblur, "clamp", 0.05f);
                        effects += "motion blur ";
                    }
                }
                if (GraphicsTier.FlareIntensity > 0f)
                {
                    object lensflare = AddComponent(_lensflaretypename);
                    if (lensflare != null)
                    {
                        SetParameter(lensflare, "intensity", GraphicsTier.FlareIntensity);
                        SetParameter(lensflare, "tintColor", new Color(1f, 0.93f, 0.85f, 1f));
                        SetParameter(lensflare, "firstFlareIntensity", 1f);
                        SetParameter(lensflare, "secondaryFlareIntensity", 1f);
                        SetParameter(lensflare, "warpedFlareIntensity", 0.6f);
                        SetParameter(lensflare, "streaksIntensity", 0.5f);
                        effects += "lens flare ";
                    }
                }
                _volume.sharedProfile = _profile;
                _ready = true;
                _state = effects.Length == 0 ? "no volume effects available" : effects.Trim();
                Plugin.SetStatus("SHADER PACK READY", "Volume effects: " + _state + ".");
            }
            catch (Exception ex)
            {
                _state = "failed: " + ex.GetType().Name;
                Plugin.SetStatus("SHADER PACK UNAVAILABLE", ex.GetType().Name + ": " + ex.Message);
            }
        }
        internal static void SetEnabled(bool enabled)
        {
            if (!_ready) Initialize();
            if (!_ready || _enabled == enabled) return;
            _enabled = enabled;
            if (_volume != null) _volume.weight = _enabled ? 1f : 0f;
            Plugin.SetStatus("SHADER PACK " + (_enabled ? "ON" : "OFF"), "Motion blur and lens flare toggled from the F8 graphics menu.");
        }
        private static object AddComponent(string typename)
        {
            Type type = FindType(typename);
            if (type == null) return null;
            return _profile.Add(type, true);
        }
        private static bool SetParameter(object component, string name, object value)
        {
            try
            {
                Type componenttype = component.GetType();
                object parameter = null;
                FieldInfo field = componenttype.GetField(name, _memberflags);
                if (field != null) parameter = field.GetValue(component);
                if (parameter == null) return false;
                Type parametertype = parameter.GetType();
                PropertyInfo valueproperty = null;
                PropertyInfo overrideproperty = null;
                foreach (PropertyInfo property in parametertype.GetProperties(_memberflags))
                {
                    if (valueproperty == null && property.Name == "value" && property.CanWrite) valueproperty = property;
                    if (overrideproperty == null && property.Name == "overrideState" && property.CanWrite) overrideproperty = property;
                }
                if (valueproperty == null) return false;
                if (overrideproperty != null) overrideproperty.SetValue(parameter, true, null);
                valueproperty.SetValue(parameter, ConvertValue(valueproperty.PropertyType, value), null);
                return true;
            }
            catch
            {
                return false;
            }
        }
        private static bool SetField(object target, string name, object value)
        {
            try
            {
                FieldInfo field = target.GetType().GetField(name, _memberflags);
                if (field == null) return false;
                field.SetValue(target, ConvertValue(field.FieldType, value));
                return true;
            }
            catch
            {
                return false;
            }
        }
        private static object ConvertValue(Type targettype, object value)
        {
            if (targettype.IsEnum && value is string) return Enum.Parse(targettype, (string)value, true);
            if (targettype == typeof(float)) return Convert.ToSingle(value);
            if (targettype == typeof(int)) return Convert.ToInt32(value);
            return value;
        }
        private static Type FindType(string fullname)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(fullname, false);
                if (type != null) return type;
            }
            return null;
        }
    }

    // -----------------------------------------------------------------------------

    // VisualThemes.cs

    // -----------------------------------------------------------------------------

    internal static class VisualThemes
    {
        private sealed class Theme
        {
            internal readonly string Name;
            internal readonly string Description;
            internal readonly float PostExposure;
            internal readonly float Contrast;
            internal readonly float Saturation;
            internal readonly float Hue;
            internal readonly float Temperature;
            internal readonly float Tint;
            internal readonly Color Filter;
            internal Theme(string name, string description, float exposure, float contrast,
            float saturation, float hue, float temperature, float tint, Color filter)
            {
                Name = name; Description = description; PostExposure = exposure;
                Contrast = contrast; Saturation = saturation; Hue = hue;
                Temperature = temperature; Tint = tint; Filter = filter;
            }
        }
        private static readonly Theme[] Themes =
        {
            new Theme("Original", "Neutral colour grading", 0f, 0f, 0f, 0f, 0f, 0f, Color.white),
            new Theme("Cinematic", "Deep contrast, rich colour and a subtle warm highlight", 0.12f, 24f, 16f, -2f, 8f, 2f, new Color(1f, 0.985f, 0.96f, 1f)),
            new Theme("Vibrant", "Richer colours with moderate contrast", 0f, 8f, 24f, 0f, 0f, 0f, new Color(1f, 1f, 1f, 1f)),
            new Theme("Cold", "Cool blue atmosphere", -0.05f, 12f, -4f, -3f, -24f, -5f, new Color(0.94f, 0.975f, 1f, 1f)),
            new Theme("Warm", "Warm sunlight and softer contrast", 0.05f, 5f, 8f, 2f, 28f, 8f, new Color(1f, 0.97f, 0.92f, 1f)),
            new Theme("Sci-Fi", "Cool futuristic grade with stronger colour separation", 0f, 16f, 14f, -5f, -16f, 4f, new Color(0.94f, 0.98f, 1f, 1f)),
            new Theme("Noir", "Near-monochrome high-contrast look", -0.1f, 28f, -100f, 0f, 0f, 0f, Color.white)
        };
        private static Volume _volume;
        private static VolumeProfile _profile;
        private static ColorAdjustments _colour;
        private static WhiteBalance _whiteBalance;
        private static int _index = 0;
        private static bool _ready;
        internal static string CurrentName { get { return Themes[_index].Name; } }
        internal static string CurrentDescription { get { return Themes[_index].Description; } }
        internal static int ThemeIndex { get { return _index; } }
        internal static int ThemeCount { get { return Themes.Length; } }
        internal static string ThemeName(int index) { return Themes[Mathf.Clamp(index, 0, Themes.Length - 1)].Name; }
        internal static void SetTheme(int index)
        {
            if (!_ready) Initialize();
            if (!_ready) return;
            _index = Mathf.Clamp(index, 0, Themes.Length - 1);
            Apply();
        }
        internal static void Initialize()
        {
            if (_ready) return;
            try
            {
                GameObject host = new GameObject("StellarDrive_VisualThemes");
                UnityEngine.Object.DontDestroyOnLoad(host);
                _volume = host.AddComponent<Volume>();
                _volume.isGlobal = true;
                _volume.priority = 1000f;
                _volume.weight = 1f;
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _profile.name = "StellarDrive Visual Theme Profile";
                _colour = _profile.Add<ColorAdjustments>(true);
                _whiteBalance = _profile.Add<WhiteBalance>(true);
                _volume.sharedProfile = _profile;
                _ready = true;
                Apply();
                Plugin.SetStatus("VISUAL THEMES READY", "Colour themes are available in the F8 graphics menu. Current: " + CurrentName);
            }
            catch (Exception ex)
            {
                Plugin.SetStatus("VISUAL THEMES UNAVAILABLE", ex.GetType().Name + ": " + ex.Message);
            }
        }
        internal static void Cycle()
        {
            if (!_ready) Initialize();
            if (!_ready) return;
            SetTheme((_index + 1) % Themes.Length);
        }
        internal static void Apply()
        {
            if (!_ready) return;
            Theme t = Themes[_index];
            _colour.active = true;
            _colour.postExposure.overrideState = true;
            _colour.postExposure.value = t.PostExposure;
            _colour.contrast.overrideState = true;
            _colour.contrast.value = t.Contrast;
            _colour.saturation.overrideState = true;
            _colour.saturation.value = t.Saturation;
            _colour.hueShift.overrideState = true;
            _colour.hueShift.value = t.Hue;
            _colour.colorFilter.overrideState = true;
            _colour.colorFilter.value = t.Filter;
            _whiteBalance.active = true;
            _whiteBalance.temperature.overrideState = true;
            _whiteBalance.temperature.value = t.Temperature;
            _whiteBalance.tint.overrideState = true;
            _whiteBalance.tint.value = t.Tint;
            Plugin.SetStatus("VISUAL THEME: " + t.Name, t.Description + ". Change theme in the F8 graphics menu.");
        }
    }
}
