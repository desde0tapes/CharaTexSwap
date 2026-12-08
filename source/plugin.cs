using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Reptile;
using UnityEngine;
using System.Linq;

namespace CharaTexSwap
{
    [BepInPlugin("com.desdezerotapes.charatexswap", "CharaTexSwap", "1.0.0")]
    public class CharaTexSwapPlugin : BaseUnityPlugin
    {
        public static CharaTexSwapPlugin Instance;

        // Texture swapper fields
        private ConfigEntry<string> _customTextureFolder;
        private ConfigEntry<string> _targetMainTextureNames;
        private ConfigEntry<string> _emissionFileName;
        private ConfigEntry<string> _nukeOriginalEmissionName;
        private ConfigEntry<KeyCode> _toggleTextureSwapKey;
        private ConfigEntry<KeyCode> _nextTextureKey;
        private ConfigEntry<KeyCode> _prevTextureKey;

        private List<string> _availableTextures = new List<string>();
        private int _currentTextureIndex = -1;
        private string _currentlyAppliedTexturePath = "";

        private Texture2D _activeRuntimeTexture = null;
        private Texture2D _activeEmissionRuntimeTexture = null;
        private Texture2D _blankEmissionTexture = null;

        private static readonly string[] ExcludedTextureKeywords = new string[]
        {
            "bmxtex", "boostsparktex", "effecttex", "flipphonetex",
            "handcuffstex", "inlinetex", "lightbluetoalpha", "tealtoalpha",
            "skateboardtex", "spraycantex", "swaptex", "particle",
            "trail", "boost", "skate", "inline", "bmx", "phone", "spray", "can",
            "2x2_texture", "gameplayramp", "smokedisolve", "winddisolvetex"
        };

        private void Awake()
        {
            Instance = this;

            _customTextureFolder = Config.Bind("Texture Swapper", "Target Folder Name", "", "Name of the folder inside BepInEx/config/CharaTexSwap to load textures from.");

            _targetMainTextureNames = Config.Bind("Texture Swapper", "Selectable Main Swap", "", "Paste the exact original texture names (without .png) to replace, separated by commas (e.g., AlternativeOutfit, Retexture_1, etc.). Only materials using these names will be replaced; all others remain untouched. Useful for characters with multiple materials. If empty, all eligible textures on the character are replaced.");

            _emissionFileName = Config.Bind("Texture Swapper", "Custom Emission Chara File", "", "Exact file name (without .png) of the custom emission texture located inside the CharaEmissions subfolder. Clear field to disable custom emissions.");
            _nukeOriginalEmissionName = Config.Bind("Texture Swapper", "Texture Emission Name to Nuke", "", "Paste the exact filename (without .png) of the original emission texture filename. MATERIALS USING THIS TEXTURE WILL BE HARD-NUKED (Emission stripped).");

            EventHandler immediateRefresh = (sender, args) =>
            {
                RefreshCharacterTexturePool();
                if (WorldHandler.instance != null && !string.IsNullOrEmpty(_currentlyAppliedTexturePath))
                {
                    ApplyTextureToCurrentCharacter(_currentlyAppliedTexturePath);
                }
            };

            _customTextureFolder.SettingChanged += immediateRefresh;
            _targetMainTextureNames.SettingChanged += immediateRefresh;
            _emissionFileName.SettingChanged += immediateRefresh;
            _nukeOriginalEmissionName.SettingChanged += immediateRefresh;

            _toggleTextureSwapKey = Config.Bind("Texture Swapper", "Toggle Key", KeyCode.C, "Key to initiate/reload texture swapping mode from the assigned folder.");
            _nextTextureKey = Config.Bind("Texture Swapper", "Next Texture Key", KeyCode.PageDown, "Key to switch to the next custom character texture.");
            _prevTextureKey = Config.Bind("Texture Swapper", "Previous Texture Key", KeyCode.PageUp, "Key to switch to the previous custom character texture.");

            var harmony = new Harmony("com.desdezerotapes.charatexswap");
            harmony.PatchAll(typeof(Player_Patches));

            Logger.LogInfo("CharaTexSwap 1.0.0 Awake phase complete.");
        }

        private void Update()
        {
            HandleTextureSwapperHotkeys();
        }

        // Texture swapper controls
        public void OnCharacterChanged(string characterName)
        {
            Logger.LogInfo($"[TextureSwapper] Character changed to {characterName}. Clearing active texture state to prevent cross-character plastering.");
            _currentlyAppliedTexturePath = "";
            _currentTextureIndex = -1;
            RefreshCharacterTexturePool();
        }

        private void HandleTextureSwapperHotkeys()
        {
            if (WorldHandler.instance == null) return;

            bool toggleHeld = Input.GetKey(_toggleTextureSwapKey.Value);
            bool togglePressed = Input.GetKeyDown(_toggleTextureSwapKey.Value);

            if (toggleHeld)
            {
                if (Input.GetKeyDown(_nextTextureKey.Value))
                {
                    CycleCharacterTexture(1);
                    return;
                }
                else if (Input.GetKeyDown(_prevTextureKey.Value))
                {
                    CycleCharacterTexture(-1);
                    return;
                }
            }

            // Reload the current texture or load the first available texture.
            if (togglePressed)
            {
                if (!string.IsNullOrEmpty(_currentlyAppliedTexturePath) && File.Exists(_currentlyAppliedTexturePath))
                {
                    Logger.LogInfo("[TextureSwapper] Live-reloading textures from disk...");
                    ApplyTextureToCurrentCharacter(_currentlyAppliedTexturePath);
                }
                else
                {
                    if (_availableTextures.Count == 0) RefreshCharacterTexturePool();
                    if (_availableTextures.Count > 0)
                    {
                        _currentTextureIndex = 0;
                        ApplyTextureToCurrentCharacter(_availableTextures[_currentTextureIndex]);
                    }
                }
            }
        }

        private void RefreshCharacterTexturePool()
        {
            string targetFolder = Path.Combine(Paths.ConfigPath, "CharaTexSwap", _customTextureFolder.Value);
            _availableTextures.Clear();
            _currentTextureIndex = -1;

            if (string.IsNullOrEmpty(_customTextureFolder.Value) || !Directory.Exists(targetFolder))
            {
                Logger.LogWarning($"[TextureSwapper] Target directory empty or not found: {targetFolder}.");
                return;
            }

            string[] files = Directory.GetFiles(targetFolder, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            foreach (string file in files)
            {
                string fileName = Path.GetFileName(file).ToLowerInvariant();
                bool isIgnored = ExcludedTextureKeywords.Any(keyword => fileName.Contains(keyword));

                if (!isIgnored)
                {
                    _availableTextures.Add(file);
                }
            }

            Logger.LogInfo($"[TextureSwapper] Targeted manual folder: {_customTextureFolder.Value}. Found {_availableTextures.Count} valid character textures.");
        }

        private void CycleCharacterTexture(int direction)
        {
            if (_availableTextures.Count == 0)
            {
                RefreshCharacterTexturePool();
                if (_availableTextures.Count == 0)
                {
                    Logger.LogWarning("[TextureSwapper] No valid body textures to cycle through in the targeted folder.");
                    return;
                }
            }

            _currentTextureIndex += direction;

            if (_currentTextureIndex >= _availableTextures.Count) _currentTextureIndex = 0;
            if (_currentTextureIndex < 0) _currentTextureIndex = _availableTextures.Count - 1;

            string targetTextureFile = _availableTextures[_currentTextureIndex];
            ApplyTextureToCurrentCharacter(targetTextureFile);
        }

        private void ApplyTextureToCurrentCharacter(string filePath)
        {
            try
            {
                Player player = WorldHandler.instance?.GetCurrentPlayer();
                if (player == null) return;

                object charVisualObj = GetMemberValue(player, "characterVisual");
                if (charVisualObj == null || !(charVisualObj is CharacterVisual charVisual)) return;

                _currentlyAppliedTexturePath = filePath;

                // 1. Load the main texture
                byte[] fileData = File.ReadAllBytes(filePath);

                if (_activeRuntimeTexture != null) Destroy(_activeRuntimeTexture);

                _activeRuntimeTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!_activeRuntimeTexture.LoadImage(fileData))
                {
                    Logger.LogError($"[TextureSwapper] Failed to load main image data from: {filePath}");
                    return;
                }

                _activeRuntimeTexture.filterMode = FilterMode.Bilinear;
                _activeRuntimeTexture.wrapMode = TextureWrapMode.Clamp;

                // 2. Load the custom emission texture
                if (_activeEmissionRuntimeTexture != null)
                {
                    Destroy(_activeEmissionRuntimeTexture);
                    _activeEmissionRuntimeTexture = null;
                }

                string targetFolder = Path.Combine(Paths.ConfigPath, "CharaTexSwap", _customTextureFolder.Value, "CharaEmissions");
                string emissionConfigName = _emissionFileName.Value.Trim();
                string finalEmissionPath = null;

                if (!string.IsNullOrEmpty(emissionConfigName))
                {
                    string manualPath = Path.Combine(targetFolder, emissionConfigName + ".png");
                    if (File.Exists(manualPath)) finalEmissionPath = manualPath;
                }

                if (!string.IsNullOrEmpty(finalEmissionPath))
                {
                    byte[] emData = File.ReadAllBytes(finalEmissionPath);
                    _activeEmissionRuntimeTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (_activeEmissionRuntimeTexture.LoadImage(emData))
                    {
                        _activeEmissionRuntimeTexture.filterMode = FilterMode.Bilinear;
                        _activeEmissionRuntimeTexture.wrapMode = TextureWrapMode.Clamp;
                    }
                    else
                    {
                        Destroy(_activeEmissionRuntimeTexture);
                        _activeEmissionRuntimeTexture = null;
                    }
                }

                // 3. Create a solid black emission fallback
                if (_blankEmissionTexture == null)
                {
                    _blankEmissionTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    _blankEmissionTexture.name = "Fallback_SolidBlack_Replacer";
                    Color[] blackColors = new Color[] { Color.black, Color.black, Color.black, Color.black };
                    _blankEmissionTexture.SetPixels(blackColors);
                    _blankEmissionTexture.Apply();
                }

                // 4. Read the selected main texture names
                string[] targetMainSwaps = string.IsNullOrEmpty(_targetMainTextureNames.Value)
                    ? new string[0]
                    : _targetMainTextureNames.Value.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim().ToLowerInvariant())
                        .ToArray();

                bool hasMainTargets = targetMainSwaps.Length > 0;

                // 5. Apply textures to character materials
                Renderer[] renderers = charVisual.GetComponentsInChildren<Renderer>(true);
                int appliedCount = 0;
                int nukedCount = 0;

                string[] knownEmissionProperties = new string[] { "emissionTex", "_EmissionMap", "_EmissionTex", "_Emissive", "_Emission" };
                string[] knownEmissionColors = new string[] { "_EmissionColor", "_EmissionColorMat", "_ColorMap", "emissionColor", "_EmissiveColor" };
                string[] emissionKeywords = new string[] { "_EMISSION", "_EMISSIVE_MAP", "_USECOLORMAP_ON", "EMISSION_ON" };

                string targetNukeName = _nukeOriginalEmissionName.Value.Trim().ToLowerInvariant();
                bool hasNukeTarget = !string.IsNullOrEmpty(targetNukeName);

                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null) continue;
                    string objName = renderer.gameObject.name.ToLowerInvariant();

                    if (ExcludedTextureKeywords.Any(keyword => objName.Contains(keyword))) continue;

                    foreach (Material mat in renderer.materials)
                    {
                        if (mat == null) continue;

                        Texture currentMain = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                        if (currentMain == null && mat.HasProperty("_Tex")) currentMain = mat.GetTexture("_Tex");

                        string currentMatMainName = "";

                        if (currentMain != null)
                        {
                            currentMatMainName = string.IsNullOrEmpty(currentMain.name) ? $"{mat.name}_MainTex" : currentMain.name;
                            currentMatMainName = currentMatMainName.Replace(" (Instance)", "").Trim().ToLowerInvariant();

                            if (ExcludedTextureKeywords.Any(keyword => currentMatMainName.Contains(keyword))) continue;
                        }

                        // Check whether this material uses the emission texture selected for removal.
                        bool matMatchedNukeTarget = false;
                        if (hasNukeTarget)
                        {
                            if (currentMatMainName == targetNukeName)
                            {
                                matMatchedNukeTarget = true;
                            }
                            else
                            {
                                foreach (string emProp in knownEmissionProperties)
                                {
                                    if (mat.HasProperty(emProp))
                                    {
                                        Texture existingEm = mat.GetTexture(emProp);
                                        if (existingEm != null)
                                        {
                                            string emName = string.IsNullOrEmpty(existingEm.name) ? $"{mat.name}_{emProp}" : existingEm.name;
                                            emName = emName.Replace(" (Instance)", "").Trim().ToLowerInvariant();

                                            if (emName == targetNukeName)
                                            {
                                                matMatchedNukeTarget = true;
                                                break;
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        // Check whether this material matches a selected main texture.
                        bool matchesMainTarget = false;
                        if (hasMainTargets)
                        {
                            if (!string.IsNullOrEmpty(currentMatMainName) && targetMainSwaps.Contains(currentMatMainName))
                            {
                                matchesMainTarget = true;
                            }
                        }
                        else
                        {
                            matchesMainTarget = true;
                        }

                        // Apply the main texture when the material matches the selected targets.
                        bool isMainBodyMaterial = false;
                        if (matchesMainTarget)
                        {
                            if (mat.HasProperty("_MainTex"))
                            {
                                mat.SetTexture("_MainTex", _activeRuntimeTexture);
                                isMainBodyMaterial = true;
                            }
                            else if (mat.HasProperty("_Tex"))
                            {
                                mat.SetTexture("_Tex", _activeRuntimeTexture);
                                isMainBodyMaterial = true;
                            }
                        }

                        if (isMainBodyMaterial) appliedCount++;

                        // Apply the custom emission map or use the black fallback.
                        if (matMatchedNukeTarget)
                        {
                            nukedCount++;
                            if (_activeEmissionRuntimeTexture != null)
                            {
                                foreach (string emProp in knownEmissionProperties)
                                    if (mat.HasProperty(emProp)) mat.SetTexture(emProp, _activeEmissionRuntimeTexture);

                                foreach (string emColor in knownEmissionColors)
                                    if (mat.HasProperty(emColor)) mat.SetColor(emColor, Color.white);

                                foreach (string keyword in emissionKeywords)
                                    mat.EnableKeyword(keyword);

                                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                            }
                            else
                            {
                                foreach (string emProp in knownEmissionProperties)
                                    if (mat.HasProperty(emProp)) mat.SetTexture(emProp, _blankEmissionTexture);

                                foreach (string emColor in knownEmissionColors)
                                    if (mat.HasProperty(emColor)) mat.SetColor(emColor, Color.black);

                                foreach (string keyword in emissionKeywords)
                                    if (mat.IsKeywordEnabled(keyword)) mat.DisableKeyword(keyword);

                                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                            }
                        }
                        else
                        {
                            if (_activeEmissionRuntimeTexture != null)
                            {
                                foreach (string emProp in knownEmissionProperties)
                                    if (mat.HasProperty(emProp)) mat.SetTexture(emProp, _activeEmissionRuntimeTexture);

                                foreach (string emColor in knownEmissionColors)
                                    if (mat.HasProperty(emColor)) mat.SetColor(emColor, Color.white);
                            }
                            else
                            {
                                foreach (string emProp in knownEmissionProperties)
                                    if (mat.HasProperty(emProp)) mat.SetTexture(emProp, _blankEmissionTexture);

                                foreach (string emColor in knownEmissionColors)
                                    if (mat.HasProperty(emColor)) mat.SetColor(emColor, Color.black);
                            }
                        }
                    }
                }

                string swapTargetInfo = hasMainTargets ? $" (Targeted specific maps: {string.Join(", ", targetMainSwaps)})" : "";
                string nukeMsg = (hasNukeTarget) ? $", controlled emission on '{targetNukeName}' across {nukedCount} material(s)" : "";
                Logger.LogInfo($"[TextureSwapper] Swapped '{Path.GetFileName(filePath)}' on {appliedCount} material(s){swapTargetInfo}{nukeMsg}.");
            }
            catch (Exception ex)
            {
                Logger.LogError($"[TextureSwapper] Swap failed: {ex.Message}");
            }
        }

        // Reflection helper
        public static object GetMemberValue(object obj, string memberName)
        {
            if (obj == null) return null;
            var type = obj.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null) return field.GetValue(obj);
                PropertyInfo prop = type.GetProperty(memberName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (prop != null) return prop.GetValue(obj);
                type = type.BaseType;
            }
            return null;
        }

    }

    // Player character switch patch
    [HarmonyPatch(typeof(Player))]
    public static class Player_Patches
    {
        [HarmonyPatch("SetCharacter")]
        [HarmonyPostfix]
        public static void SetCharacter_Postfix(Player __instance)
        {
            object isAIObj = CharaTexSwapPlugin.GetMemberValue(__instance, "isAI");
            if (isAIObj != null && (bool)isAIObj) return;

            if (CharaTexSwapPlugin.Instance != null)
            {
                CharaTexSwapPlugin.Instance.StartCoroutine(WaitForCharacterLoad(__instance));
            }
        }

        private static IEnumerator WaitForCharacterLoad(Player player)
        {
            string pName = GetPlayerName(player);
            float timeout = 10f;

            // Wait for streamed character visuals to finish loading before refreshing the swapper.
            while ((string.IsNullOrEmpty(pName) || pName == "NONE" || pName.Contains("Streaming")) && timeout > 0)
            {
                yield return new WaitForSeconds(0.25f);
                timeout -= 0.25f;
                pName = GetPlayerName(player);
            }

            CharaTexSwapPlugin.Instance.OnCharacterChanged(pName);
        }

        private static string GetPlayerName(Player player)
        {
            if (player == null) return "NONE";
            object charEnum = CharaTexSwapPlugin.GetMemberValue(player, "character");
            string name = charEnum?.ToString() ?? "NONE";

            if (name == "NONE" || (charEnum != null && (int)charEnum > 20))
            {
                object vis = CharaTexSwapPlugin.GetMemberValue(player, "characterVisual");
                if (vis is Component comp && comp != null)
                {
                    name = comp.gameObject.name.Replace("(Clone)", "").Replace("Visuals", "").Replace("Visual", "").Trim();
                }
            }
            return name;
        }
    }
}