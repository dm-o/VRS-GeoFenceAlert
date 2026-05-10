using System;

namespace DO6DAD.VirtualRadar.Plugin.GeoFenceAlert
{
    [Serializable]
    public class Options
    {
        public int DataVersion { get; set; } = 1;
        public bool Enabled { get; set; } = true;
        public int CheckIntervalSeconds { get; set; } = 10;
        
        // Geofence Einstellungen
        public GeoFenceType GeoFenceType { get; set; } = GeoFenceType.Rectangle;
        public double MinLatitude { get; set; } = 47.0;
        public double MaxLatitude { get; set; } = 55.0;
        public double MinLongitude { get; set; } = 5.0;
        public double MaxLongitude { get; set; } = 15.0;
        public double CentreLatitude { get; set; } = 51.0;
        public double CentreLongitude { get; set; } = 10.0;
        public double RadiusKm { get; set; } = 50.0;
        public string GeoFenceName { get; set; } = "DE-Center";
        
        // Pushover Einstellungen
        public string PushoverToken { get; set; } = "";
        public string PushoverUser { get; set; } = "";
        public string PushoverUrl { get; set; } = "https://api.pushover.net/1/messages.json";
        public int PushoverPriority { get; set; } = 0;
        public string PushoverSound { get; set; } = "pushover";
        
        // Alert Einstellungen
        public bool AlertOnEnter { get; set; } = false;
        public bool AlertOnLeave { get; set; } = true;
        public int MinAltitude { get; set; } = 0;
    }
    
    public enum GeoFenceType
    {
        Rectangle = 0,
        Circle = 1
    }
}
