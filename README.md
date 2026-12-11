# MeasVRe
By Jolly Chen, Robert Belleman, Visualisation Lab and Computational Science Lab, University of Amsterdam.

Contact: [Robert Belleman](mailto:R.G.Belleman_at_uva.nl).

MeasVRe is a measurement toolkit for Unity VR applications. With this toolkit, the user can measure
distances, angles, trace lengths, surface areas, and volumes. These measurements are taken by
placing a set of markers, which can be snapped to a mesh. New measurement types can be added by
inheriting from the ``Measurement<T>`` class. A template script is included in the Unity project
in `Assets/Scripts/Measurements`.

The data of the measurements and the snapshots can be saved locally, or they can be uploaded to a
logging server (MeasVReLog). The code for this is in the `LoggingServer` folder. For computing
the surface area and volume, the library
[Geometric Tools](https://github.com/davideberly/GeometricTools/tree/master/GTE) was used. This
library is written in C++ so native plugina were created to be able to use some methods from this
library in Unity. The folder `Plugins` contains the Visual Studio 2019 projects that were used to
build the plugins. The `MeasVRe` folder contains the Unity project with the MeasVre toolkit.

## Getting started
Download the `MeasVRe` folder and add the project in the Unity Hub via `Add` -> `Select Folder`.
The project uses Unity 6000.3.8f1 (Unity 6.3) with the Universal Render Pipeline, XR Interaction
Toolkit 3.3.1, XR Plug-in Management 4.5.3 and the Oculus XR Plugin 4.5.2, and was tested on Quest 2 + 3 devices. The required packages should be installed automatically. The project was
originally developed in Unity 2020.3.8f1 with XR Interaction Toolkit 1.0.0-pre.4.

In `Assets/Scenes` a sample scene is included with the MeasVRe prefab. Copy data sets into the app's
`Models` folder (which is `Android/data/uva.visualisationlab.MeasVRe/files/Models` on the device). These
will appear in the app's `Models` menu to load.
To run the
sample scene on an Oculus device, switch the platform to Android in the build settings and press
build and run. For other devices, the device should be added to the `XR Plug-in Management` settings
in the `Project Settings` first.

## Default controls
The controllers are shown as controller models (the XR Interaction Toolkit Starter Assets model, in `Assets/Models/Controllers`). The controls use two hands with different roles. By default the **right hand points** (a ray comes out
of the controller) and the **left hand holds the palette** with the menus. Turn on "Left-handed" in
the Settings menu to swap the roles, including movement and turning. What the buttons do depends on
what the pointer is pointing at. Floating button hints at the controllers show this (they can be
switched off with "Show hints" in the Settings menu).

Pointer hand (right by default):

    * Stick: forward/back moves you in the direction in which the controller points (at the same height); left/right turns you continuously (the further you push, the faster).
    * Trigger: press a menu button; select a marker or a measurement label; place a marker on a
      surface or on a scalable object (in empty space only when snapping is set to Free).
    * Grip: grab the first marker, label or object that the ray hits to move it (only that one, not
      everything along the ray). A grabbed marker follows the orientation of the controller, like an object held in your hand: it keeps the orientation it had relative to the controller when you grabbed it. Hold the grip of the
      palette hand as well and change the distance between the hands to scale the object. A "Scale: n%" text shows the size relative to the size when the object was placed; "Reset size" returns to that size.
    * A (X when left-handed): switch the snap mode (Surface, Vertex, Edge, Free).
    * B (Y when left-handed): hold for half a second to delete the marker, measurement or object
      that you point at; when pointing at nothing or a surface it undoes the last marker or measurement.

Palette hand (left by default):

    * Raise the hand in front of you to show the menus around it. Flick the stick left or right
      to flip through them; the menu at the front is the one that can be used with the pointer.
      When the palette is hidden this stick also turns you continuously.
    * X (A when left-handed): pin the menus in place, press again to let them follow the hand.
    * Y (B when left-handed): undo the last marker or measurement.
    * Stick click: take a snapshot at any time (after a countdown of 3 seconds).

In the Editor, the W, A, S, D keys move, the Q and E keys turn, the `-` and `=` keys shrink and grow
the object and `0` restores its size. Movement and turning are done by the `RigNavigation` component
on the XR Rig, where the moving and turning speeds can be changed. Movement stays at the current
height. Which hand is which is handled by `HandRoles`, the pointing logic is in `PointerController`
and the menus on the ring are in `PaletteCarousel`.

## Calibration
By default 1 Unity unit is 1 metre and you can start measuring right away. To measure in another
unit or in a model whose size is known, press "Calibrate" in the menu, place two markers at two
points with a known distance, enter that distance, pick the unit and press Continue (or Default to
go back to metres). Set `Skip Calibration At Start` to false in the MainManager component to show
the calibration panel when the application starts, as in earlier versions.

## Menu
All menus are on the palette, a ring around the palette hand (like in Tilt Brush). All menus have the same size (`Panel Size` in `PaletteCarousel`). The ring turns
around the pointing direction of the palette controller: the front menu is on top, above the hand,
and follows the position and orientation of the hand. Flip through it with the stick of the palette hand.
Messages are shown on a bar just above the front menu (and in the hints).

    * Measure: square icon buttons to pick the type of measurement to take with the selected
      markers (distance, angle, trace, area, volume) and to calibrate. A popup explains a button
      while the pointer hovers over it.
    * Markers: "Select all", "Invert selection", "Clear selection" and "Delete selected" (which deletes the selected
      markers and the measurements that use them), and where new markers snap to (Surface, Vertex, Edge or Free).
      A message tells how many markers are selected afterwards.
    * Import and Objects: see below.
    * Save: "Save" saves the measurements locally as CSV or JSON. The "Logging Server >" button
      switches to the logging server settings (host, port, key, upload); "< Save" switches back.
    * Settings: Left-handed, Show hints, and whether the controllers and menus are in snapshots (by default they are left out). The checkboxes are as large as the Snap To checkboxes in the Markers menu.
    * Snapshots: always on the ring. Snapshots are not connected to measurements. Add takes a picture of what
      you see after a countdown of 3 seconds (without the menus and hints in it), and < > browse them.
    * Calibration and Create Project: these join the ring while they are needed, and come to the front
      when they open.
    * The menus are close together (a gap of 1 cm, `Panel Gap`), so the ring is small. All menus are always
      drawn: the front one completely, the others as a frame.

Markers are placed with the trigger. In Free mode the marker appears at the tip of the controller. Pull the trigger while
pointing at a placed marker to select or unselect it (selected markers have a different colour), then press a type in the
Measure menu (a distance needs 2 selected markers, and so on).

Markers are selected when they are placed and unselected after a measurement is taken. These
behaviours can be changed with the Select New Markers / Unselect After Measurement toggles, which
are hidden in the menu by default (re-enable the objects in the MeasVRe prefab under
Palette Ring > Markers Slot to use them).

## Importing and removing objects
The Import and Objects menus on the palette are two lists:

    * Import: the .obj files that can be imported. Press a file to add it to the scene.
      "Rescan" updates the list after you have added files. Long file names are shortened on the
      button; the whole name is shown in a popup while the pointer is on it.
    * In Scene: the objects that can be scaled. Press "Remove <name>" to remove an object together
      with the markers placed on it and the measurements taken with these markers. "Add clip plane"
      adds a clipping plane (see below); with a plane in the scene the buttons "Flip plane" and "Remove plane" appear.

Wavefront OBJ files are read from the `Models` folder in the application's persistent data path.
On a Quest this is `Android/data/<package name>/files/Models` (visible when the headset is
connected to a computer, or with `adb push model.obj /sdcard/Android/data/<package name>/files/Models/`);
the Import menu shows the exact path. In the Unity Editor it is the `Models` folder in the
persistent data path of the project.

Files larger than 300 MB are refused (`Max File Size` in the ModelImporter component), because a
headset does not have the memory for them; reduce such models first. Problems are shown in the
message bar. While a model is loading, the message bar does not fade out. It shows what the importer is doing (reading the
file with the number of MB read, building the mesh with the number of vertices and triangles, preparing the
collider) and the time that has passed, and a progress bar below it shows the percentage. The same line is in the hints near the pointer. The model is shown as soon as its mesh is built. The collider that is needed for placing markers is prepared in the background afterwards (the bar continues, and a message tells when the model is ready for measuring). The file is read in the background (about 150 MB per second, without normals in the file they are calculated there as well), so large files do not freeze the application, but a model with
millions of triangles will be slow on a headset. All objects in the file are merged into one mesh;
materials and textures are ignored. The model is placed on the floor in front of you and gets a
collider and the `ScalableObject` component, so you can place markers on it and scale it. Models
that are much larger or smaller than a room (outside 0.3 to 3 metres) are scaled to fit, which does
not change the values of the measurements: they still report the size of the model in the file.
Other formats such as glTF are not supported yet.

## Scaling
Add the `ScalableObject` component to an object that you want to measure to be able to grow
or shrink it (the cube in the sample scene has it). Point at the object and use the Bigger, Smaller and Reset size buttons in the Objects menu,
or grab the object with the grip of the pointer hand and hold the grip of the palette hand: moving
the hands apart or together scales the object. The current size is shown above the object. The object is
scaled uniformly, around the center of its bottom by default (see the `Pivot Mode` setting), and
within the limits set in the component.

Markers that are placed on a scalable object are attached to it, so they stay on the same spot of
the object while it is scaled, and the lines, labels and values of the measurements that use these
markers are updated. Measurements always report the size of the object at its original scale: if
you scale an object to twice its size, a distance on it still shows the same value as before, and
any new measurements are taken correctly too. Calibration is also done relative to the original
scale of the object. Markers that are not placed on a scalable object do not change when objects are scaled.

Note that scaling is uniform, so scaling an object that already has a non-uniform scale keeps its
proportions, and measurements assume the markers of one measurement are placed on the same object.

## Clipping plane
"Add clip plane" in the Objects menu adds a see-through blue square with a yellow handle, in the middle of the
imported objects and facing you. Everything of the imported objects on the side of the plane that the square faces
(the side you are on) is cut away, so you can look inside a model; the inside is drawn in orange. Point the ray at
the handle and hold the grip to move and rotate the plane like a marker. Hold B on the handle to remove it, or use
"Flip plane" to cut away the other side. There is one plane at a time. Markers cannot be placed on parts that are
cut away, but markers and measurements that were already there stay visible. Only imported models are clipped.

## Exported data
"Save" saves the measurements as CSV or JSON. The snapshots are saved next to it as PNG files
with the name of the data file (`<year><month><day>-<time>`, for example `20261211-092925`) plus `-snapshot-N.png`. Snapshots are not uploaded to the logging server, because
that only accepts snapshots of a measurement. The data consists of tables:

* A table with all markers in the scene as 3D coordinates. The index of a marker is its row number,
  starting at 0.
* For each type of measurement (Distance, Angle, Trace, Area, Volume) a table named after the type, with
  all measurements of that type. Each has its `value`, its `unit` and the markers it was taken with, as indices
  into the markers table. Types that were not measured have no table.

Formats:

* CSV: one file per table, named `<date>-<time>-markers.csv` and `<date>-<time>-<Type>.csv`. The markers table has
  the columns `index,x,y,z,unit`. The type tables have `value,unit,marker1,marker2,...`, with as many marker
  columns as the measurement with the most markers (a trace can have any number); shorter rows leave them empty.
* JSON: one file `<date>-<time>.json` with `"markers"` (`unit` and `coordinates`, where the position in the list is the
  index) and one list per type, for example `"Distance":[{"value":1.2,"unit":"m","markers":[0,1]}]`.

Lengths are in the calibrated unit (metres by default), angles in degrees, areas and volumes in the unit
squared and cubed. If a marker is placed on an object that can be scaled, its coordinates are relative to the
origin of that object and at its original size, so they do not depend on how much the object was scaled, moved or
rotated, and agree with the measured value. They are in the coordinate system of the imported file: Unity is
left-handed and the importer negates x, so the export negates it back. Other markers use the position in
the scene (Unity coordinates). Numbers are
always written with a point as the decimal separator. Uploads to the logging server are unchanged.

## Remarks
Markers can be snapped to the surface, a vertex, or the edge of a mesh using raycasts.
In order for snapping to work the meshes must have a MeshCollider component attached. Additionally,
read/write access must be enabled for imported models to use snapping to vertices and edges.

This project was developed by Jolly Chen for her UvA Bachelor Informatica (Computer Science) thesis project
[MeasVRe: measurement tools for Unity VR applications](https://scripties.uba.uva.nl/search?id=722538).
