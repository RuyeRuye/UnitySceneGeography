# Changelog

All notable changes to this package are documented here.

## [0.2.0] - Unreleased

### Changed

- Removed local frame IDs from Reference, Profile, requests, reports and error codes. Remove old ID setters from integrations. Assign assets explicitly and verify origin, axes and units. Point IDs still match Markers within a Reference.
- SingleAnchor replaces the previous Fit when one new Fit is selected. Saving lists replacements for confirmation. Visible selection excludes disabled and scene-hidden Markers.
- Apply to scene commits a calibration and updates enabled bindings. The workbench distinguishes the assigned asset, active source and pending changes.

### Added

- Restore a single Marker or an entire Profile to the scene with confirmation and grouped Undo. Inspect field differences in the same list.
- GeoReference.TryInitializeFromProfile, AssignedProfile and ActiveProfile. Independent Check error summaries and warnings when validation points are missing.

## [0.1.1] - Unreleased

### Added

- GeoAnchor resolved-coordinate previews in Inspectors and workbench object details, with WGS84 / GCJ-02 / BD-09 output and selectable latitude, longitude and height text. Heights remain in meters and are shown with three decimal places; calculations retain double precision. Coordinate preview and baking tools are grouped in a default-collapsed foldout.
- Edit-mode offset baking into the Anchor's original horizontal coordinate type and height reference, with one-step Undo and prefab override support. Baking replaces the coordinate and clears all three offsets after successful conversion, without moving the Transform or changing calibration.

### Changed

- GeoOrientation uses one exclusive Source selector: Heading, GeoTarget, WorldTarget or TransformTarget. Inspectors and workbench views show only inputs relevant to the selected source.
- GeoCoordinateSettings fields are displayed inline at the surrounding field level in both IMGUI and UI Toolkit, with height-reference validation and conditional field availability.

### API compatibility

- Direct component field access changes from `GeoOrientation.kind` / `useTransformTarget` to `GeoOrientation.source` using `GeoOrientationSource`. Existing serialized settings migrate automatically. `SetRequest`, `SetTransformTarget`, `GeoOrientationRequest` and `GeoOrientationKind` retain their existing roles; numeric orientation requests remain independent of scene objects.

## [0.1.0] - Unreleased

Initial public release preparation.

### Added

- Double-precision geographic conversion through WGS84, ECEF and a fixed local ENU frame, with explicit horizontal and height references.
- SingleAnchor, Upright and Spatial similarity calibration, independent Fit/Check residuals, diagnostics and configurable acceptance limits.
- WGS84, GCJ-02 and BD-09 input/output within the documented supported ranges.
- Unity Reference, immutable snapshots, numeric local mappings, coordinate/Pose conversion, position/orientation bindings and reverse position/attitude reporters.
- Calibration Profiles, scene control-point Markers, custom Inspectors and a calibration workbench with working drafts, explicit point replacement/removal, Undo and separate calculate/save/apply actions.
- English-default Editor UI with an English / Simplified Chinese language setting stored per user.
- Optional synthetic Basic Sample, Input System free camera, sample-only unlit shader, and EditMode/PlayMode tests.
- English and Simplified Chinese manuals with compiled API examples.

### Limitations

- Designed for local scenes spanning a few kilometers, not a global GIS or arbitrary CRS importer.
- Root and relevant parent transforms require positive uniform scale; reflection, shear and nonuniform scale are rejected.
- Orthometric height conversion requires an external height model and is not supplied by this package.
- GCJ-02 / BD-09 conversion is approximate and rejects coordinates outside the documented numeric rectangle.
- Active calibration is in memory; initialize again after script reload or scene loading.
- Unity 2021.3 LTS is the declared minimum. The Basic Sample additionally requires Input System.
