# GA3 models go here

The scene builder (menu **Isyarat > 2 · Build lesson scene**) looks in this folder and places:

| File name contains | Goes into | Scaling |
|---|---|---|
| `gen_fitted`, `whiteboard` or `gen_` | the whiteboard slot beside Dr. Lintang (replaces the placeholder board) | scaled to 1.4 m wide |
| `scan_fitted` or `scan` | the side-table slot (replaces the grey placeholder cube) | **not rescaled**: keep the real size you measured for GA3 section 1.4 |

- `.fbx` and `.obj` import natively. For `.glb` / `.gltf`, add the package **glTFast** first: Window > Package Manager > + > *Add package by name* > `com.unity.cloud.gltfast`.
- Gaussian splats (`.ply`, `.spz`, `.sog`) need a splat renderer package and are not placed automatically; they are git-ignored here because big files belong in the team cloud folder (GA3 rules).
- After adding or replacing a model, run **Isyarat > 2 · Build lesson scene** again.
