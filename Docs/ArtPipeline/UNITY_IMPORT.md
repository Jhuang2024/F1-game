# Unity import (GLB → prefab)

## glTFast

For optional prefab authoring, run `python3 Tools/ArtPipeline/stage_kit.py` from the repository root. It copies the kit from `Tools/ArtPipeline/Source` and the six runtime maps into `Assets/Art`, preserving existing work. Install `com.unity.cloud.gltfast` 6.0.1 locally in Package Manager to import the GLBs as GameObjects. Normal race startup uses procedural track dressing and does not need this package.

## KitAssetImporter (`Assets/Game/Code/Editor/ArtPipeline/`)

**F1 Game → Art → Import Kit GLBs → Prefabs.** For each imported GLB it:

- reads the `_LOD0/_LOD1/_LOD2` meshes → builds an `LODGroup`
  (transitions 0.5 / 0.18 / 0.02);
- reads the `_COL` mesh → a convex `MeshCollider` (renderer stripped);
- sets Batching/Occluder/Occludee/GI static flags;
- enables GPU instancing on materials;
- writes a `SourceAssetMetadata` provenance asset (with SHA-256) next to the
  prefab under `SourceMetadata/`;
- saves the prefab under `<category>/Prefabs/` and a report to
  `Docs/ArtPipeline/KIT_IMPORT_REPORT.md`.

It is **package-agnostic**: it post-processes the already-imported GameObject via
`AssetDatabase`, so it compiles whether or not glTFast is resolved; an
un-imported GLB is skipped with a clear message rather than failing the build.
It never overwrites manually-edited prefabs outside its own output folders.

## SourceAssetMetadata

Editor-only `ScriptableObject` linking each processed asset to its source +
licence (mirrors `asset_manifest.json`). **F1 Game → Art → Validate Art
Provenance** flags any prefab without a record and any incomplete record.

## Colour space & texture settings

`UrpMaterialBuilder` sets normal maps to `NormalMap` type and MaskMaps to linear
(sRGB off); base colour stays sRGB. Mipmaps on. See MATERIALS_AND_LIGHTING.
