# VRS GeoFence Alert Plugin

**Author:** DO6DAD  
**License:** MIT  
**Version:** 1.0.0  
**Namespace:** `DO6DAD.VirtualRadar.Plugin.GeoFenceAlert`

A plugin for [Virtual Radar Server](https://www.virtualradarserver.co.uk/) that monitors aircraft positions and triggers alerts when they enter or leave defined geo-fence zones.

## Features

- **Rectangle Geo-Fences** — Define zones with min/max latitude/longitude
- **Circle Geo-Fences** — Define zones with center point and radius in km
- **Real-time Monitoring** — Configurable check interval (default: 10 seconds)
- **Enter/Leave Alerts** — Separate toggles for enter and leave events
- **Altitude Filter** — Minimum altitude threshold for alerts
- **Pushover Integration** — Optional mobile notifications via Pushover API
- **WebAdmin Integration** — Configure via VRS Web Interface
- **Persistent Configuration** — Settings stored in VRS PluginsConfiguration.txt

## Requirements

- Virtual Radar Server (VRS) v3.x
- Mono runtime (Linux) or .NET Framework (Windows)
- `VirtualRadar.Interface.dll` and `Newtonsoft.Json.dll` (included with VRS)

## Installation

### Docker / Container (e.g. sdr-enthusiasts/vrs)

```bash
# 1. Create plugin directory
mkdir -p /opt/vrs/Plugins/GeoFenceAlert

# 2. Copy plugin files
cp DO6DAD.VirtualRadar.Plugin.GeoFenceAlert.dll /opt/vrs/Plugins/GeoFenceAlert/
cp PluginManifest.xml /opt/vrs/Plugins/GeoFenceAlert/
cp Options.cs /opt/vrs/Plugins/GeoFenceAlert/  # optional: for WebAdmin options

# 3. Add to PluginsConfiguration.txt
echo 'DO6DAD.VirtualRadar.Plugin.GeoFenceAlert.Options=%3c%3fxml+version%3d%221.0%22%3f%3e%0a%3cOptions%3e%0a++%3cEnabled%3etrue%3c%2fEnabled%3e%0a++%3cCheckIntervalSeconds%3e10%3c%2fCheckIntervalSeconds%3e%0a++%3cGeoFenceType%3eRectangle%3c%2fGeoFenceType%3e%0a++%3cMinLatitude%3e47%3c%2fMinLatitude%3e%0a++%3cMaxLatitude%3e55%3c%2fMaxLatitude%3e%0a++%3cMinLongitude%3e5%3c%2fMinLongitude%3e%0a++%3cMaxLongitude%3e15%3c%2fMaxLongitude%3e%0a++%3cCentreLatitude%3e51%3c%2fCentreLatitude%3e%0a++%3cCentreLongitude%3e10%3c%2fCentreLongitude%3e%0a++%3cRadiusKm%3e50%3c%2fRadiusKm%3e%0a++%3cGeoFenceName%3eDE-Center%3c%2fGeoFenceName%3e%0a++%3cAlertOnEnter%3etrue%3c%2fAlertOnEnter%3e%0a++%3cAlertOnLeave%3etrue%3c%2fAlertOnLeave%3e%0a++%3cMinAltitude%3e0%3c%2fMinAltitude%3e%0a%3c%2fOptions%3e' >> /opt/vrs/config/PluginsConfiguration.txt

# 4. Restart VRS
docker restart vrs
```

### Manual Installation

1. Download the latest release from [Releases](../../releases)
2. Copy `DO6DAD.VirtualRadar.Plugin.GeoFenceAlert.dll` to your VRS `Plugins/GeoFenceAlert/` folder
3. Copy `PluginManifest.xml` to the same folder
4. Add the plugin configuration to `PluginsConfiguration.txt`
5. Restart VRS
6. Configure via WebAdmin → Plugins → GeoFence Alert

## Configuration

The plugin is configured via VRS WebAdmin:

1. Open VRS WebAdmin: `http://your-vrs-host:8085/VirtualRadar/WebAdmin/`
2. Navigate to **Plugins** → **GeoFence Alert**
3. Configure:
   - **GeoFence Type:** Rectangle or Circle
   - **Check Interval:** How often to check (seconds)
   - **Min Altitude:** Filter out low-altitude aircraft
   - **Alert on Enter/Leave:** Toggle alert types
   - **Pushover:** Optional mobile notifications

### Default Configuration (Germany)

```xml
<Options>
  <Enabled>true</Enabled>
  <CheckIntervalSeconds>10</CheckIntervalSeconds>
  <GeoFenceType>Rectangle</GeoFenceType>
  <MinLatitude>47</MinLatitude>
  <MaxLatitude>55</MaxLatitude>
  <MinLongitude>5</MinLongitude>
  <MaxLongitude>15</MaxLongitude>
  <AlertOnEnter>true</AlertOnEnter>
  <AlertOnLeave>true</AlertOnLeave>
  <MinAltitude>0</MinAltitude>
</Options>
```

### Pushover Setup (Optional)

For mobile notifications:
1. Get Pushover app: https://pushover.net/
2. Create an application: https://pushover.net/apps/build
3. Enter App Token and User Key in WebAdmin
4. Set priority (-2 to 2) and sound

## Build from Source

```bash
# Clone repository
git clone https://github.com/dm-o/VRS-GeoFenceAlert.git
cd VRS-GeoFenceAlert

# Build with Mono (Linux)
mcs -target:library -out:DO6DAD.VirtualRadar.Plugin.GeoFenceAlert.dll \
  -r:VirtualRadar.Interface.dll \
  -r:Newtonsoft.Json.dll \
  -r:System.Net.Http.dll \
  src/*.cs

# Or build with .NET SDK
dotnet build src/GeoFenceAlert.csproj
```

## File Structure

```
Plugins/GeoFenceAlert/
├── DO6DAD.VirtualRadar.Plugin.GeoFenceAlert.dll   # Main plugin
├── PluginManifest.xml                              # Version compatibility
├── Plugin.cs                                       # Source (optional)
├── Options.cs                                      # Options UI (optional)
└── README.md                                       # This file
```

## How It Works

The plugin hooks into VRS's aircraft list and checks each aircraft's position against configured geo-fences at the configured interval.

**Rectangle Mode:** Checks if lat/lon is within min/max bounds.  
**Circle Mode:** Calculates Haversine distance from center point.

When an aircraft:
- **Enters** a zone → `ENTER` log entry (and Pushover if configured)
- **Leaves** a zone → `LEAVE` log entry (and Pushover if configured)

Logs appear in VRS console output.

## Troubleshooting

**Plugin not showing in WebAdmin:**
- Verify `PluginsConfiguration.txt` has the plugin entry
- Check that `PluginManifest.xml` matches your VRS version
- Restart VRS completely

**No alerts firing:**
- Check that aircraft are within your defined geo-fence
- Verify min altitude isn't filtering out your targets
- Enable both Enter and Leave alerts

**Pushover not working:**
- Verify token and user key are correct
- Check internet connectivity from VRS container
- Test with Pushover API directly: `curl -s --form-string "token=YOUR_TOKEN" --form-string "user=YOUR_USER" --form-string "message=test" https://api.pushover.net/1/messages.json`

## Support

- Issues: [GitHub Issues](../../issues)
- Amateur Radio: **DO6DAD**

## Contributing

Pull requests welcome! Areas for improvement:
- Polygon-based geo-fences (multiple points)
- Multiple simultaneous geo-fences
- Webhook/Discord/Telegram notifications
- Alert history log file
- Geo-fence visualization on map

## Changelog

### v1.0.0 (2026-05-10)
- Initial release
- Rectangle and circle geo-fence detection
- Enter/leave logging
- Pushover integration
- WebAdmin options page
- Altitude filter
