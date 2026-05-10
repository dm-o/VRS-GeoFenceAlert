using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using VirtualRadar.Interface;
using VirtualRadar.Interface.BaseStation;
using VirtualRadar.Interface.WebServer;
using VirtualRadar.Interface.Settings;

// ============================================================================
// VRS GeoFence Alert Plugin
// Author: DO6DAD
// Version: 1.0.0
// License: MIT
// 
// A Virtual Radar Server plugin that monitors aircraft positions and alerts
// when they enter or leave defined geo-fence polygon zones.
// ============================================================================

namespace DO6DAD.VirtualRadar.Plugin.GeoFenceAlert
{
    /// <summary>
    /// Main plugin class implementing the VRS IPlugin interface.
    /// Monitors aircraft positions against configured geo-fence zones.
    /// </summary>
    public class GeoFenceAlertPlugin : IPlugin
    {
        #region Constants
        private const string PLUGIN_NAME = "GeoFence Alert";
        private const string PLUGIN_VERSION = "1.0.0";
        private const string PLUGIN_AUTHOR = "DO6DAD";
        private const string PLUGIN_DESCRIPTION = "Alert when aircraft enter or leave defined geo-fence zones";
        private const int MONITOR_INTERVAL_MS = 5000;
        #endregion

        #region Fields
        private IClassFactory _classFactory;
        private IBaseStationAircraftList _aircraftList;
        private List<GeoFence> _geoFences;
        private Dictionary<string, bool> _aircraftInFence = new Dictionary<string, bool>();
        private Thread _monitorThread;
        private bool _running;
        private string _configPath;
        private string _logPath;
        #endregion

        #region IPlugin Properties
        public string Name { get { return PLUGIN_NAME; } }
        public string Version { get { return PLUGIN_VERSION; } }
        public string Status { get; private set; }
        public string StatusDescription { get; private set; }
        public bool HasOptions { get { return true; } }
        #endregion

        #region Events
        public event EventHandler StatusChanged;
        public event EventHandler<BackgroundThreadExceptionEventArgs> BackgroundThreadException;
        #endregion

        #region IPlugin Methods
        /// <summary>
        /// Called during plugin registration. Stores the class factory reference.
        /// </summary>
        public void RegisterImplementations(IClassFactory classFactory)
        {
            _classFactory = classFactory;
        }

        /// <summary>
        /// Called when VRS starts up. Initializes monitoring thread.
        /// </summary>
        public void Startup(PluginStartupParameters parameters)
        {
            _configPath = Path.Combine(parameters.ConfigurationStorageFolder, "GeoFenceAlert.json");
            _logPath = Path.Combine(parameters.ConfigurationStorageFolder, "GeoFenceAlert.log");
            
            LoadConfig();
            
            _aircraftList = parameters.AircraftList;
            if (_aircraftList != null)
            {
                _running = true;
                _monitorThread = new Thread(MonitorLoop);
                _monitorThread.IsBackground = true;
                _monitorThread.Name = "GeoFenceAlertMonitor";
                _monitorThread.Start();
                Status = "Running";
                StatusDescription = $"Monitoring {_geoFences.Count} geo-fence(s)";
            }
            else
            {
                Status = "Waiting";
                StatusDescription = "Waiting for aircraft list";
            }
            
            OnStatusChanged(EventArgs.Empty);
        }

        /// <summary>
        /// Called on the GUI thread during startup (not used in headless mode).
        /// </summary>
        public void GuiThreadStartup()
        {
            // No GUI elements needed for headless operation
        }

        /// <summary>
        /// Called when VRS shuts down. Stops monitoring thread.
        /// </summary>
        public void Shutdown()
        {
            _running = false;
            if (_monitorThread != null && _monitorThread.IsAlive)
            {
                _monitorThread.Join(2000);
            }
            Status = "Stopped";
            OnStatusChanged(EventArgs.Empty);
        }

        /// <summary>
        /// Shows WinForms options UI (not used in headless mode).
        /// </summary>
        public void ShowWinFormsOptionsUI()
        {
            // WebAdmin only for headless VRS installations
        }

        /// <summary>
        /// Returns the WebAdmin options page path.
        /// </summary>
        public string GetOptionsPage()
        {
            return "/GeoFenceAlert/Options.html";
        }
        #endregion

        #region Monitoring Logic
        /// <summary>
        /// Main monitoring loop. Runs every 5 seconds.
        /// </summary>
        private void MonitorLoop()
        {
            while (_running)
            {
                try
                {
                    CheckAircraftPositions();
                }
                catch (Exception ex)
                {
                    LogMessage($"ERROR in monitor loop: {ex.Message}");
                    OnBackgroundThreadException(new BackgroundThreadExceptionEventArgs(ex));
                }
                Thread.Sleep(MONITOR_INTERVAL_MS);
            }
        }

        /// <summary>
        /// Checks all aircraft against configured geo-fences.
        /// </summary>
        private void CheckAircraftPositions()
        {
            if (_aircraftList == null || _geoFences == null || _geoFences.Count == 0) 
                return;
            
            var aircraft = _aircraftList.ToArray();
            if (aircraft == null || aircraft.Length == 0) 
                return;

            foreach (var plane in aircraft)
            {
                if (plane == null) continue;
                if (!plane.Latitude.HasValue || !plane.Longitude.HasValue) continue;
                
                string icao = plane.Icao24 ?? "UNKNOWN";
                bool currentlyInAnyFence = false;
                string enteredFenceName = null;
                
                foreach (var fence in _geoFences)
                {
                    if (fence == null || fence.Points == null || fence.Points.Count < 3) 
                        continue;
                    
                    if (fence.IsPointInside(plane.Latitude.Value, plane.Longitude.Value))
                    {
                        currentlyInAnyFence = true;
                        enteredFenceName = fence.Name;
                        
                        if (!_aircraftInFence.ContainsKey(icao) || !_aircraftInFence[icao])
                        {
                            // Aircraft ENTERED this fence
                            LogAlert($"ENTER: {GetAircraftId(plane)} entered '{fence.Name}' at {FormatPosition(plane)} Alt:{plane.Altitude}ft Speed:{plane.GroundSpeed}kt");
                        }
                        break; // Only report first matching fence
                    }
                }
                
                // Check if aircraft LEFT a fence
                if (_aircraftInFence.ContainsKey(icao) && _aircraftInFence[icao] && !currentlyInAnyFence)
                {
                    LogAlert($"LEAVE: {GetAircraftId(plane)} left geo-fence area");
                }
                
                _aircraftInFence[icao] = currentlyInAnyFence;
            }
        }
        #endregion

        #region Helpers
        private string GetAircraftId(IAircraft aircraft)
        {
            if (!string.IsNullOrEmpty(aircraft.Registration))
                return aircraft.Registration;
            return aircraft.Icao24 ?? "UNKNOWN";
        }

        private string FormatPosition(IAircraft aircraft)
        {
            if (aircraft.Latitude.HasValue && aircraft.Longitude.HasValue)
                return $"{aircraft.Latitude.Value:F5},{aircraft.Longitude.Value:F5}";
            return "?,?";
        }
        #endregion

        #region Logging
        private void LogAlert(string message)
        {
            string logLine = $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z] [ALERT] {message}";
            Console.WriteLine(logLine);
            
            try
            {
                File.AppendAllText(_logPath, logLine + Environment.NewLine);
            }
            catch { /* Silently fail on log write errors */ }
        }

        private void LogMessage(string message)
        {
            string logLine = $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z] [INFO] {message}";
            Console.WriteLine(logLine);
            
            try
            {
                File.AppendAllText(_logPath, logLine + Environment.NewLine);
            }
            catch { /* Silently fail on log write errors */ }
        }
        #endregion

        #region Configuration
        private void LoadConfig()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    string json = File.ReadAllText(_configPath);
                    _geoFences = JsonConvert.DeserializeObject<List<GeoFence>>(json) ?? new List<GeoFence>();
                    LogMessage($"Loaded {_geoFences.Count} geo-fence(s) from config");
                }
                else
                {
                    // Default: Demo fence around Vipperow, Germany (DO6DAD's QTH)
                    _geoFences = new List<GeoFence>
                    {
                        new GeoFence
                        {
                            Name = "Vipperow",
                            Points = new List<GeoPoint>
                            {
                                new GeoPoint { Latitude = 53.3200, Longitude = 12.6200 },
                                new GeoPoint { Latitude = 53.3200, Longitude = 12.6400 },
                                new GeoPoint { Latitude = 53.3000, Longitude = 12.6400 },
                                new GeoPoint { Latitude = 53.3000, Longitude = 12.6200 }
                            }
                        }
                    };
                    SaveConfig();
                    LogMessage("Created default geo-fence configuration (Vipperow)");
                }
            }
            catch (Exception ex)
            {
                LogMessage($"Error loading config: {ex.Message}");
                _geoFences = new List<GeoFence>();
            }
        }

        private void SaveConfig()
        {
            try
            {
                string json = JsonConvert.SerializeObject(_geoFences, Formatting.Indented);
                File.WriteAllText(_configPath, json);
            }
            catch (Exception ex)
            {
                LogMessage($"Error saving config: {ex.Message}");
            }
        }
        #endregion

        #region Event Helpers
        protected virtual void OnStatusChanged(EventArgs e)
        {
            StatusChanged?.Invoke(this, e);
        }

        protected virtual void OnBackgroundThreadException(BackgroundThreadExceptionEventArgs e)
        {
            BackgroundThreadException?.Invoke(this, e);
        }
        #endregion
    }

    // ============================================================================
    // Data Models
    // ============================================================================

    /// <summary>
    /// Represents a geo-fence zone defined by polygon points.
    /// </summary>    
    [JsonObject]
    public class GeoFence
    {
        [JsonProperty("Name")]
        public string Name { get; set; }

        [JsonProperty("Points")]
        public List<GeoPoint> Points { get; set; }

        /// <summary>
        /// Checks if a point is inside this polygon using the ray casting algorithm.
        /// </summary>
        public bool IsPointInside(double lat, double lon)
        {
            if (Points == null || Points.Count < 3) 
                return false;
            
            bool inside = false;
            int j = Points.Count - 1;
            
            for (int i = 0; i < Points.Count; i++)
            {
                var pi = Points[i];
                var pj = Points[j];
                
                if ((pi.Longitude > lon) != (pj.Longitude > lon) &&
                    lat < (pj.Latitude - pi.Latitude) * (lon - pi.Longitude) / (pj.Longitude - pi.Longitude) + pi.Latitude)
                {
                    inside = !inside;
                }
                j = i;
            }
            
            return inside;
        }
    }

    /// <summary>
    /// Represents a geographic point (latitude/longitude).
    /// </summary>
    [JsonObject]
    public class GeoPoint
    {
        [JsonProperty("Latitude")]
        public double Latitude { get; set; }

        [JsonProperty("Longitude")]
        public double Longitude { get; set; }
    }
}
