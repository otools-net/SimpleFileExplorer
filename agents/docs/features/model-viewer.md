# 3D models in the viewer (glTF, GLB, STL, OBJ)

Code: client `src/Sfe.Web/src/app/formats/model/` (`model-files.ts`, `model-view.component.ts`, `model-resources.ts`,
`model-scene.ts`, `model-drawing.ts`, `model-texts.ts`), `MODEL_FORMAT` in `formats/formats.ts`. Samples:
`tests/samples/formats/cube.glb`, `crate.gltf` + `crate.bin` + `crate.png`, `pyramid.stl`, `pyramid.obj` from
`agents/tools/samples/make-models.mjs` (imported by `make-formats.mjs`). Tests: client `model-resources.spec.ts`,
`model-view.component.spec.ts`, `formats.spec.ts`; e2e `models.spec.ts`. Docs: `docs/user-guide/viewer.md#3d-models`
(screenshot `viewer-model.png`, scene `models` of `docs-screenshots/shots.mjs`). Epic step B7.5 (2026-12), built
from the Khronos glTF 2.0 specification; no server part, no setting, no right (the files are read through the file
route the viewer already uses, `FileSource.original`).

## How it is drawn

- three.js **0.187.0** (MIT, from npm, pinned exactly; `@types/three` 0.187.0 as a dev dependency, MIT, its own
  type-only dependencies are dev-only too) in a lazy chunk (`model-scene`, 664 kB raw / 137 kB gzipped), loaded through
  the `MODEL_DRAWING` token (`model-drawing.ts`), so the component's chunk is small and tests give a fake (Angular's
  test runner can't `vi.mock` a relative module).
- `showModel`: `WebGLRenderer` (a `ModelProblem('webgl')` when it can't be made), scene background `--reader-bg` of the
  view, `RoomEnvironment` through `PMREMGenerator` (glTF's metallic materials need an environment), a hemisphere light
  and a light on the camera; `OrbitControls` with damping (mouse: left turns, wheel zooms, right moves; touch: one
  finger turns, two pinch and move). Framed from the bounding sphere at the start (`saveState`), **Reset the view**
  goes back there (`controls.reset()`). Drawn by `setAnimationLoop` only when `controls.update()` says the view moved.
  `ResizeObserver` on the canvas; `dispose` frees geometries, materials, textures and the context (`forceContextLoss`:
  browsers keep only a few WebGL contexts).
- STL (`STLLoader`, its point colours when it has them) and OBJ (`OBJLoader`, its materials replaced by the same plain
  grey: `.mtl` files are not read). glTF/GLB through `GLTFLoader.parseAsync(data, '')`; no Draco, meshopt or KTX2
  decoders (they need extra files and WASM): such models fail with the "could not show" sentence. Animations are
  not played. Status line: kind, triangles (index count / 3), size.
- The host has `data-owns-keys`: the viewer's wheel and swipes don't step to the next file over the canvas
  (`viewer-gestures.ts`); the canvas has `touch-action: none`.
- No thumbnails of models (none asked in B7.5): the listings show the file icon.

## A glTF model's other files (decision, B7.5)

- **Loaded from the model's own folder, through SFE's file route, with the user's rights**, rather than GLB/embedded
  only: a `.gltf` usually comes with its `.bin` and pictures. `externalUris` lists `buffers[].uri` and `images[].uri`
  (not `data:`) from the JSON (a `.glb`'s first chunk read by `gltfJson`); `resourcePath` maps each to a path beside
  the model and refuses (null → `ModelProblem('outside')`, before anything is fetched) any scheme (`http:`, `blob:`,
  `file:`, `C:`), a leading `/` or `\`, `?`/`#`, empty segments, `..` (also `%2E%2E`), backslashes and control
  characters after decoding. Subfolders are allowed. `loadResources` fetches them one by one through
  `FileSource.original` (so a connection's or share's own route; a 404 or a refusal = `missing`, naming the file).
- Bounds: the model ≤ 64 MB (`MAX_MODEL_BYTES`, by its listed size and again while reading), its files ≤ 128 MB in all
  (`MAX_RESOURCE_BYTES`, `Content-Length` first, then counted while streaming: `readAtMost` cancels past it), at most
  256 files (`MAX_RESOURCES`).
- **The page's CSP refuses `fetch` of `blob:` and `data:`** (`connect-src 'self'`), which three.js's `FileLoader` and
  `ImageBitmapLoader` use, so a glTF with any buffer or picture besides a GLB's own chunk failed. `readGltf` registers a
  GLTFLoader plugin that replaces the parser's `fileLoader` (buffers read from the `Blob`s SFE loaded, or decoded from
  `data:` by `dataUriBytes`) and `textureLoader` (a `TextureLoader`: `<img>`, which `img-src … data: blob:` allows); a
  `LoadingManager` URL modifier turns the model's names into `blob:` addresses SFE made (revoked after), anything else
  into `data:,` (fails). **Trap when updating three:** `fileLoader` and `textureLoader` are fields of `GLTFParser`
  (set in its constructor, read by `loadBuffer` / `loadTexture`); check they still are, then run `models.spec.ts`
  (the crate has both an outside buffer and an outside picture). The CSP was not widened.
- `ApiTests.WebClientHasNoExternalResources` allows the host `i.test`: three.js's `/^(https?:)?\/\//i.test(url)`
  reads as `//i.test` to the test's pattern.
