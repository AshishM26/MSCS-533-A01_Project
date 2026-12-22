# Location Tracker

**Ashish Mahajan · University of the Cumberlands**
2026 Fall · MSCS-533-A01 · Software Engineering and Multiplatform App Development

A C#/.NET 10 MAUI app for Android and iOS that records foreground device locations in SQLite and displays sample density on the official MAUI Map control.

## Assignment coverage

- C# source: `LocationTracker/`; Android manifest: `LocationTracker/Platforms/Android/AndroidManifest.xml`.
- Explicit Start/Stop, current-location centering, saved sample count, and confirmed Clear History.
- History loads from the on-device database after reopening the app.
- Required screenshot and Word submission are **pending validated map output**, not fabricated.
- Repository: https://github.com/AshishM26/MSCS-533-A01_Project

## Design

`Views/MainPage` renders the map and asks for deletion confirmation. `ViewModels/MainViewModel` coordinates UI state and serializes database work. Services handle geolocation, sample filtering, and heat-cell calculations; `Data/LocationDatabase` owns SQLite access. Dependency injection is registered in `MauiProgram.cs`.

Locations contain an ID, double-precision latitude/longitude, UTC timestamp, and optional accuracy. The foreground listener requests high accuracy at a five-second minimum interval. Invalid coordinates/accuracy, non-UTC timestamps, out-of-order fixes, and near-identical bursts within five seconds are rejected. Stationary samples after that interval remain valid. Approximate permission and provider uncertainty can make a 75 m visualization less precise; the displayed accuracy is not hidden.

The native .NET MAUI Map control does not provide a built-in heat-map layer, so the app aggregates stored samples into geographic cells and renders density-weighted, semi-transparent circles. The default grid is approximately **75 m**, using fixed latitude bands and longitude widths adjusted for latitude. Each cell's intensity is its count divided by the maximum cell count: cyan (low), amber (medium), red (high). A single occupied cell therefore appears red. This is **relative sample density**, not exact dwell time, a continuous heat surface, or a GPS accuracy guarantee. Nearby points on opposite cell boundaries may remain separate.

The map centers on the first loaded/recorded location, then preserves the user's pan/zoom. Center on Me requests a fresh fix without saving a sample when tracking is off. Clear History stops tracking before deletion, so queued updates cannot repopulate the cleared map.

## Optional demo drive

Tap **Load / show demo drive** while tracking is stopped to add a labeled sample
drive from downtown St. Louis to UC Northern Kentucky, **410 Meijer Drive,
Florence, KY**. Confirm **Load demo**. This inserts 38 demo points into local
SQLite without requiring GPS permission, preserves existing records, and prevents
repeat imports from duplicating the drive. It is not a general manual-entry form.

The app distinguishes device and demo counts. Demo flags survive restart.
The heat map includes both types of points; the blue line connects only demo points.
**These are not actual travel records, and their timestamps are simulated.**
The route summary remains readable without a map key, but Android street-map
rendering still needs the Google Maps key. The demo does not replace GPS validation.
Clear History removes all stored points, including the demo, after confirmation.

The campus address is verified on [UC's contact page](https://www.ucumberlands.edu/about/contact-us).
Its approximate address coordinate came from the [US Census geocoder](https://geocoding.geo.census.gov/).
The embedded simplified driving geometry was retrieved from
[OSRM](https://project-osrm.org/) using OpenStreetMap data on September 20, 2026.
It is an illustrative route, not navigation, a traffic estimate, or a record of
the student's journey. No route service is called by the app at runtime.

## Privacy

Device recording begins only after Start Tracking and location permission; the optional demo import adds explicitly labeled synthetic records without requesting location. Leaving the foreground stops recording; returning does not restart it automatically. Coordinates remain in the app's SQLite database, and Clear History deletes the rows. The app has no location-upload endpoint, analytics, authentication, or background-location permission. Android backup/transfer of app data is disabled. iOS system backups may include app data; the database is not separately encrypted.

Native Google/Apple map services still use network connections and may receive map-view/device information; “local history” does not mean an offline or provider-free map. Keep devices secured and do not publish private coordinates in screenshots.

## Setup

Requirements: stable .NET 10 SDK, MAUI workload, VS Code with the MAUI extension, Android SDK and compatible JDK 21. This checkout was tested with SDK 10.0.401, MAUI 10.0.20, Android API 36 build tools, and an API 37 emulator. Packages are pinned; no preview framework is targeted.

Open `LocationTracker.slnx`. Check your toolchain:

```sh
dotnet --info
dotnet workload list
adb devices
```

### Android map key

**NO REAL API KEY IS INCLUDED IN SOURCE.** The manifest uses a build placeholder whose default is `YOUR_GOOGLE_MAPS_API_KEY`.

1. Copy `LocalConfig.example.props` to `LocalConfig.props` in the repository root if the latter does not already exist.
2. Set `GoogleMapsApiKey` **only in the ignored local file**. Optional `AndroidSdkDirectory` and `JavaSdkDirectory` properties can select machine-specific SDK paths.
3. In your own Google Cloud project, enable Maps SDK for Android and meet its account/billing prerequisites. Restrict the key to Maps SDK for Android and to the Android package/signing certificate below.
4. Rebuild/reinstall. A placeholder or unauthorized key leaves map tiles blank; recording and SQLite can still be tested.

Package: `com.ashishmahajan.locationtracker`
This Mac's current debug APK SHA-1: `87:74:77:B0:22:BB:D6:CD:37:8E:27:2F:60:BA:70:8A:DB:C4:42:78`

Other machines/release signatures have different fingerprints. Verify your APK with `apksigner verify --print-certs <apk>`. A key is necessarily embedded in a built Android app; restrictions are essential. Do not share built APKs, build logs, or generated manifests containing a real key.

### Android build and run

From the repository root:

```sh
dotnet build LocationTracker/LocationTracker.csproj -f net10.0-android -p:TargetFrameworks=net10.0-android
dotnet build LocationTracker/LocationTracker.csproj -t:Run -f net10.0-android -p:TargetFrameworks=net10.0-android
```

Start a Google APIs emulator first, enable its location services, and use Extended controls → Location to send positions. Emulator positions are simulated device input, not evidence of a real-world journey. The explicit target avoids requiring Xcode for an Android-only build.

The five-second listener interval is a minimum, not periodic sampling. Native provider movement thresholds also apply (the tested Android High-accuracy listener used 100 m). For a clear emulator test, send positions over 150 m apart at least five seconds apart, then revisit an earlier cell. Stationary updates are not guaranteed.

### iOS

Install the full Xcode version required by the installed .NET iOS workload, complete first launch/license steps, install an iOS simulator runtime, and select that Xcode with `xcode-select`. The installed iOS workload's `Versions.plist` currently recommends **Xcode 26.6**. Command Line Tools alone are insufficient. The app includes the when-in-use location explanation in `Platforms/iOS/Info.plist`; no Google key is needed for Apple Maps.

```sh
dotnet build LocationTracker/LocationTracker.csproj -f net10.0-ios -p:TargetFrameworks=net10.0-ios -p:RuntimeIdentifier=iossimulator-arm64
```

Select an iOS simulator in VS Code and set a simulated location. Android and iOS are the two supported targets; Mac Catalyst and Windows are intentionally out of scope.

## Validation

```sh
dotnet test tests/LocationTracker.Tests/LocationTracker.Tests.csproj
git diff --check
git status --short
```

The tests compile the actual model, database, filter, and density source files without requiring a mobile runtime. They cover binning, normalization, boundaries, invalid inputs, duplicate suppression, concurrent inserts, UTC ordering, reopen persistence, and deletion.

Current checkpoint (2026-09-20): **41/41 tests pass**, including demo import, labeling, migration, persistence, and duplicate prevention. The updated Android debug build passes with zero compiler warnings/errors. On the API 37 emulator, permission denial/grant, foreground capture, SQLite persistence, Stop, restart/reload, confirmed deletion/cancel, disabled-services recovery, and background stopping were observed before the demo feature was added. Center on Me acquired a fix without saving another sample while tracking was off.

The actual Android database contained three recorded emulator samples, retained all three after restart, and returned to zero after confirmed deletion. A separate background test retained one sample without recording the new background position. These are simulated device tests, not real travel records.

**Not yet complete:** the Android map surface initializes, but tiles and density overlays cannot be visually accepted without the restricted Google Maps key. Xcode 27.1 beta is now installed and selected, but the iOS build rejects it because the installed .NET iOS workload requires Xcode 26.6. No iOS runtime PASS is claimed. Demo-button runtime interaction and final map screenshots/Word submission remain pending. No commit or push was made.

Manual acceptance on each platform:

1. Launch with no history; deny permission and verify a helpful message without a crash.
2. Allow location; Start Tracking; deliver several distinct emulator/simulator fixes.
3. Confirm saved sample count, real map tiles, and density circles. Pan the map and verify it does not snap back.
4. Stop; deliver another fix; confirm count does not change.
5. Relaunch; confirm history and density return, with recording off.
6. Cancel Clear History; confirm history remains. Confirm Clear History; verify zero rows/circles and a stable UI.
7. Disable device location services and retry; verify a helpful error. Background the app while recording; confirm it stops.

## Submission and repository hygiene

The final Word file belongs at `submission/MSCS533_Final_Project_LocationTracker_AM.docx` (ignored), after genuine screenshots and runtime validation. It must include source excerpts, the placeholder manifest, repository URL, and an honest platform validation table. No final document or final screenshot is claimed yet.

Build outputs, SQLite files, local key configuration, preparation files, and submission documents are ignored. Test source is retained to make validation reproducible. Changes remain on `main`, uncommitted for student review; no push or commit is automatic.

## References and development disclosure

Implementation follows Microsoft's [geolocation](https://learn.microsoft.com/dotnet/maui/platform-integration/device/geolocation?view=net-maui-10.0), [Maps](https://learn.microsoft.com/dotnet/maui/user-interface/controls/map?view=net-maui-10.0), and [SQLite](https://learn.microsoft.com/dotnet/maui/data-cloud/database-sqlite?view=net-maui-10.0) guidance. Android key configuration follows [Google's setup guide](https://developers.google.com/maps/documentation/android-sdk/get-api-key).

Development uses VS Code, C#, .NET MAUI, GitHub, and AI-assisted implementation, troubleshooting, and test support. Student review and final submission approval remain required; automated checks do not replace that review.
