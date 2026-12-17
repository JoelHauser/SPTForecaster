using BepInEx;
using SPTushonka.Reflection.Il2Cpp;
using BepInEx.Unity.IL2CPP;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace Forecaster
{
    [BepInPlugin("com.mybutthasarash.forecaster", "Forecaster", PluginVersion)]
    public class ForecasterPlugin : BasePlugin
    {
        /// <summary>Set when the plugin could not start: its runner then does nothing.</summary>
        internal static bool Disabled;

        /// <summary>The loaded plugin, for its runner to call into.</summary>
        internal static ForecasterPlugin Instance;

        /// <summary>Must match the csproj Version and the server mod's.</summary>
        public const string PluginVersion = "2.0.0";

        internal static ManualLogSource Logger;

        internal static ConfigEntry<bool> ShowForecast;
        internal static ConfigEntry<bool> ApplyWeather;
        internal static ConfigEntry<bool> LockOnConfirm;
        internal static ConfigEntry<float> FogThickness;
        internal static ConfigEntry<bool> ShowRadar;
        internal static ConfigEntry<float> RadarOpacity;
        internal static ConfigEntry<bool> ShowRadarKey;
        internal static ConfigEntry<bool> PlayRadar;
        internal static ConfigEntry<bool> Lightning;
        internal static ConfigEntry<float> ThunderVolume;
        internal static ConfigEntry<float> LightningBrightness;
        internal static ConfigEntry<bool> VerboseLog;
        internal static ConfigEntry<WeatherPattern> ForcePattern;
        internal static ConfigEntry<int> PreviewHours;
        internal static ConfigEntry<StormDebug> ForceStorm;
        internal static ConfigEntry<int> StrikeDistance;
        internal static ConfigEntry<KeyboardShortcut> StrikeKey;
        internal static ConfigEntry<bool> StrikeNow, FlashNow, ThunderNow;

        public override void Load()
        {
            Logger = Log;


            // IL2CPP: BasePlugin is not a MonoBehaviour, so Unity callbacks run on an injected component.
            Il2CppInjection.RegisterAll(typeof(ForecasterPlugin).Assembly, Log);
            Instance = this;
            var runner = AddComponent<ForecasterPluginRunner>();
            ShowForecast = Config.Bind("Forecast", "Show forecast", true,
                "Show the selected time slot's weather forecast above the time bar on the location screen.");
            ApplyWeather = Config.Bind("Forecast", "Raid weather follows the forecast", true,
                "Give the raid the weather the forecast showed. Off leaves raid weather to SPT, and the forecast may then be wrong.");
            LockOnConfirm = Config.Bind("Forecast", "Lock weather when the slot is confirmed", true,
                "The raid's weather starts from the moment you press Next or Ready, so loading time cannot move it into a different block.");
            FogThickness = Config.Bind("Forecast", "Fog thickness", 1f,
                new ConfigDescription("How thick mist, fog, dense fog and thick fog are in raid (1 is the mod's default, 2 twice as thick above clear air). Takes effect from the next raid; the forecast's words don't change. Thicker fog also hides you from bots.",
                    new AcceptableValueRange<float>(0.5f, 3f)));

            ShowRadar = Config.Bind("Radar", "Show weather radar", true,
                "Draw the weather radar over the map on the location screen, for the selected time slot.");
            RadarOpacity = Config.Bind("Radar", "Radar opacity", 1f,
                new ConfigDescription("How strongly the radar is drawn. 1 is the default light wash; lower lets more of the map show through.",
                    new AcceptableValueRange<float>(0.2f, 1.5f)));
            ShowRadarKey = Config.Bind("Radar", "Show radar key", true,
                "Show which radar colour means which weather, in the forecast box under the playback slider.");
            Lightning = Config.Bind("Storms", "Lightning and thunder", true,
                "Lightning flashes and thunder while a thunderstorm is over or near the map. The flash lights the sky and the outdoors (and shows through windows, not in closed rooms); the game's own indoor sound muffles the thunder.");
            LightningBrightness = Config.Bind("Storms", "Lightning brightness", 1f,
                new ConfigDescription("How bright lightning flashes are. It always shows more at night than by day.", new AcceptableValueRange<float>(0f, 2f)));
            ThunderVolume = Config.Bind("Storms", "Thunder volume", 1f,
                new ConfigDescription("How loud thunder is, on top of the game's own volume settings.", new AcceptableValueRange<float>(0f, 1.5f)));
            PlayRadar = Config.Bind("Radar", "Play the raid on the radar", true,
                "When you pick a map and time, the radar plays that raid's weather through twice (as long as the map's raid time), then rests on the raid's start.");

            // Debug settings are advanced: the F12 menu lists them only with its advanced settings shown.
            VerboseLog = Config.Bind("Debug", "Log weather details", false, Advanced(
                "Write the forecast and the raid's applied weather to the BepInEx log, for checking that they match."));
            ForcePattern = Config.Bind("Debug", "Force weather pattern", WeatherPattern.Off, Advanced(
                "Make the whole region use one weather pattern, to see how it looks. The radar, the forecast and raid weather all follow it. Off uses the server's seeded patterns."));
            PreviewHours = Config.Bind("Debug", "Preview hours ahead", 0, Advanced(
                "Show the location screen's radar and forecast this many in-game hours ahead, to watch weather develop. Raids keep the real time.",
                new AcceptableValueRange<int>(0, 48)));

            ForceStorm = Config.Bind("Debug", "Force thunderstorm", StormDebug.Off, Advanced(
                "In raid, lightning and thunder as if a storm were overhead or this far off, whatever the forecast says (the rain and sky stay the forecast's). Works with Lightning and thunder off."));
            StrikeDistance = Config.Bind("Debug", "Debug strike distance (m)", 1000, Advanced(
                "How far away the strikes below land: sets the flash's brightness, the thunder's delay (about 3 s per km), loudness and dullness, and near or far recordings (under 1.5 km is near).",
                new AcceptableValueRange<int>(100, 12000)));
            StrikeNow = Config.Bind("Debug", "Strike lightning now", false, Advanced("Tick in raid: one strike at the debug distance, flash and thunder."));
            FlashNow = Config.Bind("Debug", "Flash only now", false, Advanced("Tick in raid: one lightning flash at the debug distance, no thunder."));
            ThunderNow = Config.Bind("Debug", "Thunder only now", false, Advanced("Tick in raid: thunder from the debug distance, played at once, no flash."));
            StrikeKey = Config.Bind("Debug", "Strike lightning key", KeyboardShortcut.Empty, Advanced("Key that strikes lightning at the debug distance in raid, flash and thunder."));
            Button(StrikeNow, Thunder.DebugKind.Strike);
            Button(FlashNow, Thunder.DebugKind.FlashOnly);
            Button(ThunderNow, Thunder.DebugKind.ThunderOnly);

            ShowForecast.SettingChanged += (_, __) => ForecastPanel.RefreshAll();
            ApplyForcedPattern();
            ForcePattern.SettingChanged += (_, __) =>
            {
                ApplyForcedPattern();
                RadarLayer.Invalidate();
                ForecastPanel.RefreshAll();
            };
            PreviewHours.SettingChanged += (_, __) => ForecastPanel.RefreshAll();

            ShowRadar.SettingChanged += (_, __) => RadarLayer.Invalidate();
            RadarOpacity.SettingChanged += (_, __) => RadarLayer.Invalidate();

            // Each on its own, so one that can't find its target doesn't stop the rest.
            Enable(new LocationScreenShowPatch());
            Enable(new ConditionsPanelSetPatch());
            Enable(new ConditionsPanelSetFullPatch());
            Enable(new ConditionsPanelUpdatePatch());
            Enable(new SlotChangedPatch());
            Enable(new LocationSelectedPatch());
            Enable(new SetWeatherNodesPatch());
            Enable(new SetWeatherNodesRsPatch());
            Thunder.LoadClips(runner, System.IO.Path.GetDirectoryName(typeof(ForecasterPlugin).Assembly.Location));

            Logger.LogInfo($"Forecaster {PluginVersion} loaded.");
        }

        /// <summary>The plugin's GUID before it was renamed Forecaster (0.2.2 and earlier).</summary>
        private const string OldGuid = "com.mybutthasarash.sptforecaster";

        /// <summary>Every plugin has loaded by now: an old SPTForecaster left in the install would run alongside this one.</summary>
        internal void PluginStart()
        {
            if (BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins.ContainsKey(OldGuid))
            {
                Logger.LogWarning("The old SPTForecaster plugin is still installed and runs alongside Forecaster. "
                               + "Remove BepInEx/plugins/SPTForecaster.dll and the BepInEx/plugins/SPTForecaster folder.");
            }

            // Every plugin has loaded by now; its storm roll is patched before the first location screen.
            WinterOutbreakCompat.TryEnable();
        }

        /// <summary>A setting the F12 menu lists only with its advanced settings shown.</summary>
        private static ConfigDescription Advanced(string description, AcceptableValueBase range = null) =>
            new ConfigDescription(description, range, new ConfigurationManagerAttributes { IsAdvanced = true });

        /// <summary>The debug choices for <see cref="ForcePattern"/>, in the field's own pattern order.</summary>
        internal enum WeatherPattern
        {
            Off,
            FairWeather,
            Unsettled,
            ProlongedRain,
            CoastalFog,
            StormFront,
            Overcast,
        }

        private static void ApplyForcedPattern()
        {
            switch (ForcePattern.Value)
            {
                case WeatherPattern.FairWeather: Field.ForcedPattern = "fair"; break;
                case WeatherPattern.Unsettled: Field.ForcedPattern = "unsettled"; break;
                case WeatherPattern.ProlongedRain: Field.ForcedPattern = "longrain"; break;
                case WeatherPattern.CoastalFog: Field.ForcedPattern = "coastfog"; break;
                case WeatherPattern.StormFront: Field.ForcedPattern = "storms"; break;
                case WeatherPattern.Overcast: Field.ForcedPattern = "grey"; break;
                default: Field.ForcedPattern = null; break;
            }
        }

        /// <summary>A tick box that acts as a button: ticking asks for the strike and unticks it.</summary>
        private static void Button(ConfigEntry<bool> entry, Thunder.DebugKind kind)
        {
            entry.Value = false;
            entry.SettingChanged += (_, __) =>
            {
                if (!entry.Value) return;
                entry.Value = false;
                Thunder.Request(kind);
            };
        }

        /// <summary>The debug choices for <see cref="ForceStorm"/>.</summary>
        internal enum StormDebug
        {
            Off,
            Overhead,
            Near3Km,
            Far8Km,
        }

        internal static void Enable(SPTushonka.Reflection.Patching.ModulePatch patch)
        {
            try
            {
                patch.Enable();
            }
            catch (System.Exception ex)
            {
                Logger.LogError($"Could not enable {patch.GetType().Name}: {ex.Message}");
            }
        }
    }

    /// <summary>Runs the plugin's Unity callbacks (BasePlugin itself is not a MonoBehaviour on IL2CPP).</summary>
    public class ForecasterPluginRunner : UnityEngine.MonoBehaviour
    {
        public ForecasterPluginRunner(System.IntPtr pointer) : base(pointer) { }

        private void Start()
        {
            if (ForecasterPlugin.Disabled || ForecasterPlugin.Instance == null) return;
            ForecasterPlugin.Instance.PluginStart();
        }
    }
}
