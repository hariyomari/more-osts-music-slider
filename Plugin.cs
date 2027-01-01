using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using RiskOfOptions;
using RiskOfOptions.OptionConfigs;
using RiskOfOptions.Options;
using UnityEngine;

namespace MoreOSTsMusicSlider
{
    [BepInPlugin(Id, DisplayName, "1.1.0")]
    [BepInDependency(OptionsId, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "com.hariyomari.moreostsmusicslider";
        private const string DisplayName = "More OSTs Music Slider";
        private const string OptionsId = "com.rune580.riskofoptions";
        private static ManualLogSource log;
        private readonly Harmony harmony = new Harmony(Id);
        private Type playerType;
        private string playerId;
        private ConfigEntry<bool> normalize;
        private Texture2D iconTexture;
        private Sprite icon;
        private bool quitting;

        internal static void Warn(string message, Exception error = null)
        {
            log?.LogWarning(message);
            if (error != null)
                log?.LogDebug(error);
        }

        private void Awake()
        {
            log = Logger;
            normalize = Config.Bind("General", "NormalizeVolume", false,
                "Turn down louder songs without boosting quiet ones. " +
                "It takes a moment to measure each song the first time you hear it.");
            GameMusicVolume.SetFocus(Application.isFocused);
            AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                TryPatch(assembly);
        }

        private void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            TryPatch(args.LoadedAssembly);
        }

        private void TryPatch(Assembly assembly)
        {
            if (playerType != null || assembly.IsDynamic)
                return;

            var name = assembly.GetName().Name;
            if (name != "OriginalSoundTrack" && name != "MixedOST")
                return;

            string player = "more osts";
            try
            {
                var type = assembly.GetType("OriginalSoundTrack.OriginalSoundTrack");
                if (type == null)
                    return;

                var metadata = MetadataHelper.GetMetadata(type);
                if (metadata?.GUID != "com.mrcountermax.moreostsmod" &&
                    metadata?.GUID != "com.jasoncreatesblep.moreostsmodplus")
                    return;

                player = (metadata.GUID == "com.mrcountermax.moreostsmod" ? "more osts " : "more osts plus ")
                    + metadata.Version;
                if (type.GetField("oldMusicVolume", AccessTools.all)?.FieldType != typeof(string))
                    throw new NotSupportedException("couldn't find the original volume setting");

                PlayerVolume.Install(harmony, type, normalize.Value);
                playerType = type;
                playerId = metadata.GUID;
                Logger.LogInfo($"the music and master sliders now control {metadata.Name} {metadata.Version}");
            }
            catch (NotSupportedException ex)
            {
                harmony.UnpatchSelf();
                Warn($"{ex.Message}, skipping {player}");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                Logger.LogError($"couldn't get {player} to follow the music and master sliders\n{ex}");
            }
        }

        private void Start()
        {
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            if (playerType == null || !Chainloader.PluginInfos.TryGetValue(playerId, out var info)
                || !playerType.IsInstanceOfType(info.Instance))
            {
                PlayerVolume.Restore(false);
                harmony.UnpatchSelf();
                Logger.LogInfo("no supported soundtrack found, leaving the game's audio alone");
                enabled = false;
                return;
            }

            AccessTools.DeclaredMethod(playerType, "UpdateVolume").Invoke(info.Instance, null);
            normalize.SettingChanged += OnNormalizationChanged;
            if (Chainloader.PluginInfos.ContainsKey(OptionsId))
            {
                try
                {
                    RegisterOptions();
                }
                catch (Exception ex)
                {
                    Warn("couldn't add volume normalization to risk of options, you can still change it in the config", ex);
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void RegisterOptions()
        {
            var option = new CheckBoxOption(normalize, new CheckBoxConfig { name = "Volume normalization" });
            ModSettingsManager.SetModDescription(
                "Makes More OSTs and More OSTs Plus soundtrack mods respect Risk of Rain 2's music and master volume sliders.",
                Id, DisplayName);
            ModSettingsManager.AddOption(option, Id, DisplayName);

            try
            {
                using var stream = typeof(Plugin).Assembly.GetManifestResourceStream(typeof(Plugin), "icon.png");
                using var reader = new BinaryReader(stream);
                icon = CreateIcon(reader.ReadBytes((int)stream.Length));
                ModSettingsManager.SetModIcon(icon, Id, DisplayName);
            }
            catch (Exception ex)
            {
                Warn("couldn't load the icon for risk of options", ex);
            }
        }

        private Sprite CreateIcon(byte[] png)
        {
            iconTexture = new Texture2D(2, 2);
            if (!iconTexture.LoadImage(png, true))
                throw new InvalidDataException("couldn't decode icon.png");

            var bounds = new Rect(0, 0, iconTexture.width, iconTexture.height);
            return Sprite.Create(iconTexture, bounds, new Vector2(0.5f, 0.5f));
        }

        private void OnNormalizationChanged(object sender, EventArgs args)
        {
            PlayerVolume.SetNormalization(normalize.Value);
        }

        private void Update() => PlayerVolume.Refresh(Time.unscaledDeltaTime);

        private void OnApplicationFocus(bool focused) => GameMusicVolume.SetFocus(focused);

        private void OnApplicationQuit() => quitting = true;

        private void OnDestroy()
        {
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            if (normalize != null)
                normalize.SettingChanged -= OnNormalizationChanged;
            PlayerVolume.Restore(quitting);
            if (!quitting)
                harmony.UnpatchSelf();
            if (icon)
                Destroy(icon);
            if (iconTexture)
                Destroy(iconTexture);
            log = null;
        }
    }
}
