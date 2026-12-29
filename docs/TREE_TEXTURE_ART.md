# Imported tree textures

The main tree supports optional artist-authored texture assets without changing fruit picking, mesh generation or existing saves.

- Bark: `Assets/Resources/TreeTextures/Bark.png`
- Fruit: `Assets/Resources/TreeTextures/Fruit/apple.png`, `pear.png`, `cherry.png`, `peach.png`, `orange.png`, `apricot.png`, `plum.png`, `lemon.png`, `mandarin.png`, `pomegranate.png`

Unity imports these as Texture2D. With an asset present the material uses it; with an asset absent the existing deterministic procedural skin is generated. Imported textures are shared across fruit instances and never destroyed by the runtime tree. Suggested starting point: 256–512px per fruit, mobile texture compression, mipmaps, horizontal Repeat wrap, and profile on physical Android hardware. Textures should be independently tileable: do not rename the visual-concept images to these runtime paths.

**Status:** the optional texture-loading code is committed, but photographic bark/fruit artwork has not yet been imported or visually validated. The panorama concepts remain **references**, not ready-to-use 360-degree skybox maps.

## Transparent leaf picking

Each species' leaf is painted in code (`LeafTexture.For(species)`, 256 px, readable, made once and shared): its own outline, teeth and green, drawn in the same diagonal frame as the leaf mesh UVs (`ProceduralMesh.LeafArtUV`). The photo leaves that used to sit in `Assets/Resources/TreeTextures/Leaves/` were removed on 2026-12-29. The shader uses alpha cutoff 0.45, and taps pass through the transparent texels because the painted texture is readable; an unreadable texture would make the conservative picking fallback treat the leaf collider as opaque and protect hidden fruit. Any replacement leaf art must keep the cutout silhouette aligned to the leaf mesh UVs, use clamp/repeat appropriate for the atlas, and check mipmapping alpha edges. This pixel-aware picking path uses `Physics.RaycastAll` on taps only, not every frame. Unity device validation and an occlusion play test are still required.
