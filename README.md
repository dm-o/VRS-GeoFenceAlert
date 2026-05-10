# VRS GeoFence Alert Plugin

**Author:** DO6DAD  
**License:** MIT  
**Version:** 1.0.0

A plugin for [Virtual Radar Server](https://www.virtualradarserver.co.uk/) that monitors aircraft positions and triggers alerts when they enter or leave defined geo-fence zones.

## Features

- **Polygon-based Geo-Fences** — Define custom zones with multiple points
- **Real-time Monitoring** — Checks aircraft positions every 5 seconds
- **Enter/Leave Alerts** — Logs when aircraft enter or leave zones
- **WebAdmin Integration** — Configure via VRS Web Interface
- **Persistent Configuration** — Settings stored in JSON file
- **Default Zone** — Pre-configured demo zone around Vipperow, Germany

## Requirements

- Virtual Radar Server (VRS) v2.x or v3.x
- Mono runtime (for Linux) or .NET Framework (for Windows)
- Newtonsoft.Json.dll (usually included with VRS)

## Installation

### Option 1: Pre-compiled DLL

1. Download the latest release from [Releases](https://github.com/dm-o/VRS-GeoFenceAlert/releases)
2. Copy `DO6DAD.VirtualRadar.Plugin.GeoFenceAlert.dll` to your VRS `Plugins/` folder
3. Restart VRS
4. Configure via WebAdmin → Plugins → GeoFence Alert

### Option 2: Build from Source

```bash
# Clone repository
git clone https://github.com/dm-o/VRS-GeoFenceAlert.git
cd VRS-GeoFenceAlert

# Build with Mono (Linux)
mcs -target:library -out:DO6DAD.VirtualRadar.Plugin.GeoFenceAlert.dll \
  -r:VirtualRadar.Interface.dll \
  -r:Newtonsoft.Json.dll \
  src/GeoFenceAlertPlugin.cs

# Or build with .NET SDK
dotnet build src/GeoFenceAlertPlugin.csproj
```

## Configuration

The plugin stores its configuration in `GeoFenceAlert.json` in your VRS configuration folder (typically `~/.local/share/VirtualRadar/`).

### Example Configuration

```json
[
  {
    "Name": "Vipperow",
    "Points": [
      { "Latitude": 53.32, "Longitude": 12.62 },
      { "Latitude": 53.32, "Longitude": 12.64 },
      { "Latitude": 53.30, "Longitude": 12.64 },
      { "Latitude": 53.30, "Longitude": 12.62 }
    ]
  }
]
```

### Adding Geo-Fences

1. Open VRS WebAdmin
2. Navigate to **Plugins** → **GeoFence Alert**
3. Add zones by defining polygon points (latitude/longitude)
4. Save and the plugin will monitor immediately

## How It Works

The plugin hooks into VRS's aircraft list and checks each aircraft's position against configured geo-fences every 5 seconds using the [ray casting algorithm](https://en.wikipedia.org/wiki/Point_in_polygon) for point-in-polygon detection.

When an aircraft:
- **Enters** a zone → `ENTER` log entry
- **Leaves** a zone → `LEAVE` log entry

Logs are written to both console and `GeoFenceAlert.log` in the configuration folder.

## Docker / Container Users

If running VRS via Docker (e.g., `ghcr.io/sdr-enthusiasts/vrs:latest`):

```bash
# Copy plugin to container
docker cp DO6DAD.VirtualRadar.Plugin.GeoFenceAlert.dll vrs:/opt/vrs/Plugins/GeoFenceAlert/

# Restart container
docker restart vrs
```

## Support

- Issues: [GitHub Issues](https://github.com/dm-o/VRS-GeoFenceAlert/issues)
- Amateur Radio: DO6DAD

## Contributing

Pull requests welcome! Areas for improvement:
- WebAdmin UI for interactive zone drawing
- Alert notifications (Telegram, Discord, Email)
- Multiple alert types (altitude, speed, squawk)
- Import/export of geo-fence definitions

## Changelog

### v1.0.0 (2026-05-10)
- Initial release
- Polygon geo-fence detection
- Enter/leave logging
- WebAdmin options page
