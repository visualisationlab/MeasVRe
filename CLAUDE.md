# MeasVRe

Unity 6 (6000.3.8f1) URP XR measurement toolkit (XR Interaction Toolkit 3.3.1, Input System), tested on Quest 2/3.
Users place markers on 3D models and measure distance, angle, trace length, area and volume.
See `README.md` for features and controls. Other folders: `LoggingServer` (server for uploads) and `Plugins` (C++
native plugins, Visual Studio projects).

The Unity project is `MeasVRe/`; the scripts are in `MeasVRe/Assets/Scripts`, and nearly everything in the scene lives in
the prefab `MeasVRe/Assets/Prefabs/MeasVRe.prefab`.

## Working rules
- Keep `README.md` up to date with every user-visible change (controls, menus, behaviour).
- Never commit unless asked. Nothing can be tested on a headset from here, so say plainly what was only checked in
  the Editor.
- Be careful: earlier changes have broken things (see the lessons below). Check a change by rendering or running it,
  not only by compiling, and do not change behaviour the user did not ask about.

## Editing and checking Unity
- The Unity Editor must be closed before batch runs or before editing prefabs, scenes or `.meta` files as text.
  If it is open, ask the user to close it.
- Compile check:
  `/Applications/Unity/Hub/Editor/6000.3.8f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -projectPath MeasVRe -logFile <log>`
  then grep the log for `error CS`. Running Unity needs the sandbox disabled.
- Prefab/scene edits: write a temporary Editor script in `Assets/Editor` (`PrefabUtility.LoadPrefabContents` /
  `SaveAsPrefabAsset`, run with `-executeMethod`), then delete `Assets/Editor` and its `.meta`. Back up the prefab
  first. Do not use `git checkout` on prefabs: it throws away the user's uncommitted changes.
- Play-mode tests in batch mode: set `EditorSettings.enterPlayModeOptions` to
  `DisableDomainReload | DisableSceneReload`, step through `EditorApplication.update`, end with
  `EditorApplication.Exit`. `HandRoles.instance`, `PointerController.context` and the carousel can be driven this way.
- To look at a menu: in play mode call `PaletteCarousel.ShowPanel(name)`, wait ~60 frames, render with a temporary
  camera. Sizes of menu parts differ per panel (see below), so measure in play mode, not in prefab edit mode.
- Text in YAML: on macOS use `sed -i ''`. Material, `.meta` and `ForwardRenderer` files are modified by Unity on
  every run; do not treat that as your own changes.

## Architecture
- `HandRoles`: which hand points and which holds the palette (left-handed setting), reads buttons and sticks
  (`HandButton`), haptics, the Settings toggles, the controller tip transform.
- `PointerController`: finds what the ray hits (`FindTarget`), and handles trigger (select/place), grip (grab objects),
  A (snap mode), B (hold to delete) and the floating hints. Markers and labels are on the *Ignore Raycast* layer (2)
  and have a `PointerTarget`; other things on that layer are ignored.
- XR Interaction Toolkit grabs markers and labels (`XRGrabInteractable`); `PointerController.LimitSelection` only
  allows selection when the first thing hit is a marker or label.
- `PaletteCarousel`: the ring of menus (Measure, Markers, Import, Objects, Save, Settings, Calibration, Snapshots,
  Create Project) around the palette hand. Only the front menu is usable, the others are wireframes. Temporary panels
  use an always-active `Holder` as content (`IsOpen`).
- `MainManager` ties markers, measurements, messages, calibration and snapshots together.
  `MeasurementsInventory` holds measurements and snapshots and saves data.
- `Measurements/`: `Measurement<T>` base class; new types inherit from it.
- `ScalableObject` (imported model, scale), `MarkerAttachment` (markers follow their object), `ScaleController`.
  `ScalableObject.Scale` is relative to the file (used for measurements); `RelativeScale` is relative to the size when
  placed (shown to the user). Never change measurement maths to use `RelativeScale`.
- `Import/`: `ObjParser` (fast byte parser), `ModelImporter` (progress, model shown before the collider is baked in
  the background), `ObjectsMenu`, `ImportProgressBar`.
- Snapshots are pictures of the view, not tied to measurements. `SnapshotManager` renders the main camera to a
  texture, hiding menus, hints and controllers unless the Settings toggle says otherwise. The logging server only
  accepts snapshots of a measurement, so snapshots are not uploaded.
- `RigNavigation`: pointer stick forward/back moves, left/right snap-turns.

## UI layout pitfalls
- Menu canvases are world space with different scales per panel (the carousel scales holders so the text is 9.5 mm).
  A size in "units" means a different number of millimetres in each panel; the Import and Objects lists share one
  button template, so `ObjectsMenu.AddRow` copies the size from the buttons below the list.
- Button text children are positioned absolutely (anchored top-left), not stretched. When a button is resized, move
  and resize its text too.
- Menu content is laid out by `VerticalLayoutGroup`s with a panel wider than the visible backdrop; centring with the
  layout puts things outside the backdrop. Check against the backdrop rectangle (200 x 320 mm).
- 3D `TextMeshPro` does not render in the headset; use `TextMeshProUGUI` on a world-space canvas.

## Lessons from earlier mistakes
- A "fix" that was only compiled broke things several times (ray origin offset, grip filtering, hints left disabled
  after a snapshot, text outside resized buttons). Test the actual path: spawn a marker, read the pointer context,
  render the menu.
- The ray used for finding targets must start where the XRI ray starts (`pointerRay.rayOriginTransform`).
- Anything that toggles a GameObject for a moment (hints, ring, controllers) must restore it every frame or in a
  `finally`, otherwise it stays hidden.
