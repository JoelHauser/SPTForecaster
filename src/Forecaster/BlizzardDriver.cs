using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.Weather;
using UnityEngine;

namespace Forecaster
{
    /// <summary>
    /// Brings the game's own blizzard into a Winter raid while the forecast says "Blizzard". The game has one
    /// (RainController's WinterStorm state: storm snowflake layers with sideways speed, SnowFlakes.StormFactor,
    /// and the storm look on snow-covered ground, SnowWetRenderer.StormEnabled), but only switches it on for
    /// a live-server event or the Storm season. Here StormFactor is eased in and out over
    /// <see cref="RampRealSeconds"/>, centred on the block boundaries the card's times name, the same as the
    /// weather nodes' blends. The Storm season is left to the game, which keeps its blizzard on throughout.
    /// Follows the raid clock, so a mod moving the time (TimeWeatherChanger) moves the blizzard with the
    /// weather; and steps aside while the game's weather debug override (that mod's panel) is on.
    /// </summary>
    internal sealed class BlizzardDriver : MonoBehaviour
    {
        public BlizzardDriver(System.IntPtr pointer) : base(pointer) { }

        private const float RampRealSeconds = 40f;

        /// <summary>Blizzard spans on the raid clock (ticks), merged where they touch.</summary>
        private static readonly List<long[]> Spans = new List<long[]>();

        private float _factor;
        private bool _touched;

        /// <summary>
        /// Called with the raid's blocks when its weather nodes are set. Where Winter Outbreak runs, its storm
        /// owns the snowflakes and ours stays out (<see cref="WinterOutbreakCompat"/>).
        /// </summary>
        public static void Set(List<Block> blocks, double start, long raidTicks, string location)
        {
            Spans.Clear();
            if (Schedule.Season == 2 && !WinterOutbreakCompat.Covers(location))
            {
                foreach (var b in blocks)
                {
                    if (!b.Blizzard) continue;
                    var from = raidTicks + (long)((b.Start - start) * TimeSpan.TicksPerSecond);
                    var to = raidTicks + (long)((b.End - start) * TimeSpan.TicksPerSecond);
                    if (Spans.Count > 0 && Spans[Spans.Count - 1][1] >= from) Spans[Spans.Count - 1][1] = to;
                    else Spans.Add(new[] { from, to });
                }
            }

            var weather = WeatherHost.Component;
            if (weather == null) return;
            var driver = weather.GetComponent<BlizzardDriver>();
            if (driver == null) driver = weather.gameObject.AddComponent<BlizzardDriver>();
            driver._factor = 0f;
            if (ForecasterPlugin.VerboseLog.Value && Spans.Count > 0)
            {
                ForecasterPlugin.Logger.LogInfo($"Blizzard: {Spans.Count} spell(s) in this raid's weather.");
            }
        }

        private static bool _saidUnsupported;

        /// <summary>
        /// SPT 5 (EFT 1.3.5): the snow no longer has a storm switch (SnowFlakes.StormFactor and the wet
        /// renderer's StormEnabled are gone), so a blizzard in the forecast arrives as the game's heavy
        /// snow. The forecast still shows it; this only says once that the extra storm is not drawn.
        /// </summary>
        private void Update()
        {
            if (Spans.Count == 0 || _saidUnsupported) return;
            _saidUnsupported = true;
            ForecasterPlugin.Logger.LogInfo("Blizzard: this client (EFT 1.3.5) has no snow storm switch; blizzard spells fall as heavy snow.");
        }
    }
}
