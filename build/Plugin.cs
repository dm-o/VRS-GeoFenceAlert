// GeoFenceAlert Plugin for Virtual Radar Server
// Copyright (c) 2026 DO6DAD
// Licensed under MIT License

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Xml.Serialization;
using InterfaceFactory;
using Newtonsoft.Json;
using VirtualRadar.Interface;
using VirtualRadar.Interface.BaseStation;
using VirtualRadar.Interface.Listener;
using VirtualRadar.Interface.WebServer;

namespace DO6DAD.VirtualRadar.Plugin.GeoFenceAlert
{
    /// <summary>
    /// GeoFenceAlert Plugin - Ueberwacht Flugzeuge im definierten Geofence
    /// und sendet Pushover-Benachrichtigungen bei Verlassen/Betreten.
    /// </summary>
    public class Plugin : IPlugin, IPlugin_V2
    {
        // IPlugin Properties
        public string Id { get { return "DO6DAD.VirtualRadar.Plugin.GeoFenceAlert"; } }
        public string PluginFolder { get; set; }
        public string Name { get { return "GeoFenceAlert (DO6DAD)"; } }
        public string Version { get { return "1.0.0"; } }
        public string Status { get; private set; }
        public string StatusDescription { get; private set; }
        public bool HasOptions { get { return true; } }

        public event EventHandler StatusChanged;

        // IPlugin_V2
        public void RegisterOwinMiddleware() { }

        // Internal
        private Options _Options;
        private ISimpleAircraftList _AircraftList;
        private Timer _CheckTimer;
        private Dictionary<int, bool> _AircraftInsideState = new Dictionary<int, bool>();
        private readonly object _Lock = new object();

        public void RegisterImplementations(IClassFactory classFactory)
        {
            // Keine zusaetzlichen Implementierungen noetig
        }

        public void Startup(PluginStartupParameters parameters)
        {
            LoadOptions();
            
            // AircraftList ueber Factory holen
            _AircraftList = Factory.ResolveSingleton<ISimpleAircraftList>();
            
            if (_AircraftList == null)
            {
                Status = "Fehler";
                StatusDescription = "Keine AircraftList verfuegbar";
                OnStatusChanged(EventArgs.Empty);
                return;
            }

            // Timer starten fuer periodische Pruefung
            int intervalMs = (_Options.CheckIntervalSeconds > 0 ? _Options.CheckIntervalSeconds : 10) * 1000;
            _CheckTimer = new Timer(CheckGeoFence, null, intervalMs, intervalMs);

            Status = "Aktiv";
            StatusDescription = String.Format("Geofence '{0}' ueberwacht", _Options.GeoFenceName);
            OnStatusChanged(EventArgs.Empty);
        }

        public void GuiThreadStartup() { }

        public void Shutdown()
        {
            if (_CheckTimer != null)
            {
                _CheckTimer.Dispose();
                _CheckTimer = null;
            }
            SaveOptions();
            Status = "Inaktiv";
            StatusDescription = "Plugin heruntergefahren";
            OnStatusChanged(EventArgs.Empty);
        }

        public void ShowWinFormsOptionsUI() { }

        /// <summary>
        /// Prueft alle Flugzeuge im Snapshot gegen den Geofence.
        /// </summary>
        private void CheckGeoFence(object state)
        {
            if (_AircraftList == null || _Options == null || !_Options.Enabled)
                return;

            try
            {
                long snapshotTimeStamp, snapshotDataVersion;
                var aircraft = _AircraftList.TakeSnapshot(out snapshotTimeStamp, out snapshotDataVersion);
                
                if (aircraft == null) return;

                foreach (var ac in aircraft)
                {
                    CheckAircraft(ac);
                }
            }
            catch (Exception ex)
            {
                StatusDescription = String.Format("Fehler bei Pruefung: {0}", ex.Message);
                OnStatusChanged(EventArgs.Empty);
            }
        }

        /// <summary>
        /// Prueft ein einzelnes Flugzeug und sendet Alerts bei Zustandsaenderung.
        /// </summary>
        private void CheckAircraft(IAircraft aircraft)
        {
            if (aircraft == null) return;
            
            // Nur wenn Position bekannt
            if (!aircraft.Latitude.HasValue || !aircraft.Longitude.HasValue)
                return;

            double lat = aircraft.Latitude.Value;
            double lon = aircraft.Longitude.Value;
            int uniqueId = aircraft.UniqueId;

            bool currentlyInside = IsInsideGeoFence(lat, lon);
            bool wasInside;
            
            lock (_Lock)
            {
                wasInside = _AircraftInsideState.ContainsKey(uniqueId) && _AircraftInsideState[uniqueId];
            }

            if (currentlyInside && !wasInside)
            {
                // Flugzeug hat Geofence betreten
                lock (_Lock) { _AircraftInsideState[uniqueId] = true; }
                if (_Options.AlertOnEnter)
                {
                    SendPushoverAlert(aircraft, "Geofence ENTER", 
                        String.Format("{0} hat Geofence '{1}' BETRETEN", 
                            GetAircraftLabel(aircraft), _Options.GeoFenceName));
                }
            }
            else if (!currentlyInside && wasInside)
            {
                // Flugzeug hat Geofence verlassen
                lock (_Lock) { _AircraftInsideState[uniqueId] = false; }
                if (_Options.AlertOnLeave)
                {
                    SendPushoverAlert(aircraft, "Geofence LEAVE", 
                        String.Format("{0} hat Geofence '{1}' VERLASSEN", 
                            GetAircraftLabel(aircraft), _Options.GeoFenceName));
                }
            }
            else
            {
                lock (_Lock) { _AircraftInsideState[uniqueId] = currentlyInside; }
            }
        }

        /// <summary>
        /// Prueft ob Koordinaten innerhalb des Geofence liegen.
        /// </summary>
        private bool IsInsideGeoFence(double lat, double lon)
        {
            if (_Options.GeoFenceType == GeoFenceType.Rectangle)
            {
                return lat >= _Options.MinLatitude && lat <= _Options.MaxLatitude
                    && lon >= _Options.MinLongitude && lon <= _Options.MaxLongitude;
            }
            else if (_Options.GeoFenceType == GeoFenceType.Circle)
            {
                double distance = Haversine(_Options.CentreLatitude, _Options.CentreLongitude, lat, lon);
                return distance <= _Options.RadiusKm;
            }
            return false;
        }

        /// <summary>
        /// Haversine-Formel fuer Entfernungsberechnung in km.
        /// </summary>
        private double Haversine(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 6371.0; // Erdradius in km
            double dLat = ToRad(lat2 - lat1);
            double dLon = ToRad(lon2 - lon1);
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                     + Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2))
                     * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return R * c;
        }

        private double ToRad(double deg)
        {
            return deg * (Math.PI / 180.0);
        }

        /// <summary>
        /// Erzeugt einen lesbaren Label fuer ein Flugzeug.
        /// </summary>
        private string GetAircraftLabel(IAircraft aircraft)
        {
            string icao = aircraft.Icao24 ?? "Unbekannt";
            string callsign = aircraft.Callsign ?? "";
            if (!String.IsNullOrWhiteSpace(callsign))
                return String.Format("{0} ({1})", icao, callsign.Trim());
            return icao;
        }

        /// <summary>
        /// Sendet Pushover-Benachrichtigung via HTTP POST.
        /// </summary>
        private void SendPushoverAlert(IAircraft aircraft, string title, string message)
        {
            if (String.IsNullOrWhiteSpace(_Options.PushoverToken) || 
                String.IsNullOrWhiteSpace(_Options.PushoverUser))
                return;

            try
            {
                var parameters = new Dictionary<string, string>
                {
                    { "token", _Options.PushoverToken },
                    { "user", _Options.PushoverUser },
                    { "title", title },
                    { "message", message },
                    { "priority", _Options.PushoverPriority.ToString() },
                    { "sound", _Options.PushoverSound }
                };

                var postData = String.Join("&", parameters.Select(p => 
                    String.Format("{0}={1}", p.Key, Uri.EscapeDataString(p.Value))));
                
                var data = Encoding.UTF8.GetBytes(postData);

                var request = WebRequest.Create(_Options.PushoverUrl);
                request.Method = "POST";
                request.ContentType = "application/x-www-form-urlencoded";
                request.ContentLength = data.Length;

                using (var stream = request.GetRequestStream())
                {
                    stream.Write(data, 0, data.Length);
                }

                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    // Response ignorieren - Pushover kuemmert sich um den Rest
                }
            }
            catch (Exception ex)
            {
                StatusDescription = String.Format("Pushover-Fehler: {0}", ex.Message);
                OnStatusChanged(EventArgs.Empty);
            }
        }

        /// <summary>
        /// Laedt Optionen aus XML-Datei.
        /// </summary>
        private void LoadOptions()
        {
            try
            {
                string path = Path.Combine(PluginFolder, "GeoFenceAlert.Options.xml");
                if (File.Exists(path))
                {
                    var serializer = new XmlSerializer(typeof(Options));
                    using (var reader = new StreamReader(path))
                    {
                        _Options = (Options)serializer.Deserialize(reader);
                    }
                }
                else
                {
                    _Options = new Options();
                }
            }
            catch
            {
                _Options = new Options();
            }
        }

        /// <summary>
        /// Speichert Optionen in XML-Datei.
        /// </summary>
        private void SaveOptions()
        {
            try
            {
                string path = Path.Combine(PluginFolder, "GeoFenceAlert.Options.xml");
                var serializer = new XmlSerializer(typeof(Options));
                using (var writer = new StreamWriter(path))
                {
                    serializer.Serialize(writer, _Options);
                }
            }
            catch
            {
                // Ignorieren
            }
        }

        /// <summary>
        /// Gibt aktuelle Optionen zurueck (fuer WebAdmin).
        /// </summary>
        public Options GetOptions()
        {
            return _Options;
        }

        /// <summary>
        /// Setzt neue Optionen (fuer WebAdmin).
        /// </summary>
        public void SetOptions(Options options)
        {
            _Options = options;
            SaveOptions();
            
            // Timer neu starten mit evtl. geaendertem Intervall
            if (_CheckTimer != null)
            {
                _CheckTimer.Dispose();
                int intervalMs = (_Options.CheckIntervalSeconds > 0 ? _Options.CheckIntervalSeconds : 10) * 1000;
                _CheckTimer = new Timer(CheckGeoFence, null, intervalMs, intervalMs);
            }
            
            StatusDescription = String.Format("Geofence '{0}' ueberwacht", _Options.GeoFenceName);
            OnStatusChanged(EventArgs.Empty);
        }

        private void OnStatusChanged(EventArgs args)
        {
            StatusChanged?.Invoke(this, args);
        }
    }
}
