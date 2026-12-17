using System;
using Comfort.Common;
using EFT;
using System.Text.Json;
using SPTushonka.Common.Http;
using UnityEngine;

namespace Forecaster
{
    /// <summary>One stretch of a location's weather. Start and End are Tarkov seconds.</summary>
    internal sealed class Block
    {
        public long Start;
        public long End;
        public double Clouds;
        public double WindSpeed;
        public int WindDirection;
        public double WindGustiness;
        public double Rain;
        public double RainIntensity;
        public double Fog;

        /// <summary>0 none, 1 mist, 2 fog, 3 dense fog, 4 thick fog (<see cref="Field.FogNames"/>).</summary>
        public int FogLevel;

        /// <summary>Snow in a strong wind; in Winter the raid gets the game's blizzard (driven snow) for it.</summary>
        public bool Blizzard;

        /// <summary>Heavy rain with lightning and thunder: the card says Thunderstorm, the raid gets strikes.</summary>
        public bool Thunder;

        public double Temperature;
        public double Pressure;
    }

    /// <summary>
    /// What the server mod provides: the weather seed (saved on the server, so a restart keeps the same
    /// weather), the season and the time acceleration. Everything else is worked out here from the seed by
    /// <see cref="Field"/>, so the forecast, the radar and the raid's weather all come from one place.
    ///
    /// Tarkov seconds: real Unix seconds × acceleration + 3 hours. Their time of day is the game's Tarkov
    /// clock (WeatherHelper.GetInRaidTime on the server), and the right-hand slot is that plus 12 hours.
    /// </summary>
    internal static class Schedule
    {
        public const long DaySeconds = 86400;
        public const long HalfDaySeconds = 43200;
        private const long OffsetSeconds = 3 * 3600;
        private const float RefreshSeconds = 60f;
        private const float RetrySeconds = 15f;

        private static float _fetchedAt = -1000f;
        private static float _failedAt = -1000f;
        private static bool _ready;
        private static bool _warned;
        private static bool _versionChecked;
        private static GameWorld _heldFor;

        public static double Acceleration { get; private set; } = 7;

        /// <summary>The season as the server reports it (SPT's Season enum: 2 winter, 6 storm).</summary>
        public static int Season { get; private set; }

        /// <summary>
        /// Whether the game draws falling snow: in Winter, and in the Storm season, which the client renders as
        /// a blizzard (RainController's WinterStorm state, SnowFlakes.StormFactor 1). Every other season,
        /// late autumn and early spring included, draws rain (RainController's summer-type states).
        /// </summary>
        public static bool Winter => Season == 2 || Season == 6;

        public static double TarkovNow =>
            OffsetSeconds + (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds * Acceleration;

        /// <summary>"Now" as the location screen shows it: the Tarkov clock plus the debug preview offset. Raids use TarkovNow.</summary>
        public static double ScreenNow => TarkovNow + ForecasterPlugin.PreviewHours.Value * 3600.0;

        /// <summary>
        /// Whether the server's seed is in hand, fetching it if it is missing or a minute old. False when the
        /// server mod is not answering. Main thread only (it uses Time and SPT's request handler).
        /// </summary>
        public static bool Ready(bool force = false)
        {
            var now = Time.realtimeSinceStartup;
            if ((force || !_ready || now - _fetchedAt > RefreshSeconds) && now - _failedAt > RetrySeconds)
            {
                Fetch();
            }

            return _ready;
        }

        /// <summary>A numeric property, or null when it is missing or not a number.</summary>
        private static double? Number(JsonElement json, string name) =>
            json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

        private static void Fetch()
        {
            try
            {
                var body = RequestHandler.PostJson("/forecaster/field", "{}");
                if (string.IsNullOrEmpty(body)) throw new Exception("empty response");

                // SPT 5: System.Text.Json. The game's Newtonsoft is an IL2CPP copy whose generic
                // JToken.Value<T> cannot be called from a plugin (its interop type initializer throws).
                using var doc = JsonDocument.Parse(body);
                var json = doc.RootElement;
                Acceleration = Number(json, "acceleration") ?? 7;
                if (!SeasonHeld)
                {
                    Season = (int?)Number(json, "season") ?? 0;
                    Field.Season = Season;
                }

                Field.Seed = (int)(Number(json, "seed") ?? throw new Exception("no seed in the reply"));
                CheckServerVersion(json.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.String ? version.GetString() : null);
                _ready = true;
                _fetchedAt = Time.realtimeSinceStartup;
                _warned = false;
            }
            catch (Exception ex)
            {
                _failedAt = Time.realtimeSinceStartup;
                if (!_warned)
                {
                    _warned = true;
                    ForecasterPlugin.Logger.LogWarning($"Could not get the weather seed from the server ({ex.Message}). Is the Forecaster " + ForecasterPlugin.PluginVersion + " server mod installed?");
                }
            }
        }

        /// <summary>
        /// Keeps the season this raid's weather was built with until the raid's world is gone. A season mod may
        /// change it on the server mid-raid (Weighted Season Randomizer rolls when a raid ends, and in Fika a
        /// friend can end theirs first), but the game keeps the season it loaded the raid with.
        /// </summary>
        public static void HoldSeasonFor(GameWorld world) => _heldFor = world;

        private static bool SeasonHeld
        {
            get
            {
                if (_heldFor == null) return false;
                if (Singleton<GameWorld>.Instantiated && ReferenceEquals(Singleton<GameWorld>.Instance, _heldFor)) return true;
                _heldFor = null;
                return false;
            }
        }

        /// <summary>Once: a server half from another release may build different weather than this client draws.</summary>
        private static void CheckServerVersion(string server)
        {
            if (_versionChecked) return;
            _versionChecked = true;
            if (server == null || server == ForecasterPlugin.PluginVersion) return;
            ForecasterPlugin.Logger.LogWarning($"The Forecaster server mod is {server}, this client plugin is {ForecasterPlugin.PluginVersion}. Install both from the same release.");
        }

        public static bool IsNight(double tarkovSeconds)
        {
            var hour = (int)(Mod(tarkovSeconds, DaySeconds) / 3600);
            return hour > 21 || hour < 5;
        }

        public static double Mod(double value, double modulus) => ((value % modulus) + modulus) % modulus;
    }
}
