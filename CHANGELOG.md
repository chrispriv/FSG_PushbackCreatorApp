# Changelog

All notable changes to **Pushback Creator App** are listed here. Versions follow [Semantic Versioning](https://semver.org/) (`MAJOR.MINOR.PATCH`). Android `versionCode` is noted in parentheses.

## [3.0.0] — unreleased (branch `devl-3.0`)

Android versionCode **300**.

### Added

- Place catalog **XREF objects** on the airport map (seven Aerofly libraries, 910 objects). **New object** opens a category and thumbnail picker. The footprint uses each object's horizontal size and center. One POI `.toc` per airport holds the placed objects together with the existing windsock, tower dummy, and helipad object.
- List filters **All**, **Airport**, and **Objects**, plus a name filter, open from **Filter on** next to Save. **Filter off** clears them. A map edit of a hidden row clears the filter.
- **Sort A–Z** orders parking by name and catalog objects by type then name (`Aircraft-name`). Objects with the same type and name keep their creation order, taken from the TOC `[element]` number. A new or duplicated object gets the next number. Export writes a continuous TOC numbering again. The inspector and the picker show size as width × depth × height.
- **Duplicate object** copies the selected catalog object, including type, heading, scale, and height, and places the copy one object length ahead. When the last two objects are the same type as the copy, the new object continues at the same distance as the previous step, in the direction of the last object's heading, and with the same heading change. **Add airport/POI** replaces **New airport**.
- **POI (objects only)** is a third place type. It writes only a POI folder named from the center grid and the POI name. The center is placed on the map. At least one object is required. A reference height is stored in the TSL as a commented `//<[float64][height][…]>` line. On import, a POI whose name matches an airport in the same package stays with that airport.
- **Get height** on Choose object fills the reference height from OpenTopoData at the helipad or POI center. The lookup uses `srtm30m`, then `mapzen` where SRTM has no coverage. The value stays editable. Empty or 0 keeps terrain autoheight.
- Optional **airport height** on Choose object. Empty or 0 keeps terrain autoheight. Any other value, including a negative elevation, is the absolute reference for every TOC object (catalog objects, tower dummy, windsock, and helipad object). Export adds that reference to each TOC height and stores it only as a commented `//<[float64][height][…]>` line in the POI TSL. The airport TSC has no `[height]`. The POI anchor sits 1 m below that reference, and the TSL uses `[autoheight][false]` and `[autoheight_override][0]`. Open reads the commented TSL line and still accepts an older TSC `[height]`. A TME or ZIP without either imports as relative offsets. **Change object** opens the object's library.

### Fixed

- **iOS export:** saving a TME, ZIP, or KML no longer depends on the folder picker, whose **Open** button can do nothing on a physical iPad. Export now uses the Files save sheet and writes a copy of the file into the chosen folder.
- Tower dummy `container` scale is **0.001** (was 0.0001), so the height marker stays visible on FSG at lower device settings.
- **iOS open:** Open TME, Open ZIP, Add TME, and Add ZIP import a copy of the selected file. An iCloud file that is not yet on the device is downloaded first, then loaded.

## [2.0.2] — 2026-11-30

Android versionCode **202**.

### Fixed

- Android APK is **arm64-v8a + x86_64** only. A 32-bit `armeabi-v7a` slice in 2.0.1 made Honor MagicOS 10 / Android 16 report "You can't install the app on your device".

## [2.0.1] — 2026-11-30

Android versionCode **201**.

### Fixed

- Switching the object list no longer clears a parking slot's coordinates (Android hid the inspector Entry and treated empty text as "not placed").
- Android APK stores native `.so` files uncompressed so 16 KB-page devices (including some Honor/MagicOS builds) can install the package.

## [2.0.0] — 2026-11-29

Android versionCode **200**.

### Added

- Airport editor **map** (Leaflet in a HybridWebView): Esri World Imagery XYZ tiles, optional OSM streets, no map API key.
- TGI-style split layout: inspector left / map right (wide), inspector top / map bottom (narrow).
- Place and move **helipad**, **tower**, **windsock**, and **pushback** objects on the map. Parking uses a heading-aligned rectangle (`size`); helipad uses a circle from **radius** (default 20 m). A **heading arrow** is drawn on placed objects that have a heading.
- **OpenStreetMap Nominatim** search only until the helipad (airport location) is set; the panel then hides. Tower, parking, windsock (and later XREF) stay unavailable until that location exists.
- Drag a footprint or the round handle to **move**. Drag the diamond on the heading arrow to set **heading** (helipad, parking, and windsock). The tower is a point with a pixel grab halo (no heading square). Move/rotate hit targets and the heading arrow are sized for finger use on a tablet.
- Optional **tower** on heliports, same TSC/WAD/`container` dummy as pushback airports.
- Helipad **radius** field (before heading); TSC/WAD `[radius]` is imported and exported; the map circle uses that value.
- Windsock **direction** and **scale factor** (before height offset) for future XREF objects. Map square orientation follows direction; scale sizes the placeholder square. `airportmast03` stays on helipad heading and fixed scale 2.5.
- Parking slots are edited in the inspector (no extra parking page in the map workflow).
- **XREF objects** export as a scenery **POI** (`scenery/poi/{e#####n####}_pca_{code}/`) with a buried `pca_anchor.tmb` / `pca_anchor.ttx` (ETC2 in TME for FSG OpenGL/Vulkan, DXT1 in ZIP for FS4) so autoheight uses terrain: heliport windsock, dummy helipad, and tower dummy; pushback **tower dummy** the same way. Airport TSC no longer links a `.toc`. Open still reads a legacy airport `.toc`.

### Changed

- Coordinate **input is decimal only** (`lat, lon` or `lat lon`). Degrees/minutes paste is rejected so Google Earth DMS cannot shift positions.
- Home screen Google Earth note: **Export KML**, plus optional decimal copy/paste after Google Earth **Settings → decimal**.
- Heliport name caption is **Optional** (short enough for phone portrait).
- Project screen export button is **Export TME (FSG)**, matching **Export ZIP (FS4)**.
- Map zoom goes to level **21** (imagery tiles stay native to 18; extra levels enlarge for a small phone). On a tablet, pinch and **+ / −** are enough without extra zoom. **Windows** uses the mouse wheel to zoom. Android emulator mouse wheel is unreliable; use pinch or **+ / −** on a device.
- Windows **Export** picks a **folder** (same idea as Mac) and writes `{package}.tme` / `.zip` / `.kml` there. Save no longer navigates into a highlighted subfolder; an existing file in that folder asks before replace.

## [1.3.0] — 2026-11-15

Android versionCode **103**.

### Added

- **Sort A–Z** on the airport list (next to **Quit project**): order by ICAO / TME code. Open/Add TME or ZIP no longer reorders airports.
- **Sort A–Z** on the airport parking list (by slot name). **Cancel** on the airport screen restores the previous parking order.
- **Mac / iOS export:** folder picker (Documents, Downloads, …) with a security-scoped bookmark, same approach as TgiModelTransformer.
- Optional **tower position shift** and **tower height AGL** on pushback airports. Height **0** writes no `.toc`; any other height writes `{icao}00.toc` (`container` at scale `0.0001`) and links it from the `.tsc` (`auto_height` / `use_height_offset`). **`[tower_position]`** is written in TSC and WAD (world units). **Export KML** adds a **Tower** pin. Tower position must not match the helipad or a parking slot.
- Optional **windsock** (`airport_windsock_large1`) and **helipad** (`airportmast03`, scale **2.5**, **−60.5 m**) on heliports. One row each, with a height offset (± m from 0; helipad offset is added to −60.5 m). Both use XREF `[direction]` from helipad heading (0 = heading 90°).

### Changed

- Tower dummy XREF is **`container`** at scale **`0.0001`** (FSG and FS4). `landrider01` was too small or unsupported on FSG mobile; Open still reads it.
- Coordinate field captions recommend **Google Earth decimal**. Set Google Earth **Settings** to decimal; DMS from Earth is rounded and positions are inaccurate.
- Airport edit screen uses a two-column field layout (heliport and pushback); phone portrait stacks the fields.

### Notes

- Aerofly uses only **one** extra airport mod per ICAO at a time. Other packages for the same airport are ignored.

## [1.2.0] — 2026-09-12

Android versionCode **102**.

### Added

- **Export KML** on the airport list: `{package}.kml` with a folder per airport, a helipad placemark, and a placemark per pushback slot (Google Earth `lon,lat,0`).
- User **GUIDE.md**, **CHANGELOG.md**, and **MIT** license for the public GitHub release.

### Notes

- A KML export does not clear the “unexported project” warning. Export TME or ZIP still does.

## [1.1.0] — 2026-09-12

Android versionCode **101**.

### Added

- Optional **`[sname]`** on dummy pushback airports (empty uses the TME code). Import assigns `[sname]` for pushback and heliport when it is not just the ICAO / TME code.
- **Add TME (FSG)** and **Add ZIP (FS4)** on the airport list to merge airports into the current project (duplicate TME codes skipped).

### Changed

- TSC/WAD **`[icao]`** for dummy pushback airports is the 4-character code plus two spaces (folder and file names stay `{icao}00`).
- Airport list **Cancel** renamed to **Quit project**.
- TSC parking section closer uses the same space indent as WAD. Export checks that every section opened with `<` (no `>` on that line) is closed with `>`.

## [1.0.0] — 2026-09-11

Android versionCode **100**. First tester build (TEST APK).

### Added

- New project, open FSG TME, open FS4 ZIP.
- Dummy pushback airports (`ICAO` + `00`) and 4-character heliports.
- Helipad position/heading; parking list (pushback only); helipad radius always **20** in TSC/WAD.
- Export Unix Store **TME** and Windows **ZIP (FS4)**.
- Google Earth decimal and DMS paste; WAD CalcES RAD conversion.
- Dark compact MAUI UI (Windows + Android). Quit via Shell flyout **Exit**.
