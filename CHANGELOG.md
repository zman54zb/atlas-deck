# Changes

## 1.1.1-rc.1 · local candidate

- Move to .NET 10 LTS and use the bundled Windows ProtectedData implementation.
- Keep Spotify in the optional LocalMedia build so the portable ZIP excludes Windows SDK projections.
- Start fresh profiles in Number preview and isolate settings and startup registration from 1.1.
- Require HTTPS for keyed printer requests, reject ambiguous endpoints and limit HTTP response size.
- Restrict DLL lookup and verify PresentMon before both launches. Supply optional tools separately.
- Add packet regression checks, offline preview rendering and a corrected title layout.

## 1.1 · imported baseline

Windows source with tray controls, M1 reports, configurable feeds and FPS process locking.
