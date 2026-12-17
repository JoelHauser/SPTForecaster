using EFT.Weather;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace Forecaster
{
    /// <summary>
    /// SPT 5 (EFT 1.3.5): WeatherController.Instance is an IWeatherController, implemented by
    /// WeatherControllerMono or WeatherControllerRs. The 4.1 code used the controller as a component
    /// and reached into its time-of-day controller; this gives both back from whichever is running.
    /// </summary>
    internal static class WeatherHost
    {
        /// <summary>The running weather controller as a component (for its GameObject), or null.</summary>
        public static MonoBehaviour Component
        {
            get
            {
                var weather = WeatherController.Instance as Il2CppObjectBase;
                if (weather == null) return null;
                return (MonoBehaviour)weather.TryCast<WeatherControllerMono>() ?? weather.TryCast<WeatherControllerRs>();
            }
        }

        /// <summary>The time-of-day controller (ambient light), on the Mono controller only.</summary>
        public static ToDController TimeOfDay =>
            (WeatherController.Instance as Il2CppObjectBase)?.TryCast<WeatherControllerMono>()?._timeOfDayController;
    }
}
