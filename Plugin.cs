using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace MoreOSTsMusicSlider
{
    [BepInPlugin(Id, "More OSTs Music Slider", "1.0.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "com.hariyomari.moreostsmusicslider";
        private readonly Harmony harmony = new Harmony(Id);
        private Type playerType;
        private string playerId;
        private bool quitting;

        private void Awake()
        {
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

            try
            {
                var type = assembly.GetType("OriginalSoundTrack.OriginalSoundTrack");
                if (type == null || type.GetField("oldMusicVolume", AccessTools.all) == null)
                    return;

                var metadata = MetadataHelper.GetMetadata(type);
                if (metadata?.GUID != "com.mrcountermax.moreostsmod" &&
                    metadata?.GUID != "com.jasoncreatesblep.moreostsmodplus")
                    return;

                PlayerVolume.Install(harmony, type);
                playerType = type;
                playerId = metadata.GUID;
                Logger.LogInfo($"the music and master sliders now control {metadata.Name} {metadata.Version}");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                Logger.LogError($"couldn't get {name} to follow the music and master sliders\n{ex}");
            }
        }

        private void Start()
        {
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            if (playerType == null || !Chainloader.PluginInfos.TryGetValue(playerId, out var info)
                || !playerType.IsInstanceOfType(info.Instance))
            {
                Logger.LogInfo("no supported soundtrack found, leaving the game's audio alone");
                enabled = false;
                return;
            }

            AccessTools.DeclaredMethod(playerType, "UpdateVolume").Invoke(info.Instance, null);
        }

        private void Update() => PlayerVolume.Refresh();

        private void OnApplicationQuit() => quitting = true;

        private void OnDestroy()
        {
            AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
            PlayerVolume.Restore(quitting);
            if (!quitting)
                harmony.UnpatchSelf();
        }
    }
}
