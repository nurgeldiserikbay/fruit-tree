# Fruit Tree development state

## Toward hyperrealism: URP and an HDRI sky (branch `urp-realism`, started 2027-01-01)

The user wants the game to move toward hyperrealism, in the spirit of RDR2, as far as a phone allows. They said the tree does not match the sky at all, and the grass and the rest do not look good. The reason: every material lights itself with its own constants, unrelated to the sky photo. There are no real shadows, the colour is in gamma space with no HDR or tonemapping, the branches are straight spokes, and the lawn reads as a carpet.

The user chose to move to URP, and to use a real HDRI sky (Poly Haven, CC0) whose light also lights the tree and the grass. The work happens on a branch, so `main` stays releasable for Play testing. After each step there is a Windows build (`Fruit Tree/Build Windows (PC preview)`) for looking at it on the computer. The A51 gets a lighter version.

1. [x] **Foundation:**
   - the URP package, pipeline assets for HIGH and LOW, and linear colour space;
   - every shader ported (the lit ones with real sun shadows and sky ambient);
   - `Standard` and `Unlit` lookups replaced;
   - the film light rebuilt as URP post-processing (bloom, tonemapping, grade) driven by the same `FilmLook`;
   - tests green, with the look roughly as before.

   What was done:
   - **Package and setup:** URP 17.6.0. The editor menu `Fruit Tree/Rendering/Set Up URP` (`UrpSetup`) makes three pipeline assets in `Resources/Rendering`, one per film level:
     - **High** (PC and strong phones): HDR, MSAA 2×, soft shadows 2048 in two cascades to 20 m;
     - **Medium** (the A51): no HDR, MSAA 2×, hard shadows 1024 to 14 m;
     - **Low:** no HDR and no shadows.

     Quality levels 0–1 use Low, 2 Medium, 3–5 High. The colour space is linear.
   - **Shaders:** `VertexLit` and `Wildlife` are rewritten in URP HLSL with the same property names:
     - **Light:** they take the real sun shadow (soft on High), light from the sky (spherical harmonics) and screen-space occlusion.
     - **Extra passes:** each also has shadow-caster, depth and depth-normals passes.
     - **Colour:** vertex colours are converted to linear.
     - **Normals:** zero-length normals fall back to up; before that fix they turned the grass tufts black.

     `Moment` and `Water` were adapted. Glow, Rain, CrownShadow and SoftSky stay unlit, which URP draws as they are. The old `Cinematic` image-effect shader is gone.
   - **Materials:** `LitShader` finds URP Lit (Standard outside URP) and sets its colour, texture, smoothness and emission. It uses `mainTexture`/`color`, because Lit's hidden `_MainTex`/`_Color` do nothing, and setting them left the fruit white. `LitReference.mat` (same GUID as the old `StandardReference`) keeps URP Lit in builds.
   - **Film light:** `CinematicLight` now drives a global URP Volume from the same `FilmLook`: Full has ACES tonemapping and soft bloom, and every level gets the colour grade, contrast, saturation, shadows/highlights and the green-calming hue curve. `RenderTier.Apply` switches the pipeline asset with the film level.
   - **Sky light:** ambient light is trilight, tinted by the mood's zenith and grass, at 0.76 of the old strength, so the sun's shadows read. Shadow strength follows the weather, from 0.35 in fog to 1 in clear sun. The painted crown shadow shows only when there is no shadow map. The light leak and shafts are halved, because in linear HDR they glared.
   Verified:
   - EditMode 265/265. The shader tests were replaced with tests for the Volume profile, HDR glow on Full only, the green curve, and each film level's own pipeline asset.
   - PlayMode 16/16.
   - Look previews: the crown and the branches cast real dappled shadows on the grass, and the fruit is red again. Dawn and evening are darker and moodier, and the night is deep blue.
   - Still to fix in the next steps: the painted sky, the saturated carpet grass, bright plastic fruit and sparse leaf cards.
2. [x] **HDRI sky:** a real sky panorama per mood, with ambient light from it, the sun's direction and colour matched to the photo, and the ground blending into its horizon. (Reflections from it are left for step 3, when the materials get their gloss.)

   What was done:
   - **Nine photographed skies** (Poly Haven, CC0): night with the moon, first light, sunrise, morning, day, golden hour, dusk, overcast and mist. The 4k HDR sources stay outside the project (`SkySources/`, ignored by git).
   - **Baker** (`Fruit Tree/Sky/Bake Photo Skies`, `SkyBaker`): reads each HDR and measures it:
     - the sun (or moon): direction, disc and colour, from the brightest patch against the ring around it;
     - the sky's light from above, at the horizon and at the zenith;
     - its light as spherical harmonics, normalised so that an even sky of brightness L lights like a flat ambient of L (Unity's own sum comes out 1.88 times too strong).

     It writes a 4096×1024 JPG from 11° below the horizon to the zenith (about 3.5 MB for all nine, BC7 on PC, ASTC 6×6 on Android) and `PhotoSkies.json` with the measurements, into `Resources/Skies`. Both sides must be powers of two: at first the skies were 4096×1152, and Unity silently left them uncompressed, 24 MB each in the PC build instead of 5.3. A test now checks that every sky is GPU-compressed.
   - **Sky shader** (`SoftSky`): shows the photographed sky in place of the painted gradient and clouds. It blends the two hour skies nearest the clock, then the overcast and the misty one by the weather. Each photo is turned so its sun stands where the scene's sun is, and the sun disc is drawn there. The far land strip, the fog under the horizon and the rain veil stay.
   - **Light from the photo** (`PhotoSky`, `EnvironmentController.ApplyPhotoSky`): the scene's sky light is the blend of the photos' harmonics, scaled so each hour keeps the brightness the palettes were tuned for, plus a soft bounce from the grass. It is weaker under a clear sky (1.1), so the sun gives the crown real light and shade, and stronger under overcast (1.7), when the sky is all the light there is. A floor on the light reaching upright surfaces keeps night and dusk readable. Unused sky pictures are released after 20 seconds.
   - **Sun and moon** (`DayCycle`): the heights now follow the photos (moon 60°, morning 38°, day 48°, golden hour 10°). The moon and the dusk sun now light the side of the crown the player sees; from behind the tree they left it black.
   - **Fog:** the far ground melts into the theme's land mist with only a touch of the sky's air, so no pale band shows where the ground meets the far land.
   - **Tests and previews:** the test and preview scripts now back up and restore the saves in `LocalLow/TheLightCome/Fruit Tree`. The PC build and the editor share that folder, and the tests were overwriting it.

   Verified:
   - EditMode 273/273. Eight new tests: every sky baked with its picture and measurements; the sun and moon heights match the photos; the hour skies blend smoothly; an even sky lights like a flat colour; the baked light is strongest from above; the two strongest hour skies are picked; only real mist switches to the misty photo; the sky shader can show a photo.
   - PlayMode 16/16.
   - Look previews at noon, 6:00, 8:00, 19:00, dusk, night, mist, rain, and looking out at the horizon: real clouds and sky colour at every hour, light and shade in the crown at noon, a readable blue moonlit crown at night.
   - Windows build: 170 MB, the skies 5.3 MB each. The new build runs on the PC.
   - Still to check: APK size and memory on the A51 with 4096-wide skies (ASTC 6×6, about 2.5 MB each, up to four loaded at once).
3. [x] **PBR materials:** photo bark, leaves, fruit, ground and grass with normal and roughness maps (ambientCG, Poly Haven, CC0).

   What was done:
   - **Photographed surfaces** (CC0): the bark photos are Poly Haven's `bark_willow_02` and `sakura_bark` by Charlotte Baglioni, and the lawn relief is ambientCG's `Grass004`. The 2k sources stay outside the project (`SurfaceSources/`, ignored by git).
   - **Baker** (`Fruit Tree/Surfaces/Bake Surface Maps`, `SurfaceBaker`): shrinks each source to 1024 (colour averaged in linear light). It writes the colour photo and a surface map: normal x and y in red and green (OpenGL convention), roughness in blue. The surface map is imported as linear data, BC7 on PC and ASTC 6×6 on Android.
   - **Import rules:** the old `TreeTextureImporter` forced every tree texture to sRGB at 512. It now keeps surface maps linear and gives the bark photos 1024 texels in BC7 and ASTC 6×6.
   - **Shader** (`VertexLit`): an optional surface map. The relief needs no mesh tangents: it works from how position and UV change across the pixel (cotangent frame). It adds a GGX sun highlight like URP Lit, with specular anti-aliasing so relief never sparkles, and the sky's real reflection. Reflections are weaker in the crown's shadow and in screen-space occlusion. Without a map (grass cards, flowers, scenery) everything stays matte as before.
   - **Sky reflection** (`SkyReflection`): a realtime reflection probe that sees only the sky sphere, which now sits on its own layer 30. It renders again only when the sky has changed (another hour's photo, the weather, the theme or the sun's turn), at most every 1.5 s, one face per frame. Faces are 128 px on HIGH and 64 below. The fruit (URP Lit) now mirrors the real sky too.
   - **Bark:** the stone fruit and citrus grow the smooth, banded sakura bark, and apple, pear and pomegranate the furrowed willow bark. A shade of 0.86 brings the photos down to real bark brightness. Roughness runs 0.6–1, so bark is never glossy.
   - **Bark proportions:** the bark photo wraps a whole number of times round each limb, about one photo per 1.2 m, and runs along it at the same scale. So the furrows keep their real shape on trunk and twig alike; before, one wrap stretched them 8× on thin limbs. The moss is a dull olive instead of the saturated green that glared on the lighter bark.
   - **Leaves:** `LeafTexture.SurfaceFor` draws a relief map over each species' painted spray:
     - each leaf is folded into a shallow trough along its midrib, with the rim curling down;
     - it is arched from stalk to tip, with soft side-vein grooves;
     - the upturned leaf bulges the other way and is matte, and the twig is round.
     - Roughness follows the species' gloss: citrus is glossiest.
     - The painted fold and sheen are halved, because the light now does them.
     - The sky reflection on leaves is kept at 0.35. At full strength the crown looked frosted, because a leaf inside the crown mostly sees other leaves.
   - **Lawn:** the photographed lawn gets Grass004's relief, roughness 0.75–1 and a faint sky sheen (0.3). At full strength it turned the morning meadow grey.

   Verified:
   - EditMode 280/280. Seven new tests: plain surfaces stay matte; the surface maps are linear, compressed, mipmapped and power-of-two; which species grows which bark; the bark keeps its proportions, with whole wraps and no seam; limb UVs follow the bark; the leaf relief (flat gaps, folds leaning both ways, citrus glossier than apple, made once); the sky probe sees only the sky and renders only on change.
   - PlayMode 16/16.
   - Look previews, including close-ups of the trunk and of the crown from below: plated bark with real relief and sun-dappled moss, leaves lit on one half of their fold, a textured lawn. No glints.
   - Left for step 4: the angular leaf silhouettes seen up close, and the hard seam where the leaders leave the trunk.
4. [x] **Shape and depth:** a gnarled tree with clustered foliage, dense varied grass, and ambient occlusion in the crown.

   What was done:
   - **Crown occlusion** (`CrownOcclusion`): once per tree, the leaves are counted into a grid of leaf area per cubic metre (32 cm cells, at most 28 per side). From every cell a vertex reads, the sky's light is followed out along 13 directions and dimmed by the leaves it passes, as through a real canopy. Most weight comes from straight up, then a ring at 55° and a weaker ring at 20°.
     - Each leaf and limb vertex stores the share of sky it sees in its colour alpha. It runs from 0.42 (light still bounces between leaves) to 1.
     - The shader dims only the sky's light and reflection by it; the sun keeps its shadow map.
     - Limbs are dimmed more gently than leaves. Surfaces that face down see the meadow's bounce light, which the crown does not block.
     - Only the grown tree reads it. The young garden tree rebuilds every frame, and its alpha means nothing.
   - **Contact shade** (SSAO, HIGH only): URP's screen-space ambient occlusion now runs on the High renderer. Settings: intensity 0.8, radius 0.35 m, depth-normals, half resolution, bilateral blur. It darkens the creases where the trunk meets the ground, where grass stands close, and where the basket sits in the lawn.
     - On the grown tree it counts only 30%. At full strength it treated every leaf as a wall and turned the inner crown black, and the tree already knows its own shade.
     - Leaves seen from behind write their turned-over normal, so the shade does not flicker over them.
     - Medium (Galaxy A51) and Low do not run it.
   - **Softer leaf edges:** cutout leaves use alpha-to-coverage with the renderers' 2× MSAA. The alpha is sharpened to about a pixel, so edges stay crisp but lose their stair steps.
   - **One trunk into the leader:** the trunk and its strongest leader are now a single tube, so no seam shows where the leader leaves the trunk. The other leaders start in the heart of the trunk and branch from its side, as at a real crotch.
   - **Gnarled wood:** the trunk (12 faces) and the leaders (10) swell into lumps and sink into flutes. These wander round as they climb, like twisted grain.
     - The lumps reach up to 10% of the radius and fade out on limbs thinner than 5 cm.
     - The normals follow each lump's flanks, and the hollows are a little darker.
     - The shape comes from plain maths on the tree's seed, never the seeded random, so every fruit keeps its place in the saves.
   - **Roots:** the five flares are curved: they swell out of the trunk, hug the ground and sink into the soil. Before, they were straight cones whose open tips stood above the lawn.
   - **Limb elbows:** each limb gets two short extra bends, like an old apple tree's turns toward the light.
   - **Real grass** (`MeadowBlades`): clumps of 6 to 12 curved, tapering blades, 10 to 34 cm tall, leaning out from their crown.
     - **Colour:** each clump has its own green: fresh, bluish or yellowing. A blade is dark at the foot, green along its length and sometimes dry at the tip.
     - **Where it grows:** Perlin patches make lush tussocks in one place and thin turf in the next. The grass thins over the roots, keeps clear of the basket and the brook, and sinks into the photo lawn before the painted cards far off.
     - **Drawing:** the meadow is cut into 8 sectors round the tree, so the camera skips the grass behind it.
     - **Light and wind:** the blades take the ground's upward light, glow a little when the low sun shines through them, and sway from their tips.
     - **Counts:** 4,200 clumps (about 190,000 vertices) on the full film light, 1,500 on the colour grade alone (Galaxy A51). GRAPHICS: LOW grows none and keeps the old short turf. The grass is rebuilt when the graphics setting changes.
   - **Painted crown shade** (`CrownShade`) is gentler: 0.8–1.12 instead of 0.62–1.18, because the occlusion now gives the depth. The two together made mornings and evenings gloomy.

   Verified:
   - EditMode 287/287. Seven new tests (`CrownDepthTests`):
     - inner leaves see less sky than outer and top leaves;
     - the crown shades its own fork, but bounce light reaches the darkest wood;
     - only the grown tree reads the baked shade, and its leaves use alpha-to-coverage;
     - SSAO runs on High only;
     - gnarled wood closes without a crack and faces outward;
     - the grass is within budget, grows on every side of the tree, keeps clear of the roots, basket and brook, and sways from the tip;
     - the grass grows the same every time.
   - PlayMode 16/16.
   - Look previews at noon, 8:00, 19:00, in rain and at night, with close-ups of the trunk, the crown from below and the ground.
     - A control shot without SSAO showed that SSAO alone blackened the inner crown.
     - With SSAO limited to 30% on the tree, the crown keeps its depth at about the old brightness.
     - Under rain clouds the crown is deeper, as under real overcast light.
   - Left for step 5: the cost of the grass and SSAO on phones with the full film light (Redmi Note 13 Pro), and the A51 check.
5. [ ] **Film polish and phone tiers:** per-mood grading, performance budgets, then the A51 check.

   What was done:
   - **A grade for every hour** (`FilmLook.Moods`): each of the seven sky moods has its own warmth, tint, shadow lift and exposure, on top of the glow, saturation and contrast it had.
     - Noon stays neutral. Sunrise and 19:00 are warm (golden hour the warmest), first light and night cool, dusk a soft mauve.
     - Night and first light are opened up by a fraction of a stop, so the tree stays readable in the blue.
     - The grade glides with the sky: it blends the moods by the same weights the sky uses (`DayCycle.CurrentSkies`), so it never jumps on the hour.
     - Weather takes it over: cloud takes out the warmth, rain greys and cools it, mist lifts the shadows and softens the contrast.
     - White balance and lift are baked into URP's grading table, so they cost nothing per pixel.
     - On the colour grade alone (Galaxy A51, no HDR) the exposure and contrast are set for LDR, so the picture is not flat and grey.
   - **Fixed: rain and mist were graded as a clear day.** The film light looked for the weather in `Awake`, before the weather existed, so it never found it. It now looks in `Start`.
   - **Frame budget** (`FrameBudget`, watched by `MobilePerformanceBudget`): when a phone cannot hold its frame rate, the picture gets one notch lighter, the loss that shows least first:
     1. the contact shade (SSAO) goes: its depth-normals pass draws the whole scene a second time;
     2. the 3D view is drawn at 840 instead of 960;
     3. half the grass;
     4. the film light drops from HDR to the colour grade;
     5. the 3D view is drawn at 720.
     - A phone is slow when its frames average 25% over the target (at 60 fps: under 48) for two 5-second windows in a row.
     - It waits after a start, a resume or a new notch, ignores hitches over 0.25 s (loading, an ad closing), and does not measure while the sleep timer slows the game.
     - It never goes back up in a session, so the picture never pumps. The notch is remembered for the next launch; a new version or a change of GRAPHICS starts from the full picture.
     - Phones only, and nothing is shown to the player.
   - **Measured** at phone size in the editor (draw calls / triangles):

     | Picture | Drawn at | Draws | Triangles | Grass vertices |
     |---|---|---|---|---|
     | Full film light | 960×2134 | 436 | 597k | 188k |
     | Full, no SSAO | 840 | 310 | 322k | – |
     | + half grass | 840 | – | 273k | 94k |
     | Colour grade (A51) | 960×2133 | 242 | 233k | 67k |
     | Colour grade | 720 | – | 218k | 34k |
     | GRAPHICS: LOW | 720×1600 | 135 | 179k | 0 |

     SSAO nearly doubles the geometry, so it goes first.

   Verified:
   - EditMode 295/295. New tests:
     - every hour has its own mood, noon is neutral, the warm and cool hours fall in order, and the weather takes the mood over;
     - the grade glides from one mood to the next without a jump;
     - the mood reaches both the HDR and the colour-grade phones;
     - each notch lightens the right thing; only a steadily slow phone loses one, not a hitch or a resting game; the notch is kept only by the version that learned it;
     - computers and the editor draw the full picture, and SSAO can be switched off.
   - PlayMode 16/16.
   - Look previews of all 11 moods (first light, sunrise, 8:00, noon, 19:00, dusk, night, rain, mist, cloudy 19:00) on the full film light and on the A51 colour grade.
   - Previews now run under their own product name, so they never touch the saves of the game on this computer.
   - Left: on the Galaxy A51 and the Redmi Note 13 Pro, the real frame rate, whether and when the budget steps down (`[FrameBudget]` in logcat), and the moods on their screens.

## Light frosted glass UI and a whole-tree home (2027-01-02)

- [x] The user: the UI did not match the picture. The screenshots should make a player want to play. Chosen from two mockups: A, light frosted glass. Also chosen: the whole tree on the home screen.
  - **Home camera:** the home screen shows the whole tree from across the meadow. The title is in the sky above the crown and the foot is above the buttons (`OrbitPickingCamera.HomeFraming`).
    - Play glides in to the branches (1.4 s, eased) and Main Menu glides back out. With minimal motion it snaps.
    - The camera takes no touches at home or while gliding. The garden close-up is never the home view.
  - **Style (`UiStyle`):**
    - Frosted glass over the orchard: soft white, a bright edge and a faint halo (`ButtonLook.Glass`, `PaintGlass`, `GlassText`).
    - Windows are warm milky cards with a white edge. The main action is a cream pill with deep green words; card actions are sage green.
    - Flat faces with soft shadows, no chunky rims or gloss. Icon badges are pale washes of their colour.
  - **Fonts:** Fraunces SemiBold for titles, Manrope Bold for buttons, rows and counters, Manrope Medium for text (OFL, licences next to the fonts). Sniglet and Varela Round are gone.
  - **`RoundedPanel`:** a see-through face gets its shadow and outline as rings round it, so nothing shows through the glass. Shadows fade out softly.
  - **Home:**
    - The title "Fruit Tree" is set in type over a soft dark glow, with "A QUIET ORCHARD" under it (the painted logo stays only for branding). Soft shades fade in at the top and the bottom, past the safe area, in place of the flat veil.
    - Below: a glass progress pill, the cream Play pill, and four square glass tiles (My Trees, Garden, Settings, How to Play) that fit any screen width.
    - Settings, help and privacy hide the home screen while they are open.
  - **HUD:** a glass counter pill with a thin white progress line, round glass buttons, a glass hint and a glass Find button. The tree name is quiet white text.
  - **Other windows:** window titles lose the leaf ornaments. Pause has a sage Continue and quiet cream rows.
  - **Checks:** EditMode 298/298, PlayMode 16/16. All 11 screens previewed (noon and 11:00, clear).

## Brighter, fresher picture (2027-01-02)

- [x] The user: the game is too dark, and the screenshots should make a player want to play. Chosen: keep following the phone's clock, but make every hour brighter, above all dusk and night (the user had tested at 20:40).
  - **Film curve:** Neutral in place of ACES (`CinematicLight`). ACES darkened the mid-tones and muddied the greens; Neutral keeps the colours. The film exposure is +0.3 stop (was +0.45 to make up for ACES). The contrast scale is 55 (was 45) to give back the depth ACES gave.
  - **Fresher greens:** the green calm is about a third of what it was (0.05 to 0.08), and saturation is up 0.06 at every hour.
  - **Brighter hours:** the hour's own exposure is night +0.8, first light +0.5, sunrise +0.15, golden hour +0.2, dusk +0.6 (at most one stop).
  - **Lighter crown and shade:** the crown's sky occlusion never drops below 0.62 (was 0.42), so the heart of the crown stays green. The clear sky lights the scene 1.35× (was 1.1). At dusk, at night and in a storm the sky light on an upright surface never drops below 0.24 (was 0.15).
  - Day is airy and green. Dusk and night read as moonlit blue with green leaves and bright fruit.
  - **Checks:** EditMode 296/296. Hero previews: noon, 17:00, 19:00, dusk, night and 8:00, close and wide.

## No stripes over the far land (2027-01-02)

- [x] The user sent a screenshot of the PC build (Clear kept, Day kept): pale vertical streaks, and a grey-green horizontal band between the meadow and the far land. Both came back in wide previews (1584×784).
  - **The vertical streaks** were the magic look's light rays: flat strips turned to the camera, drawn over the real sky and the haze of the distance. They are gone (`MagicAtmosphere`: the shafts, their mesh and settling). The motes, the screen leak and the vignette stay.
  - **The band** had three causes:
    1. The strip's foot was set for an eye 1.7 m up beside the trunk. The game camera is higher and off to one side, so the strip floated above the meadow's edge, and the sky under the horizon (fog colour) showed between them.
    2. The fog was whole at 33 m, so the last 10 to 25 m of the meadow was a flat sheet of fog colour.
    3. On a grey day the far land stayed crisp above a meadow that had vanished into fog.
  - **The fixes:**
    - **Strip on the meadow:** the foot follows the square meadow's edge in every direction, for the camera's height and place (`SoftSky` `StripFoot` and `EdgeReach`; C# mirror `HorizonPhoto.FootFor`, `EdgeDistance`).
    - **Edge haze:** the ground, stones and water turn to the fog colour over the last 6 m before the edge (global `_MeadowEdge`, 29 → 35 m; `VertexLit`, `Water`). The fog no longer has to hide the edge.
    - **Clear air:** in CLEAR the fog reaches past the edge (`FogEnd` grows with the square of the clear factor, up to 90 m; the other weathers are unchanged). Forty metres of clear air are hardly hazy.
    - **Same fog on the far land:** the strip's foot takes the fog that lies over the meadow's edge in that direction, thinning out with height (`EdgeFog`, linear fog by eye depth). On a grey or misty day the far land rises out of the same fog; on a clear day only a thin haze shows.
    - **Thinner seam:** the strip's misty foot is about a third as tall.
    - **Brook:** it runs out to the edge, into the haze, instead of ending on the grass. The bank stones still stop at 26 m.
- [x] **Verified:**
  - EditMode 296/296. One test removed: the rays test. Two new tests: the strip stands on the meadow from the game camera, and the meadow melts into the haze at its edge (beyond the far trees, whole at the edge, brook to the edge, both shaders read it). The clear-fog assertion now asks for the meadow to show out to its rim.
  - PlayMode 16/16.
  - Wide previews at noon, 15:00, looking out (sky view), mist and cloudy, magic look on. Before: rays and a thick pale band. After: a thin line of haze on the horizon.

## Realistic sparrows (2027-01-01)

- [x] The user asked for the sparrows to be realistic too, and to try the build on the Samsung. The three sparrows hopping on the grass were brown low-poly blobs: an eight-sided body, a six-sided head, one triangle for the bill and one for the tail, with no eyes, wings or legs.
  - **New mesh** (`Wildlife.BuildSparrow(hen)`, about 440 vertices): a house sparrow about 16 cm long, standing on its feet at the origin.
    - **Body and head:** an egg of a body tilted breast-up and a round head.
    - **Bill and eyes:** a stout cone of a bill, black on the cock and horn on the hen; dark round eyes.
    - **Wings and tail:** folded wings lying over the flanks with their tips crossing over the rump; a ridged tail, slightly notched.
    - **Legs:** thin pink-brown legs, each with three toes forward and one back.
    - **Normals:** every surface takes its normals from its own shape, so the body shades round, with no seams.
  - **Painted plumage** (`SparrowPainter`, `SparrowTextureBuilder`, `Resources/Wildlife/Sparrow.png`, 512×256): the cock on the left half, the hen on the right.
    - **The cock:** a grey crown down to the eye, a chestnut band from the eye round the nape, a black bill-to-eye stripe, a small white spot behind the eye, white cheeks and a broad black bib.
    - **The hen:** a buff stripe over a brown eye-stripe and plain grey-buff underparts.
    - **Back:** the mantle is rows of black-centred feathers with brown sides and buff fringes.
    - **Wings:** dark feathers with rufous and buff edges, chestnut shoulders and a short white bar.
    
    It is painted once in the editor (menu FruitTree > Wildlife > Paint Sparrow Plumage) and costs nothing at run time.
  - **Shared drawing tools** (`PaintKit`): the canvas and noise tools moved out of the flower painter so both painters use them. The flower atlas came out byte-identical after the move.
  - **Soft feather light** (`Wildlife` shader `_Soft`, sparrows only):
    - the sun wraps softly round the body, the sky lights the back and the belly sits in soft shade, close to the meadow's light;
    - the outline scatters a little light;
    - the eye and the bill each catch one small glint (gloss in vertex alpha; sparrows never flap).
    
    The flying birds, butterflies, hedgehog and garden props keep their old light, with a white texture.
  - **A pair and a lone cock:** two cocks and one hen. Hops are lower (5 cm, was 9). Between hops each sparrow keeps turning in quick little jerks, as real ones glance round.
- [x] **Verified:**
  - EditMode 264/264. A new test checks the plumage ships at 512×256, that the cock and the hen read their own halves, that the normals have unit length, and that the size and the feet are right. Its first run caught every body normal coming out zero: at sparrow size the raw slopes fell below what Unity will normalise, which left the bird flat-lit. Fixed by taking slopes per unit of u and v.
  - PlayMode 16/16.
  - Editor close-ups of the cock and the hen at noon, 18:24 and in the park under cloud, a low view of all three, and a fair "before" shot of the old mesh through the same lens. First passes looked like a quail (head too small, body too flat) with a sticker-like wing bar and a thin bib; fixed.
  - APK built (40.1 MB).
- [ ] On the Samsung A51: install `Builds/FruitTree-sparrows.apk` (it was not connected when the build finished) and look at the sparrows up close.

## Realistic meadow flowers (2027-01-01)

- [x] The user asked for the meadow flowers to be realistic too, for a "wow" look. The old flowers were flat, untextured kites of one colour each (pink pinwheels, yellow stars), which looked drawn next to the real lawn and leaves.
  - **A painted flower atlas** (`FlowerAtlasPainter`, `FlowerAtlasBuilder`, `Resources/Vegetation/Flowers/FlowerAtlas.png`, 1024×768, 4×3 cells of 256 px), painted from above as real flowers:
    - an oxeye daisy with two dozen toothed rays round a domed disc of florets;
    - a glossy buttercup;
    - a corn poppy with crumpled petals and a black blotch;
    - a frilled cornflower;
    - a red clover head, a few florets browning;
    - a notched pink campion;
    - the white lace of wild carrot with its one dark floret.
    
    The other cells hold a harebell's skin with five pointed lobes, a lance leaf, a clover leaf with its pale chevron, four buds (daisy, nodding poppy, cornflower, campion) and a stem strip. Clear pixels carry the colour of their nearest petal, so the smaller copies never get dark rims. The import keeps alpha coverage (cutoff 0.45) and the exact size (no power-of-two stretch).
  - **The painter** is plain C# with no Unity types, so it can be run and looked at outside the editor. It is painted once (menu FruitTree > Vegetation > Paint Flower Atlas) and costs nothing at run time.
  - **New flowers** (`Wildflowers`): eight kinds (daisy, buttercup, poppy, cornflower, clover, campion, wild carrot, harebell).
    - **Heads:** each head is a small 3×3 card, domed for daisies and clover and cupped for buttercups and poppies, with normals that follow the shape.
    - **Stems and leaves:** stems are thin and gently bowed. Lance leaves arch out at the foot; clover and buttercups have clover leaves held up on stalks.
    - **Buds:** some flowers are in bud; poppy buds nod.
    - **Harebells:** they hang one to three bells with flared, pointed lips.
    - **Sizes:** life size, give or take; heads are 1.3× so they read from the orbit.
  - **Drifts:** flowers grow in drifts of one kind, as in a real meadow. The drifts are placed in golden-angle steps round the tree, so no side is bare, with strays between them. HIGH grows 1600 flowers (was 700), LOW 650 (was 300). The flowers are still one merged mesh and one draw call, within 16-bit indices.
  - **Wind:** the `VertexLit` shader can now take how far a vertex bends in the wind from the vertex colour's alpha (`_SwayFromAlpha`), so the flowers' UVs are free for the atlas. Every other material is unchanged.
- [x] **Verified:**
  - EditMode 263/263. A new test checks the atlas ships at 1024×768, the eight kinds and the cell layout, and that the shader has the new switch. The flower mesh test now reads the bend from vertex alpha and checks that every UV is inside the atlas.
  - PlayMode 16/16.
  - Editor shots before and after, with full film light: the game view at noon and 18:24, a low view over the flowers at noon, 18:24, in the park and under cloud, and the mountains.
  - First passes: some atlas flowers needed redrawing (the clover looked like a sea urchin, the cornflower too spiky); life-size flowers were too small and sparse from the orbit, so they got bigger heads and denser drifts; the drifts left the camera's side bare until they were spread round the tree.
  - APK built.
- [ ] On the phones: the flowers up close and from the game view, and that turning stays smooth with 1600 flowers on HIGH.
- [x] Next, if wanted: the low-poly sparrows hopping on the grass still look like a game up close. Done in "Realistic sparrows" above.

## Tree and grass match the realistic landscape (2026-12-31)

- [x] The user said the backdrop and the tree did not match. Asked what exactly, they said the styles differ: the far land is realistic, but the tree and the grass look like a game. Three changes, the same meshes and card counts:
  - **Leaves as real sprays** (`LeafTexture`): every leaf card used to show one big leaf, so the crown read as large flat shapes. Now each card shows a thin twig with seven to eleven life-size leaves in the species' own outline, each a slightly different green, folded along a pale midrib, darker at the stalk and rim, with a soft sheen and the odd pale underside. Behind the twig sit six leaves of the next spray in the crown's shade, so the crown has depth and few gaps. Leaves cast a soft shadow on the ones beneath. Everything stays inside the card's hexagon, on the old diagonal, so UVs, wind and the tap test (a tap between leaves passes through) still fit. Smaller copies are built by hand so the small leaves do not thin away in the distance. No new draws from the tree's seeded random, so saved picks stay on the same fruit.
  - **A real lawn** (`PhotoScene`, `Resources/Ground/Lawn.jpg`): the meadow's ground was a photo of brown soil with weeds, tinted neon green; the park, city park, mountains and evening garden used a brownish photo. All five now share a real mown lawn, ambientCG **Grass004** (CC0, no attribution required, credited here), in near-natural tints: a little drier in the mountains, dark and cool in the evening garden. The two old photos are removed (APK 39.5 → 39.0 MB).
  - **Real grass tufts** (`GrassAtlasBuilder`, `Resources/Vegetation/Grass/GrassAtlas.png`): the painted cartoon tufts are replaced by tufts painted from 75–120 thin blades each, tapering to a fine tip and leaning out, dark at the root and lighter at the tip, back blades in shade, a few dry straws. One tuft is dry summer grass, one low and dense, two carry small purple or yellow wild flowers. Painted once in the editor (menu FruitTree > Vegetation > Paint Grass Atlas), so it costs nothing at run time. Import keeps alpha coverage in the smaller copies (cutoff 0.4).
- [x] **Verified:** EditMode 262/262 (the leaf test: readable, clear corners, a solid centre, a different leaf per species), PlayMode 16/16. Editor shots before and after, full film light: apple at noon and 19:00 up close and wide, cherry in the park, peach, orange by the lake, pomegranate in the Chinese garden, pear in the mountains. A first spray pass left the crown too thin (like early spring), so the sprays got more leaves and the shaded back layer; the first lawn and tufts were too dark, so both were brightened. APK built and copied to the Redmi.
- [ ] On the phones: the crowns, lawn and tufts, and that turning stays smooth. Next, if wanted: the meadow flowers are still painted.

## Film light: soft glow and a natural colour grade (2026-12-31)

- [x] The user asked for AAA graphics, scenes like Rivendell in the films. Step one of four, chosen by them: cinematic light (later: an own valley theme, materials, maybe URP). A last pass over the finished 3D picture, before the menus, so the UI is untouched (`CinematicLight` on the main camera, `Cinematic.shader`, kept in the build by `Resources/CinematicMaterial`):
  - **Glow:** bright sky and a low sun spread soft light over the leaves at their edges, like a soft-focus filter on a film camera. It is added in linear light with a screen blend, so nothing burns past white. It is built from a quarter-size copy of only the bright light (soft threshold), halved three more times and mixed back up (dual filter). One bright pixel between leaves makes no halo and cannot flicker. No sparkles: the calm, natural-light rule holds.
  - **Grade:** neon greens calm down a little, and a gentle S-curve gives depth without clipping. Shade is tinted slightly cool and light slightly warm; the tints change colour only, never brightness. Under one step of 8-bit dither keeps the sky gradients from banding.
  - **Follows the hour and the weather** (`FilmLook.For`, from `DayCycle.Current` and the blended `WeatherController.Shown`): near neutral by day; warmer, with more glow and depth and violet shade, at the golden hour and sunrise; cool and quiet at night; greyer and flatter in rain; a wider glow in mist. Bounded, so it never turns blinding, neon or grey.
  - **Phones** (`CinematicLight.Choose`): glow and grade with GRAPHICS: HIGH and at least 6 GB of memory (Redmi Note 13 Pro). The grade alone, one cheap pass, with less memory (Galaxy A51, 4 GB). On LOW the component switches itself off, so the camera skips the extra copy and it costs nothing. The glow levels use a float format where the phone has one; there are no per-frame allocations.
  - Not done, on purpose: HDR (memory bandwidth on phones), depth of field (needs a depth pass), linear colour space (every colour would need retuning).
- [x] **Verified:** EditMode, 7 new tests. Levels per phone; LOW is off; the grade stays natural at every hour in every weather; the golden hour is warm, night cool, rain grey, and mist spreads the glow; the shader ships with its five passes. On the GPU: black, mid grey and white keep their values and neon green calms; glow spreads past a bright edge, the far corner stays dark, and a single bright pixel makes no halo. Editor shots of 13 scenes, each off, grade only and full: noon, dawn, 19:00, 20:30, night, mist, rain, mountains at dawn, the evening garden, the Japanese garden and the lake. A first pass darkened the crown too much, so the curve was softened and the tints keep brightness.
- [ ] On the phones: the look, and that turning stays smooth (A51 grade only, Redmi full).

## Realistic far land for every theme (2026-12-31)

- [x] The user found the drawn horizon silhouettes poor and made eight realistic strips of distant land in ChatGPT, from the orchard concept, with a transparent sky. The scenes: orchard country, park woods, an old town, snowy peaks, cedar hills with blossom, karst towers, a lake shore, a Tuscan cypress garden. The originals are kept outside the build in `Art/References`.
  - **Prepared once:** each picture is cropped to its land, from the first tree tops down to where its own pale mist begins. Stray specks are dropped. Meadow and City Park had edges that did not join, so they got a soft cross-fade, and every strip now wraps seamlessly. Each is resampled to 2048×256 and saved in `Resources/Backdrops`. Import: no mipmaps (the strip is always seen near 1:1, so the jump in angle behind the view leaves no seam), repeats sideways, ASTC high quality. About 2 MB more APK.
  - **Drawn by the sky** (`SoftSky.shader` `PaintStrip`, `HorizonPhoto`): four copies wrap round the horizon. The strip's height comes from the picture's own proportions, so nothing is stretched. Its foot sits just under the horizon, where the fogged ground ends, and dissolves into the same mist. It is lit by the hour and the weather, and its far top takes on more of the air than its near foot. Evening Garden is tinted warm. The live sky, clouds, cloud bank, mist veil and night stay as before. The evening garden's copies alternate with mirror images: a cross-fade ghosted its cypresses, and the symmetry suits a formal garden.
  - **Replaces:** the drawn hills (kept as a fallback when a picture is missing), the sky's painted lake beside the lake strip, and the low-poly distant trees, which looked like toys in front of the strip. They are no longer built. Only the theme on show is in memory: the previous strip is unloaded on a switch.
- [x] **Verified:** EditMode 255/255. Two new tests: every theme has a 2048×256 strip that wraps (mirrored for the evening garden), with no mipmaps, its foot under the horizon and a low top; the sky shows the strip in place of the hills and brings the hills back without it. PlayMode 16/16: the park shows its strip and its distant trees are neither shown nor built. Editor shots for every theme: two outward views, the wide view and the game view, then 6:30, 19:00, 20:30, 23:00, mist and rain over the meadow, the evening garden at 19:00 and the mountains at dawn. APK built.
- [ ] On the phone: the strips in every theme, their sharpness, and no seam while turning.

## A forked, mossy trunk (2026-12-29)

- [x] As in the orchard concept, the grown trunk now forks low into leaders instead of running up the middle as one pole (`TreeGenerator.Generate`):
  - **The fork:** the trunk divides 0.75–1.5 m up, below the lowest limbs. Pear and plum fork into two leaders, the other trees into three (`FruitSpeciesProfile.PhotoLeaders`, `PhotoLeaderSpread`). The strongest leader bends away and climbs back through the middle to carry the top of the crown. The others lean out (widest in the vase-shaped peach and cherry) and fade into the middle of the crown. The pomegranate stays a many-stemmed bush.
  - **The crown keeps its shape:** above the fork every limb grows from the leader on its side, then bends to end where it always did. The crown outline, its fullness and the fruit seen from the game view stay as before. The fork is shaped from the seed with plain maths, never the seeded random, so every fruit keeps its draws and saved picks stay on the same fruit.
  - **Smooth wood:** the trunk and leaders are smooth curves with more rings (`Smooth`). Thick limbs no longer pinch where they turn from upright to leaning (`ProceduralMesh.BranchCurve` can carry each ring's frame along the curve; older calls are unchanged).
  - **Moss:** moss gathers in the crotch and on the upper sides of the leaders. It is a livelier green, and denser round the foot and in the fork than along the limbs (`GrowMoss`). It is still baked into the wood's vertex colours, so it costs no texture.
- [x] **Verified:** EditMode 253/253. One new test: every grown tree but the pomegranate forks below its limbs into leaders that start inside the trunk and have parted a metre up, keeps its 30 fruit, and has moss in the fork. The wood budget test still passes. PlayMode 16/16. Editor shots before and after: the trunk up close at noon and 19:00, the whole tree, and the game view. New tree thumbnails.
- [ ] On the phone: the fork and moss read well from the game camera, and turning stays smooth.

## Closer to the orchard concept: leaves, moods, meadow, weather (2026-12-29)

- [x] The user sent an orchard concept (a glossy apple tree, meadow flowers, an orchard behind, and the same tree at sunrise, in mist, on a sunny day and at night) and asked whether the game could look like that on a phone, with each fruit's own tree and weather that suits each landscape. What changed:
  - **Leaves:** each species has its own painted leaf (`LeafTexture.For`), with its outline, teeth, veins and green, drawn in code (256 px, readable for picking, made once and shared), instead of the pale cut-out photo. The ten photo leaves in `Resources/TreeTextures/Leaves` are removed (1.6 MB less in the APK). Plum, pomegranate and mandarin leaves are a little larger, so their crowns look fuller.
  - **Tree light:** the leaves use a soft wrapped light that rounds every clump, a broad sheen on the sunny side, and a warm glow through the leaves when the sun is behind the crown (`VertexLit.shader`); leaf minimum light .72 → .5 for real depth. Apples are a ripe crimson (`PhotoPeelTint`). The trunk is thicker at the foot with bigger root flares.
  - **The sun follows the hour** (`DayCycle.SunAt`, `EnvironmentController.SetSunAngles`): low behind the tree at sunrise, so the crown glows against a bright sky; high behind the player by day; low on the right in the golden hour; the moon high behind the tree at night.
  - **Moods:** a warmer sunrise, a golden 19:00, a mauve dusk and a deeper blue night (`DayCycle` light table). Mist now reaches in to the tree itself (`FogStart` comes closer with the veil) while `FogEnd` never comes nearer than 15 m, so the far side of the crown and its fruit still show.
  - **Meadow:** greener grass in the meadow, park, city park and mountains; 700 flowers on HIGH (was 520) and 300 on LOW (was 220), in larger patches, with bigger heads and a new taller pink cosmos.
  - **Distant garden** (`DistantOrchard`): soft round trees 12–19.5 m out, beyond the camera's orbit, between the fruit tree and the painted tree line: an old orchard in the meadow, blossom in the Japanese garden, cypresses in the mountains and by the lake. One merged mesh per theme, one draw call, no collider; the fog turns them to pale shapes in mist. Mostly seen through gaps in the crown and when zoomed out.
  - **Weather by landscape** (`WeatherController.Climate`): each theme weights clear, mist, cloud, rain and storm: mist and soft rain in the Japanese and Chinese gardens, morning mist on the lake, clear skies for the evening garden, more cloud over the city. Still never the same weather twice, storms only after clouds or rain, and a session never opens in rain.
- [x] **Verified:** EditMode 252/252 (new: each theme keeps the weather rules and has its own climate; far trees stand beyond the orbit and out of the stream; mist softens the crown but never hides its fruit; each species has its own painted leaf). PlayMode 16/16 (the environment now has two decorative renderers: the landmarks and the distant garden, each reused on revisit). Editor shots of the game view at 6:30, mist, noon, 19:00 and night, the meadow, the park, a wide view and outward views of the distant garden, over eight passes; new tree thumbnails.
- [ ] On the phone: the new look in every theme, and turning stays smooth with the extra flowers.

## A storybook look for every menu (2026-12-29)

- [x] The user found the menus "boring and unattractive". Every window and the HUD now share one storybook look (`UiStyle`, put on the scene-built menus by `UiSkin` once every bootstrap has added its buttons; the calm panel, diary, trees and garden build themselves in it):
  - a rounded, friendly title font (Sniglet ExtraBold, SIL OFL) and real icons (Material Icons Round, Apache 2.0), both shipped with their licences in `Resources/Fonts`;
  - cream paper cards with a soft shadow, and raised buttons in leaf green, warm orange or cream, each with an icon beside its label (`IconLabel`, `RoundedPanel` lip, gloss and gradient);
  - button labels in friendly title case ("Play", "My Trees", "How to Play", "Sound On") instead of capitals (`UiStyle.ButtonCase`; short marks like "II" or "HOLD 3s" are left alone);
  - the home screen shows where you are ("Tree 1 of 10 · 0 / 150 picked") above a large Play button, then My Trees and My Garden, then Settings and How to Play;
  - settings are rows with a coloured icon badge, the name, and a switch, the chosen value or an arrow (`SettingRow`); Sound Levels says what each slider covers (piano; rain, birds, brook; picking, leaves);
  - the garden's seed count sits on a card with a seed badge and reads "1 seed" / "3 seeds".
- [x] A window opened over another (help or privacy over settings, settings over pause, sound levels over settings and home, the diary over the calm panel) now hides the one below while it is open, so no card edges or buttons peek out round it (`CoverBelow`, `PanelEntrance.SetCovered`). The lower window stays open, so the screen flow and Back work as before.
- [x] Fixed: Back on Sound Levels closed Settings and left Sound Levels open on its own. Back and closing Settings now close Sound Levels first.
- [x] **Verified:** EditMode 248/248 (3 new: title case for button labels; mixed case and short marks left alone; a covered window hides but stays open). PlayMode 16/16. Editor shots of all 11 screens (home, settings, sound levels, privacy, help, garden, HUD, pause, trees, calm, diary) before and after.
- [ ] On the phone: the new menus feel friendlier, and nothing is cut off on the Redmi's tall screen.

## A sky worth looking at (2026-12-29)

- [x] The user still found the sky "not very good". The painted sky (`SoftSky.shader`, `PaintedBackdrop`) is reworked:
  - a bank of far cumulus stands behind the hills: rounded billowing towers, lit on the sun's side, cooler and flat underneath, greyer when it is cloudy (`_CloudBank`);
  - the overhead clouds have a sunlit edge and soft blue-grey middles;
  - tree lines are uneven canopies (a front and a lower back row, jittered, clumped, with ragged leafy edges) instead of one even row of domes; firs taper, umbrella pines spread;
  - the city skyline has two buildings to a block of their own heights, low lots, set-backs and the odd spire, each with a lit and a shaded side;
  - mountains are sharp ridged peaks with snow caps; the face turned to the sun is lit and the other in shade, following the real sun (`_SkySunDir`, set by `EnvironmentController`);
  - the Chinese garden has tall, separate bell-shaped karst towers in warm mist; the Japanese garden a far snowy ridge;
  - the further a layer, the more it takes on the colour of the air (aerial perspective, per theme);
  - the fog every hill dissolves into is now a mid-tone haze close to the far fields, so the pale strip where the fogged ground met the painted hills is much softer;
  - the sun's warm glow fades out at night.
- [x] Still drawn from one small noise texture, only where the sky shows, with no extra textures or download.
- [x] **Verified:** EditMode 248/248 (theme checks now require a mid-tone mist and a sensible cloud bank). PlayMode 16/16. Editor shots of all 8 themes at noon, cloudy, rain, night, two wide views and the game view with the magic look on, over four passes.
- [ ] On the phone: the new sky in every theme, and turning stays smooth.

## Smoother on phones (2026-12-29)

- [x] The user said the game stutters. The game drew every frame at the Redmi's full 1220x2712 (3.3 million pixels of leaves). On phones the 3D view is now drawn with its short side at 960 px on GRAPHICS: HIGH and 720 px on LOW or on phones with little memory, and the phone's display scaler stretches it (`MobilePerformanceBudget.RenderSize`, applied again when GRAPHICS changes). That is 38% fewer pixels on HIGH and 65% fewer on LOW.
- [x] No real-time shadow map on phones. The leaves, wood and ground use a shader that never reads it, so the whole crown was drawn a second time every frame only to darken a few fruit. The painted crown shadow on the grass stays.
- [x] The painted sky is drawn after the tree and the ground instead of before them, as Unity draws its own skybox. Its clouds and hills are now worked out only where the sky really shows, not over the whole screen and then painted over.
- [x] The sound levels were read from saved settings (a slow call on Android) by four scripts every frame. They are now read once and kept.
- [x] **Verified:** EditMode 245/245 (2 new: the view is drawn smaller on dense screens but never enlarged; the sky's draw order is after the tree and before glass and water); PlayMode 16/16; play-mode shots show the sky still behind the crown.
- [ ] On the phone: smoother turning and picking, menus still sharp enough.

## An enchanting garden, not spells (2026-12-29)

- [x] The user found the golden glow on every picked fruit unnecessary, and explained that "magic" meant a garden that feels like a magical garden, not literal magic. The 14 golden sparks that rose from each picked fruit are gone (`MagicAtmosphere.Sparkle` and its pool removed). The tiny cream tap dots (`FruitPickPulse`, there from the start) stay as the tap's confirmation.
- [x] By the same rule, the daytime motes looked like glowing orbs, fairy dust or fireflies at noon. They are now pollen and dust catching the sun: tiny pale specks with no halo, slower, about two thirds as many and fainter. The warm light, the light rays through the crown and the soft corners stay: they read as sunlight, not spells. Fireflies still come out at night.
- [x] **Verified:** EditMode 243/243, PlayMode 16/16; play-mode shots with the look on and off (meadow at noon and at 17:00, park, lakeside in the morning, the foot of the tree).

## No band above the menus, no shadow sweeping past on a turn (2026-12-29)

- [x] The user, on a Redmi Note 13 Pro, saw "a strange band at the top" of the home screen. Every menu lives inside the safe area, so its veil stopped below the camera cutout and left a bright strip above it (on the settings, collection, diary and seed-picker screens too, with veils up to 0.96). `SafeAreaFitter` now lays `CutoutTint` strips under every plain full-screen veil inside the safe area, also screens built while playing (found when the HUD's `hierarchyCount` changes). The strips cover only what the safe area leaves out, in the veil's own colour and fade; buttons and text stay in the safe area. Found in the scene: pause, parent options, tree collection, home, settings, how to play, privacy.
- [x] The user saw "a strange shadow flying across the screen, too noticeable" when moving. The magic look's soft corners and light from the top hang 11 cm in front of the lens and were placed in `MagicAtmosphere.LateUpdate` from `Camera.main`, while `OrbitPickingCamera.LateUpdate` moves the camera, in no set order. Measured in play mode with a swipe: the layers were off in 154 of 400 frames, once by 6 m, so a turn slid the dark corners across the screen or dropped them for a frame. They now ride on the camera itself (0 of 400 after). The light rays, which turn after the camera on purpose, dim while they trail the view by more than 6° and glow back once they catch up, so they no longer sweep across a quick turn; the slow idle drift trails by under 2° and keeps them on.
- [x] **Verified:** EditMode 243/243 (4 new: strips cover exactly the cutout and bars; full-screen veils get strips but cards, pictures and buttons do not; the screen light rides on the camera; rays dim on a turn but not on the idle drift). PlayMode 16/16. Play-mode shots of the home and settings screens with a faked top cutout, strips off and on.
- [ ] On the phone: the band is gone on every menu, and a quick swipe no longer shows a shadow.

## A painted sky in every theme (2026-12-29)

- [x] The user found the skyboxes "not good, they don't fit". They were 4K photos of real places (a misty pine forest for the meadow, dry hills for the mountains), blurred and paled under the magic look, behind the painted trees. Replaced all eight with a backdrop painted by the sky shader (`PaintedBackdrop`, `SoftSky`): soft drifting clouds with light tops and blue-grey undersides, over one to three distant silhouettes per theme. Meadow: blue-green hills with clumps of trees. Park: a line of round park trees. City park: a pale skyline behind the trees. Mountains: snow-capped peaks, foothills and firs. Japanese garden: misty mountains and flat-topped pines. Chinese garden: karst towers in warm mist. Lakeside: a calm lake with the far shore mirrored in it. Evening garden: violet hills under a peach sunset.
- [x] Each layer rises out of the mist where the fogged ground ends, so ground and painting meet without an edge. Weather and the hour still tint everything; cloudy and rainy weather bring more, greyer clouds (`EnvironmentController.Overcast`); mist veils the distance as before.
- [x] The photo panoramas are removed from `Resources` (they stay in git history), and so are `panoramas` / `usePhotoPanoramas` and the ground's fade into the photo. The test APK is 37.8 MB, was 65 MB. The only new texture is a 256x256 noise made at start-up.
- [x] **Verified:** EditMode 239/239 (3 panorama tests replaced by 5: the shader paints without a photo, every theme's silhouettes are low and seamless, the noise tiles, duller weather adds cloud, no photo ships). PlayMode 16/16. Screenshots of all eight themes looking out to the horizon, wide and from the game camera, cloudy, rain and night.
- [ ] On a phone: frame rate with HIGH (the sky now does a little more maths near the horizon), and how the sky feels in motion.

## Fewer glints; fruit at its true size, hanging from the wood (2026-12-29)

- [x] The user found "too many needless glints" in the magic look. Toned down every source but kept the warm light: a soft, broad sheen on fruit instead of a white glint on each one (gloss x0.7 under the magic, was +0.14), 36 small steady motes (was 90 twinkling), 5 fainter rays (was 7), the light from the top left 0.15 (was 0.22), a narrow, weak gold leaf rim mostly when the sun is behind (it lit every edge-on leaf card into glitter), a smaller sun glow on the sky.
- [x] The user found the fruit "the wrong size and attached unrealistically". Measured: every species was 8-12 cm (a cherry 7.9, an apricot 11.3, bigger than an apple), and every fruit hung on a 12-19 cm pin to a point in the air beyond the leaves. Now each species has its own width (`PhotoFruitWidth`: cherry 5 cm, apricot and plum 7, lemon 8.5, mandarin 9, pear 10, peach 10.5, orange 11, apple 11.5, pomegranate 12; true proportions, a little larger than life so small fruit still shows) and stalk (`StalkLength`: cherry 4.5 cm, pear 3.5, apple 2.5, down to 0.8 on stone fruit and pomegranate). Every fruit grows from a short spur (15-23 cm, bowing under it, part of the wood mesh, stays when the fruit is picked) on a real twig and hangs nearly plumb from its tip. Tap targets keep their old size. Wood on the 120-apple tree 10.5k to 13.7k vertices (limit 16k); leaves unchanged.
- [x] **Verified:** EditMode 237/237 (1 new: short stalks, fruit hangs plumb, cherry and apricot far smaller than an apple, tap target unchanged). PlayMode 16/16. Screenshots: the forest and the park from the game camera and wide.

## A picture-book meadow round the tree (2026-12-29)

- [x] The user shared a concept picture and a critique: the foliage is dense and noisy, the scene has no depth, the surroundings are monotonous. Agreed on the main point and fixed what a phone can afford; true bloom and screen blur (full-screen post effects on the built-in pipeline) stay out.
- [x] **Wildflowers** (`Wildflowers`, `GroundGenerator`): patches of daisies, buttercups, bluebells and pink campion round the tree, 0.8-6.2 m from the trunk, thickest close to it, each on a stem with leaves, every third in a tuft of long grass. One merged texture-free mesh, one draw call: 520 flowers (23.5k vertices) on GRAPHICS: HIGH, 220 (about 10k) on LOW, rebuilt when GRAPHICS changes. Heads tilt outward towards the orbiting camera and sway in the wind; they keep clear of the roots, the basket and the stream. They show and fade with the grass, so the gravel gardens and the lake shore stay as their photos show them; in MY GARDEN they ring the bed.
- [x] **A painted crown** (`TreeGenerator`): whole clumps share one tone in broad warm and cool masses of green (`ClumpTone`), leaf-to-leaf tone noise is about half what it was, each clump is lighter on top and darker beneath, and about one clump in ten below the sunlit top stays bare (`CrownWindow`), so limbs and sky show through: leaves 77.5k to 69.9k vertices. Both come from noise rather than the seeded random, so every fruit keeps its exact place and saved picks still match their fruit.
- [x] **Moss** on the upper side of the limbs and round the foot of the trunk, thickest on the shady side: baked once into the wood's vertex colours.
- [x] **The magic look is now the default** with GRAPHICS: HIGH (`MagicAtmosphere.Wanted`); LOW keeps the plain look. The light from the top left is a little softer (0.22, was 0.27). Its screen layers leave out the cells that add nothing (fill rate on a phone) and no longer make garbage every frame.
- [x] **Verified:** EditMode 236/236 (7 new: flowers keep off roots, basket and stream; one light mesh that sways at the top, fewer on LOW; hidden on gravel; crown windows and tone masses with the top whole; moss on some bark; the magic look follows GRAPHICS; the screen light skips empty cells). PlayMode 16/16. Play-mode screenshots before and after: the misty forest and the park from the game camera, wide and at the foot of the tree, the evening and the evening garden, and MY GARDEN.
- [ ] On a phone: frame rate on a slower phone with HIGH, how the flowers and the magic look feel in motion.


## Trial: a warm, magical look (2026-12-29)

- [x] The user felt something was missing to draw players in, and agreed to try a soft magical look instead of realism. Built as one switch (`MagicAtmosphere`, off by default, pref `FruitTree.MagicLook`; previews use `MagicAtmosphere.Override`), so the game is unchanged until it is turned on.
- [x] Trees and grass (`VertexLit`, global `_MagicLook`): warm sunlight and cool shade, a golden rim on leaf edges, lighter shadows (kept dark at night) and richer colour. Sky (`SoftSky`): the photo softens into a light, warm, blurred backdrop, plus a glow on the sun's side.
- [x] Light from the top left of the view and soft corners (two camera-fitted layers on the `Moment` material), 7 light rays crossing the front of the crown from the top left (they turn after the camera), 90 motes drifting in the sun on the player's side (`Glow`), 14 golden sparks rising from every picked fruit, fruit a little brighter and glossier. Rays and motes fade out at night and in rain.
- [x] **Verified:** EditMode 229/229 and PlayMode 16/16 with the look off. Play-mode screenshots off/on: noon, evening, mist, park, night, and a pick.
- [ ] Waiting for the user's verdict; then try it on the phone (motion, cost on a slower phone), and decide on a setting or making it the default.

## Every setting shows what it says (2026-12-28)

- [x] Went through each setting after the CLEAR report: SOUND, SOUND LEVELS, MUSIC, MOTION (tree sway, fruit regrowth, pick springs, basket, scenery blend, lightning flash; saved), VIBRATION, SCENERY, GRAPHICS (shadow, falling leaves, wildlife, leaf count; regrows the same tree), the sleep timer and slow view all do what their labels say. Play-mode screenshots of every weather and kept time of day in the misty forest and the park.
- [x] **MIST** looked almost like CLEAR (fog x0.85 against cloudy x0.90, nothing on the sky). It now brings the fog in close (x0.62) and lays a pale veil over the distance (`WeatherLook.Veil`, `_WeatherVeil` in `SoftSky`: the sky dissolves into the fog colour, fully at the horizon and half way up), and its fog turns pale instead of murky (`EnvironmentController.VeiledFog`). Clouds, rain and storm get a lighter veil (0.15, 0.3, 0.3); CLEAR none.
- [x] **EVENING** (19:00) looked almost like midday. The golden hour is warmer (tint 1.12/0.86/0.64, was 1.08/0.93/0.78), on the clock as well.
- [x] **Verified:** EditMode 229/229 (1 new: mist veils the distance, comes in closer than cloud, stays bright, its fog is pale and follows the hour's light; evening test stricter). PlayMode 16/16. Screenshots: the forest in MIST stands in pale fog; the evening sky is golden.
- [ ] On a phone: VIBRATION uses the system "touch" tick, so it is felt only when touch vibration is on in the phone's settings.

## CLEAR clears the air (2026-12-27)

- [x] Report from the phone: "chose CLEAR but the fog did not lift". Two causes: the first scenery is a photo of a pine forest taken in fog (that mist is part of the picture), and CLEAR only moved the 3D fog a little (x1.25), leaving the dawn and night haze and the haze laid over the photo as they were.
- [x] Clear weather now lifts three quarters of the dawn and night haze and moves the fog a further third out (`EnvironmentController.FogFactor`, `ClearAir`), and thins the photo's ground mist and pale distance (`_PanoramaMist` x0.35, `_PanoramaSoftness` x0.55). Mist, cloud, rain and storm are unchanged, and so is a misty dawn in those weathers.
- [x] **Verified:** EditMode 228/228 (1 new: CLEAR pushes the fog almost twice as far as MIST, lifts most of the dawn and night mist, the other weathers keep theirs). Play-mode screenshots of the misty forest and the park at noon, 23:45 and 7:00 in MIST and CLEAR: a clear 7:00 no longer looks foggy, no ground edge shows.
- [ ] The misty forest photo itself stays misty; a sunny photo for clear weather would need a second picture.

## The game's own piano replaces the recorded tracks (2026-12-26)

- [x] The six background tracks were made on Suno's free plan, which does not allow commercial use, so they are out of the game (`Assets/Audio` removed, the playlist is empty; the files stay in git history, commit 02bacb8). The rewarded "Sunshine" unit is now Fruit Tree's own (`FruitTreeReleaseConfig.RewardedAdUnitId`, production builds only).
- [x] **Composed while playing** (`PianoComposer`, pure logic): slow chords in G major for the left hand (a bass note, then an open arpeggio or a softly rolled chord, each chord for two bars) and short phrases of 3-6 notes for the right, in steps of the G major pentatonic, ending on a long chord tone, then a rest of a few beats. 58-66 beats a minute. Each tree has its own chord progression and pace, changed at the next chord. Night (from the day cycle) puts the melody lower, slows it and thins it out; rain thins it a little.
- [x] **The sound** (`PianoVoice`): a soft felt piano made in code, no recordings. Eight slightly stretched overtones from two gently detuned strings, a quick bloom that settles into a long ring, a muffled felt touch, a soft damper, and a small warm room. 22 keys, rendered once at start on a background thread (about half a second in the editor), 11 MB in memory.
- [x] **Playing** (`PianoMusic`): notes are placed on the audio clock a quarter of a second ahead, so the timing never depends on the frame rate; 16 voices, never more than 9 heard at once. MUSIC: OFF and SOUND: OFF fade it out; the pause menu holds it; a recorded track assigned to a scenery still takes over. Follows the Music volume. Only in the real game scene.
- [x] The pick notes (D, E, G, A) belong to the same scale, so a pick never clashes with the piano.
- [x] **Verified:** EditMode 227/227 (9 new: every note has a key, the melody keeps to the scale, rests between phrases, night lower, slower and sparser, dusk and dawn ease, a new tree's mood waits for the next chord, keys clean and fading, in tune at 440 Hz, rendered quickly and small). PlayMode 16/16 (1 new: the piano starts by itself, follows MUSIC and SOUND, gives way to a recorded track). An offline mix of 2 min 15 s (day, a second tree, night with rain): 100 notes, peak 0.57, no clipping.
- [ ] On a phone: how it sounds against the nature sounds, its loudness, whether the start is quick enough.

## Young tree grows smoothly (2026-12-26)

- [x] Report from the phone: "the sprout's growth stutters and looks choppy". Cause: while growing on screen the young tree was destroyed and made again ten times a second: new objects, meshes, two materials, a texture lookup and two non-convex `MeshCollider`s cooked each time (hitches on a phone), and the steps were visible.
- [x] `TreeGenerator.GenerateYoung(species, seed, growth, withColliders)` now refills the same objects and meshes in place (`ProceduralMesh.BuildInto`/`Clear`, reused builders and arrays, a leaf no longer allocates); the tap colliders are left out while it grows and come back with the last build (a disabled `MeshCollider` ignores a mesh given to it, so it is switched on first). The growing animation rebuilds 30 times a second (a few millimetres each time).
- [x] Nothing pops any more: a new side shoot grows out of the trunk with its leaves unfolding (instead of appearing several centimetres long with grown leaves), root flares spread out, twig leaves unfold as the twig lengthens, and the crown's soft lighting comes on gradually (it switched at half growth).
- [x] Garden camera: a young tree is framed in the band between the card and the buttons (`GardenVisibleHeight` .58, a little side room), so while it grows it no longer climbs under the card or past the screen edges. A sprout is still seen from 1.8 m.
- [x] **Verified:** EditMode 218/218 (2 new: refilled in place, same result as a fresh build, collider back at the end, blossom on and off; no step of 0.002 growth adds more than 10 % leaf area, worst 5.8 %). PlayMode 15/15. Play-mode film of an apple growing from 0.08 to 0.62: same objects all through, collider back at the end, the camera follows within a few centimetres and the tree stays in view. A growing frame costs about 2.7 ms in the editor.
- [ ] On a phone: how the growth looks when coming back to the garden and after sunshine.

## Garden save: a second copy, newest wins (2026-12-26)

- [x] Report from the phone: "what I planted seems to disappear the next time". In the editor the full path keeps the tree: plant, leave the garden, play, come back, pause, quit, relaunch, open the garden (a play-mode check, bed 1 still a sprout with its tree drawn). On Android `File.Replace` is two plain renames (checked in libil2cpp), there are no scene reloads and the ad callbacks run on the main thread, so no cause was found in the code; the likeliest one is a reinstall (a Play testing build and the debug-signed APK cannot update each other, and uninstalling wipes the app's data).
- [x] Hardened anyway (`GardenSaveRepository`): every save also writes a copy to PlayerPrefs (`FruitTree.Garden.Copy`), and is numbered (`saveCount`); loading takes the newest readable of the file, its `.tmp`, its `.bak` and the copy. A garden file that cannot be read is kept as `.unreadable`, never written over and never made the backup. If `File.Replace` fails for any reason the save is done by hand.
- [x] **Verified:** EditMode 216/216 (3 new: the tree comes back from the copy when the files are gone, the newest copy wins over an older backup or copy, an unreadable file is kept aside). The play-mode check passed again and the copy held the tree.
- [ ] On a phone: plant, close the game from recent apps, open it again.

## My Garden polish: a real bed, a watering can, touch (2026-12-26)

- [x] **The bed** (`GardenProps`, built in code for the Wildlife shader, so it dims with night and weather): a ring of short light-wood logs edges the soil, and a small sage-green watering can with a brass rose waits just outside it, behind the tree and to its right. Both also give the eye a sense of size: a 28 cm sprout now reads as a sprout.
- [x] **Watering with the can:** WATER lifts the can, tips it over the soil by the trunk and pours from the rose (small drops, sized for how close the camera is); the soil darkens only once the water lands, the tree sways, the can goes back. A sprout is watered from just behind it (the close portrait view is narrow), a bigger tree from its right. Planting a seed now waters it in too, so the first moist hours come with it.
- [x] **Camera:** a small garden tree is seen from a step away (at least 1.8 m, slightly from above) with its bed round it, instead of filling the screen; an empty bed is seen from above, ready for a seed; a grown garden tree uses the orchard's angle.
- [x] **Touch:** a tap on a young tree or its bed gives a soft leaf rustle, a little sway (small trees bend further) and a light tick; a tap on an empty bed opens the seed list. Ripe trees are left still for picking. New `OrbitPickingCamera.TappedWithoutFruit` event.
- [x] **The tree's own story:** each bed keeps its planting day and counts its harvests (`firstPlantedTicks`, `harvests`, schema still 2; older trees take their last planting time). The card reads "BED 2 OF 6 - PLANTED 3 DAYS AGO - 2 HARVESTS".
- [x] The seed list is opaque, so the garden card no longer shows through it.
- [x] **Verified:** EditMode 213/213 (5 new: planting day and harvests, age line, older saves, bed edging and can, rustle). PlayMode 15/15. Play-mode screenshots by night and day: every bed, the can lifting, pouring and back, the young tree being watered, the seed list, planting with its first watering; a touch on the sprout started its sway.
- [ ] On a phone: how watering with the can feels, the rustle loudness, tapping a young tree.

## Rare moments and an observation diary (2026-12-26)

- [x] **Rare moments** (`RareMoments`, `Assets/Scripts/Environment/`), only while playing in the orchard, by chance, at least 2-4 quiet minutes apart (a look-round every 10 s once the gap has passed):
  - **Rainbow:** when rain or a storm gives way to clear or cloudy sky in daylight (80 %), an arc of soft colour bands (red outside) rises behind the crown, seen through the leaves; it eases in over 8 s, stays 45-70 s, fades over 10 s, and leaves early if the rain returns or evening comes. It stays behind the tree from wherever the player looks, and its feet fade out before the horizon so it never cuts across the scenery photo.
  - **Hedgehog:** from dusk to first light, not in rain: a spiny low-poly hedgehog (`Wildlife.BuildHedgehog`) shuffles across the grass just beyond the trunk, where the portrait view sees under the crown, stopping now and then to sniff. Starts only when that grass is on screen (not zoomed into the leaves); written down once it is actually in view.
  - **Falling star:** on a clear night, a short bright streak (0.9 s) across the top of the sky.
  - **Owl:** on a quiet night, a soft distant tawny-owl call (procedural: a hoot, a pause, a short pair and a long wavering hoot, a faint echo), panned to one side; not counted when the sound is off.
  - One new shader, `FruitTree/Moment` (unlit, mesh colour, alpha or additive), through `Resources/MomentMaterial`.
- [x] **Diary** (`MomentDiary`, PlayerPrefs `FruitTree.Diary.<Kind>.Count/.First`; `DiaryPanel`, opened by the new DIARY button on the calm sheet): a page per moment with its little story, the day first seen and how often ("First seen 26 Dec 2026 - twice"); a page not met yet says only when to look. No totals, rewards or deadlines. The first sighting of each shows a quiet note under the tree name for a few seconds ("New in your diary: Hedgehog"), never over a menu.
- [x] **Verified:** EditMode 208/208 (11 new: when each moment may happen, rainbow after rain, minutes apart, rainbow colours and fading feet (caught a NaN at the outer edge), rainbow timing, falling star timing, hedgehog walk in view and clear of the trunk, hedgehog mesh, owl call shape, diary first day and count, page texts). PlayMode 15/15. Play-mode check in the real scene: each moment started, was written in the diary (count 1, today) and showed its note; screenshots of the rainbow through the crown, the hedgehog behind the basket at dusk, the falling star at night and the diary; Back closed the diary first, then the calm sheet.
- [ ] On a phone: how often moments come in real play, the owl's loudness, whether the falling star is noticed through the leaves.

## Calm panel: keep a weather, keep a time of day, sleep timer, slow view (2026-12-26)

- [x] **Moon button** in the top-left corner of play (a copy of the pause button, mirrored, with a crescent drawn in code) opens `CalmPanel`, a low sheet built in code that leaves the sky and the crown in sight, so each choice is seen as it happens. A tap on the sky above the sheet, BACK or Android Back closes it. Hidden with the rest of the play controls in Zen mode and the garden.
- [x] **Weather:** AUTO, CLEAR, MIST, CLOUDS, RAIN, STORM. A kept weather glides in over 4 s and stays (no timed changes, no new weather per tree) until AUTO; remembered (`FruitTree.CalmWeather`, -1 = auto) and used at the next launch.
- [x] **Time of day:** CLOCK (the phone's hour, as before), MORNING (misty sunrise, 6:30), DAY, EVENING (golden hour, 19:00), NIGHT (fireflies, crickets). Glides over a few seconds; remembered (`FruitTree.CalmTime`). Previews and store art still force noon.
- [x] **Sleep timer:** OFF, 15, 30, 60 MIN with an "ends in 29:59" countdown. While it runs the screen stays on; over the last minute sound and light fade out (an eased curve, a top-most veil to 90 % dark), then the phone may lock by its own setting and the game drops to 10 fps. Any touch, Back or coming back to the app wakes everything at once; the waking touch is caught by the veil, so it never picks fruit or presses a button. Not remembered: every session starts without a timer.
- [x] **Slow view:** after 20 s without a touch the camera eases into a drift round the tree (2.2°/s, a lap in under 3 min); any touch stops it. Off by default, remembered (`FruitTree.CalmDrift`). Menu taps count as touches, so closing the pause menu never starts a sudden turn.
- [x] **Verified:** EditMode 197/197 (7 new: weather choice saved, kept times look right, time choice beats the clock but not previews, fade only in the last minute and without steps, countdown text, slow view waits and eases in, moon icon). PlayMode 15/15. Play-mode check in the real scene: the moon button opens the sheet; RAIN + NIGHT gave rain 0.6 and full fireflies after 6 s; 30 MIN held the screen awake; at 30 s left the volume was 0.48; at the end volume 0, 10 fps, the phone's own sleep setting back; Back woke it (volume 1, 60 fps) without closing the sheet, a second Back closed it without pausing. Screenshots of each step.
- [ ] On a phone: falling asleep with the timer (does the screen lock after the fade), drift speed, chip sizes for fingers.

## The orchard follows the phone's clock (2026-12-25)

- [x] **Time of day** (`DayCycle`, `Assets/Scripts/Environment/`): the local hour sets a light layered over the weather (`EnvironmentController.SetTimeOfDayLook`, the same sky, surface, sun, fog and ambient path the weather uses). Key hours eased into each other: soft blue night (21:30-4:30), cool misty first light (5:30, fog brought in), warm sunrise (6:30), morning, plain day 10:00-17:30 (exactly as before), golden hour (19:00), lilac dusk (20:30). The look glides over a few seconds when the hour changes while playing and opens directly on the hour at launch. Weather and hour multiply, with a brightness floor so fruit stays findable in a storm at night.
- [x] **Night life:** fireflies (`FruitTree/Glow` shader, one draw call, animated on the GPU: each drifts and blinks slowly) hover over the grass by the trunk and in front of the crown. The portrait camera sees only a narrow slice past the crown, so the swarm stays on the camera's side and turns after it slowly when the player orbits. A few appear at dusk, all at night, none in rain. Crickets (procedural, three at different pitches, a seamless 8 s loop, Nature volume) sing at night and quieter in rain.
- [x] **Day life:** birdsong is silent at night and more frequent at sunrise; the flock and sparrows sleep at night, butterflies fly only in daylight.
- [x] Store art and preview captures force noon (`DayCycle.OverrideHour = 12`).
- [x] **Verified:** EditMode 190/190 (9 new: noon unchanged, night look, dawn and golden hour, smooth round the clock, clock minutes, night storm brightness, fireflies in the portrait view, firefly shares, crickets loop). PlayMode 15/15 (the music test now counts the pick-notes source added in the previous step). Play-mode screenshots at 0:00, 5:45, 6:30, noon, 19:00, 20:45 and a night storm.
- [ ] On a phone at night: brightness of the night look, firefly size, cricket volume. A Settings choice (clock / always day) comes with the calm panel in the next step.

## Picking feels nicer: notes, basket, branch spring, vibration (2026-12-25)

- [x] **Notes:** each pick plays a soft plucked note (`OrchardAudio.CreateNote`, a sine with a quickly fading bell partial) that walks up and down D, E, G, A over two octaves, never repeating, and starts again near the middle after a 2.4 s pause. Those four notes belong to the G major pentatonic the game's piano plays in (the six recorded tracks used before were in E minor, G major, D major and C major, which also hold them), so a pick never clashes with the music. Quiet, follows the Effects volume and mute.
- [x] **Basket:** a woven basket (`HarvestBasket`, built in code: walls, rim, handle, a procedural weave texture, a soft contact shadow) stands on the grass left of and behind the trunk. A picked fruit lifts off its twig and flies to it in an arc (0.45-0.85 s), lands with a little bounce and a soft thump, and the heap grows from the first fruit to a full dome at the last one (up to 60 fruit shown, each copying the real fruit's size and skin). Small fruit like cherries get a smaller basket so the heap still fills it. The heap sinks away when a new tree starts; the basket hides while a tree has no fruit.
- [x] **Branch spring:** the leaves and twigs around a picked fruit bob up and settle in about a second (`_PickSprings` in `VertexLit.shader`, up to 4 at once, only for bark and leaves). Off with Reduced motion.
- [x] **Vibration:** a light system click on Android (`Haptics`, `performHapticFeedback`, no permission needed, follows the phone's touch-feedback setting). New Settings row VIBRATION: ON/OFF, on by default.
- [x] **Verified:** EditMode 181/181 (9 new tests: note walk and keys, note envelope, heap fill, heap fits every fruit size, cherry bowl, mesh size, flight time, vibration setting). Play-mode screenshots: the basket in the home view clear of the hint bar and the NEXT TREE button, empty, half and full apple heaps, a cherry heap.
- [ ] On a phone: vibration strength, the branch spring in motion, the flight arc.

## Saves checked across a relaunch, lost gardens get their seeds back (2026-12-25)

- [x] Garden saves written as schema 2 were rejected on load (fixed in 5a406c9). The build that had the bug then wrote an empty garden over the player's one, so the "file exists, no welcome seed" rule left those players with nothing to plant. The welcome seeds (apple plus one per cleared orchard tree) now go to any garden with no seeds and nothing planted (`GardenState.IsBare`); a seed is only spent by planting and a tree never leaves its bed, so a real garden never matches.
- [x] **Verified:** EditMode 172/172. A play-mode check in the real scene picked 20 orchard fruit, planted and watered a garden bed, picked 5 more, paused the app, then started play mode again: the orchard came back with 25 picked and the garden with its watered apple tree.

## Garden: real saplings, gradual watering, sunshine (2026-11-28)

- [x] **Young trees:** `TreeGenerator.GenerateYoung` (`TreeGenerator.Young.cs`) builds the tree for its growth instead of shrinking a grown one: a green 28 cm stalk with a few leaves, then side shoots one by one (lowest first), twigs, a sparse crown and blossom from 85 %. Every branch and leaf has fixed traits from a hash of the seed and grows in continuously, so the tree is rebuilt about ten times a second while it grows on screen and stays the same tree. A grown tree (fruit/rest) still uses `Generate`; ripening plays the orchard's blossom-and-fruit regrowth.
- [x] **Watering:** no jump any more. Watered soil stays moist 4 h and the tree grows 1.5x meanwhile (2 h sooner per watering); it can drink again once dry. The soil bed darkens and pales back as it dries, water falls in an arc onto the soil, the tree sways once as it drinks.
- [x] **Sunshine:** optional, 3 per local day, 2 h sooner, the tree grows into it on screen with a chime. Costs a short rewarded AdMob video (`AdMobRewardedProvider`, child-directed, G, like the interstitial); free for `remove_ads` owners. Test builds use Google's sample rewarded unit; the production unit is empty in `FruitTreeReleaseConfig.RewardedAdUnitId`, which hides the button until a real "Garden sunshine" rewarded unit exists in AdMob.
- [x] **Pleasure, not duty:** growth bar, soft chime at each new stage and at ripening, the camera frames a sprout close (`OrbitPickingCamera.SetCloseUp`). Nothing wilts or is lost when the player stays away.
- [x] **Verified:** EditMode 169/169 (13 garden tests); play-mode screenshots of every stage, the seed list and watering.
- [ ] Production: create the rewarded unit in AdMob and put its ID in `RewardedAdUnitId`.

## My Garden prototype (2026-11-28)

- [x] **Code:** `Assets/Scripts/Garden/`: `GardenState` (pure rules), `GardenSaveRepository` (`fruit-tree-garden.json`), `GardenScreen` (overlay built in code), `GardenController` (adds MY GARDEN to the home screen at runtime, no scene regeneration).
- [x] **Rules (calm by design):** every fully picked orchard tree gives one seed of its species (plus a welcome apple seed and one per tree already cleared). 6 beds. A planted seed grows by itself in 36 h real time (sprout, sapling, young tree, blossom, fruit) and never wilts, even after weeks away; a clock set back never shrinks it. Watering is optional: +3 h growth, then the soil stays moist for 1 h. A ripe tree has 60 fruit; once all are picked it rests 20 h and fruits again. No ads in the garden; garden picks never touch orchard progress.
- [x] **Verified:** EditMode 164/164 (8 garden tests); play-mode screenshots of home, six beds and the seed list.
- [ ] Try on a phone: tapping garden fruit, watering animation and sound, Android Back.

## Save batching, verification script and cleanup (2026-11-20)

- [x] **Code:** `OrchardGameController` no longer rewrites the JSON save on every fruit tap. Picks are batched and written at most 1.5 s after the first unsaved pick (unscaled time, so it still saves while paused). A tree clear, tree switch, rebloom, app pause, focus loss, quit and destroy still save immediately. A failed write is retried after 6 s instead of every frame.
- [x] **Build size:** removed the unused runtime package `com.unity.ai.inference` from `Packages/manifest.json` (no code referenced it). `com.unity.ai.assistant` (Editor-only tool) and `com.unity.purchasing` (required by `RemoveAdsPurchaser`) are kept. Unity regenerates `packages-lock.json` on next open.
- [x] **Fixed `tools/verify-unity.ps1`:** `Unity.exe` is a GUI-subsystem binary, so `& $UnityEditor` returned immediately with a stale exit code. The script printed "OK" for steps that had not finished (or had failed) and launched the next Unity instance while the project was still locked. It now uses `Start-Process -Wait -PassThru` and checks the real exit code.
- [x] **Verified in Unity 6000.6.8f1 (2026-11-21):** `tools/verify-unity.ps1 -BuildApk` passes: scene validation, EditMode 126/126, PlayMode 15/15, all-ten-species fruit audit, Android APK build (36.2 MB). Older "not run" notes below are historical.
- [x] **Ground colours:** fixed `Mathf.SmoothStep` misuse (GLSL-style edges) in `GroundGenerator`, so contact shade and turf variation now apply. The same misuse remains in `AppleSkinTexture` (4 places) and `ProceduralMesh` (fruit shape), deliberately unchanged because fixing it alters the approved fruit look.
- [x] **Meadow:** geometry budget raised to 14000 vertices / 4700 triangles; wildflowers moved out of the 5.1-unit clear zone around the tree.
- [x] **Fruit audit:** now covers close pinch zoom and simulates harvest order (a picked fruit stops blocking those behind it).
- [ ] Not yet checked: the new ground look by eye, and FPS / gameplay on a real Android phone.
- [x] **Broken asset removed:** `Assets/Resources/Panoramas/OrchardTest.png` (commit 1e666d6) was 93 bytes with no PNG signature — a corrupted upload. The Meadow preview again loads the valid `Meadow.png` (1774×887, 2:1). To use an orchard photo instead, re-add a real 2:1 image and change the `Resources.Load` path in `EnvironmentController.ApplyPanorama`.
- [x] Panorama import settings checked: compressed, max 2048, Android uses automatic (ASTC) format. No change needed.

## Unity screenshot feedback — camera floor and scenic clarity (2026-10-13)

- [x] **Code:** Orbit camera now clamps downward pitch against its distance and inspection focus; the camera cannot physically enter the meadow when zoomed out. The all-species Editor audit ignores any viewpoint that would be underground.
- [x] **Code:** Initial portrait framing is closer (up to 15 units, instead of 18), making the tree more prominent in narrow phone viewports while retaining manual zoom and full orbit.
- [x] **Code:** A subtle baked trunk-contact shade has been added to the existing terrain mesh. Grass uses 900 smaller blades rather than 300 sparse spikes, still in **one batched renderer**.
- [x] **Code:** Default canopy density is 19 leaves per twig cluster rather than 16, with slightly shorter and broader leaf cards; existing fruit IDs, geometry-based hitboxes and progress are unchanged.
- [x] **Tests authored:** Added camera floor/zoom constraints and updated grass-mesh vertex budgets and framing assertions. Editor scene revision is 7; local regenerated scene is required to take the new serialized tree-density default.
- [ ] **Not visually verified:** Run Unity Editor and Android to confirm the old empty-blue below-ground horizon is gone, grass reads as continuous rather than sharp spikes, the tree remains fully selectable at 9:16 and 9:20, and frame rates meet the device targets.
- [ ] These changes are an incremental prototype improvement, **not final Play Store art quality**. Final tree species silhouettes, bark/leaf shaders, lighting and background models need further art review against actual game screenshots.

## Correct fruit rest-pose restoration (2026-10-13)

- [x] Fixed a real rebloom bug: Unity's `Awake` fires when the Fruit component is attached, before the mesh object's final transform has been captured. `Apple.Initialize` now records the configured fruit transform so ResetHarvest and animated rebloom restore every fruit to its actual branch location, scale and rotation.
- [x] Added PlayMode regression coverage for first/last fruit position, size and orientation after a pick + reset.
- [ ] Run Unity PlayMode suite and ten-species orchard/rebloom acceptance on device; no Unity build or FPS test was run in this session.


## Backup freshness and fruit-ID save integrity (2026-10-13)

- [x] `OrchardSaveRepository` rejects saved picked-fruit lists containing duplicated, null, truncated or malformed `fruit_####` identifiers. The last valid primary is left untouched on an invalid write.
- [x] For corrupted primary saves, the loader compares the valid `.tmp` and `.bak` modification times, preferring the more recent recovery source. A stale interrupted temp file no longer takes precedence over a fresher known-good backup.
- [x] Added EditMode regressions for malformed/duplicate picked IDs, corrupt-primary fallback, stale-temp versus newer-backup and newer-temp versus stale-backup.
- [x] Corrected an older backup-recovery integration test that tried to save a structurally invalid second snapshot before expecting a valid backup to exist.
- [ ] Unity EditMode test runner and Android force-close/restart testing are required to confirm correctness on-device. Save version and existing `tree_001`–`tree_010` IDs were left unchanged.

## Android touch, low-memory and release verification safeguards (2026-10-13)

- [x] Two-finger pinch now hands off to a continued one-finger orbit without requiring both fingers to lift. The surviving finger is never interpreted as a fruit tap. Disabling the orbit component clears any active touch state.
- [x] Added EditMode touch-phase regression cases for the pinch-to-drag transition.
- [x] Published Google Docs link validation now requires a real HTTPS `docs.google.com/document/d/e/{id}/pub` path; incomplete, unpublished, nonstandard-port and extra-path links are rejected. Regression cases added.
- [x] Low-memory Android devices remain on Low graphics even when VRAM is unreported. Fixed an obsolete four-theme count assertion and added new hardware-profile test cases.
- [x] Unity's quick APK build restores the original AAB preference even when the build fails.
- [x] Local `tools/verify-unity.ps1` deletes stale test XML, requires all tests to pass without skips/inconclusive outcomes, and invokes the all-ten-tree fruit reachability audit.
- [ ] All changes remain **source-level only** until Unity 6000.6.5f1 and low-/mid-range Android device QA runs. Actual reachability, memory/FPS, UI comfort, and Play Console compliance have not been certified.

## Main-branch scene and music release safeguards (2026-10-13)

- [x] PRs #1–#3 were merged into `main` before this pass. All follow-up changes for this pass were committed directly to `main`.
- [x] Bumped generated-scene layout stamp to revision **6** so old scenes cannot silently omit the new Music controls. Editor validation now verifies the Music button Text reference.
- [x] Fixed optional music playback after SOUND OFF → scenery change → SOUND ON; the current licensed track resumes instead of remaining stopped.
- [x] Fixed the initial theme used for music when a global licensed ambience override is configured.
- [x] Settings shows **MUSIC: NOT AVAILABLE** with a disabled action when the current biome has no licensed track. Nothing is advertised as playable if no clip is supplied.
- [x] Synthetic audio lifecycle handles EditMode cleanup without calling play-mode-only object destruction.
- [x] Wrote PlayMode regression for muted scenery changes and EditMode test for missing/available music. Expanded the PlayMode scenery/audio cache check to all eight landscapes and reset test-specific PlayerPrefs.
- [x] Updated README, Setup, eight-theme acceptance and environment documentation.
- [ ] Unity 6000.6.5f1 compilation and test suites still need to be executed on an installed Unity editor. Audio clips, real Android thermal/FPS tests, public Privacy Policy and signed AAB remain outstanding.

## Portrait-reachability audit fidelity (2026-10-13, source only)

- [x] The editor's all-species raycast diagnostic now builds viewpoints from the same `OrbitPickingCamera.OrbitPosition` function used by gameplay.
- [x] The audit samples legal pitch/focus/zoom combinations around 360 degrees and only accepts direct fruit-collider hits when the fruit center lies within a 9:20, 47-degree portrait viewport.
- [x] Failure labels now include stable `fruit_####` IDs for targeted placement fixes.
- [x] Five EditMode regression tests authored for yaw geometry, vertical pitch, screen-edge rejection, narrow vs. wide phones, and degenerate camera states.
- [ ] Unity 6000.6.5f1 Test Runner and **Fruit Tree > Audit All Ten Tree Species** execution are still required. A diagnostic pass cannot guarantee that all fruit are intuitive to find and tap on real devices.

## Complete interrupted-save recovery (source update, 2026-10-12)

- [x] On startup, recover a structurally valid, more recently written `.tmp` snapshot even if the previous primary is still valid; this avoids losing the latest successful temporary write after a shutdown between write and replace.
- [x] Keep a valid primary when the temporary copy is older, invalid, or has the same modification time (safe fallback on coarse-timestamp file systems).
- [x] Added three deterministic EditMode regression tests for newer-valid, older-valid and newer-invalid temporary snapshots.
- [ ] Execute Unity EditMode tests and Android force-close/restart scenarios. This source fix is not a verified device release.

## Additional safety and accessibility fixes (2026-10-12)

- [x] Offline save repository now uses the same structural validation for both loading and writing. Malformed snapshots are rejected **before** touching a previous valid on-disk save.
- [x] `OrchardSaveRecoveryTests` expanded with a case verifying an invalid in-memory snapshot cannot overwrite a correct one (test authored, not executed).
- [x] `Reduced Motion` now applies consistently to fruit rebloom, the fruit-pick pulse, the optional hint marker, and sky/fog/landscape color transitions. Turning it on during active rebloom finishes that animation safely and makes fruit tappable immediately.
- [x] PlayMode tests authored for instant reduced-motion rebloom and toggling during a blossom animation; not yet run.
- [ ] Final Unity 6000.6.5f1 compilation, automated EditMode/PlayMode suite, ten-tree reachability and real Android device checks remain outstanding.


## Offline save-integrity recovery (2026-10-12)

- [x] Source: reject syntactically valid but incomplete local save files (empty tree list, null picked-ID collection, negative counters, duplicate saved tree IDs, or missing active-tree record).
- [x] Source: preserve existing `.bak` / `.tmp` recovery sequence; do not reset stored fruit IDs or the ten-tree progression rules.
- [x] Authored `OrchardSaveRecoveryTests` for backup recovery, valid interrupted writes and duplicate tree entry rejection.
- [ ] Execute Unity EditMode suite, corrupted-save Android tests, full fruit reachability audit and visual QA before publication.


## English-only and release-engineering hardening (2026-10-12)

- [x] First release explicitly **English-only** (`FruitTreeReleaseConfig.LanguageCode = "en"`), with scene validation rejecting Cyrillic UI labels.
- [x] First release explicitly **ad-free with no purchases**; `REMOVE ADS` panel entry hidden and Play Billing initialization disabled.
- [x] Editor-generated scene revision stamp added. Validation now explains how to refresh the outdated local scene with a backup, instead of pretending GitHub C# commits update the local scene automatically.
- [x] Guarded **Build Signed Android AAB** Unity editor command added (policy, ARM64, IL2CPP, API, up-to-date scene, all-ten-tree reachability audit, local keystore checks). **No AAB has been built.**
- [x] English-only and ad-free launch tests authored (not executed in Unity).
- [x] Full ten-species reachability audit added as a separate Editor menu command and mandatory signed-AAB gate; source-only, not yet run.
- [ ] User's real public Privacy Policy URL and release signing credentials; Unity compile, PlayMode/EditMode testing, authentic screenshots, real-device profiling and signed internal-test AAB remain pending.


## Tree silhouettes, touch accessibility and gentle scenery fades (2026-10-12)

- [x] Source: the ten existing `FruitSpeciesProfile` entries now define trunk height, upward branch lift, twig angle and crown-filler extent; pear is more upright and cherry/peach are more spreading.
- [x] Tree generator uses those parameters for its existing combined wood/leaf meshes. **No new renderers, leaves, fruit meshes or save identifiers** are required.
- [x] Source: the camera performs a short-radius SphereCast **only if the precise tap ray misses**, helping small fruit on phone screens. The margin is calculated from screen height/camera FOV and capped at 0.12 world units.
- [x] Source: sky/ground/fog/ambient light and sun colors transition over one second when changing biomes; existing cached decor mesh and audio crossfades remain.
- [x] Source: a tap-through, four-and-a-half-second optional gold pointer follows a remaining fruit only on explicit FIND FRUIT request. Tree switching and rebloom immediately hide it.
- [x] Source: EditMode tests for finger-radius bounds, differing ten-species silhouettes, easing and passive guide fades; PlayMode test for scenery transition while Settings/game is paused. **Not yet run in Unity.**
- [ ] Final Unity/Android checks: readability of the pointer, portrait tapping precision, color fades from the paused Settings menu, visual silhouette uniqueness, 100% fruit reachability and FPS.


## Main-menu and harvest UI comfort pass (2026-10-12)

- [x] Source: the home screen keeps the tree visible behind a lighter veil, with a single rounded hero panel, warmer primary Continue button and quieter typography.
- [x] Source: the home screen displays the active tree number and picked/total fruit from the saved orchard progression, without modifying progress.
- [x] Source: a narrow, non-interactive harvest progress strip responds to `TreeGenerator.HarvestChanged` and initializes correctly from saved fruit count.
- [x] Source: three pooled, non-blocking tap glints fade away over 0.42 seconds after a genuine fruit pick. No new GameObjects or extra shaders are created per pick; updates run only while the effect is visible.
- [x] Source: rounded dialog surfaces now make Pause, Settings, Tree Collection, How To Play and Privacy screens stylistically consistent while showing some of the world behind them.
- [x] Authored EditMode tests for progress fractions, zero/half/full state and monotonic pulse fade; updated scene validator with required references and touch-through conditions.
- [ ] **Unverified in Unity Editor:** actual screens, font scaling, 9:16 and 9:20 layouts, overlays, device touch and FPS; scheduled for the final acceptance phase.


## Device graphics budget (2026-10-12)

- [x] Source: single-start Android device class for Low/Balanced/High graphics quality, frame-rate caps, shadow distance/type and MSAA.
- [x] Fallback to balanced tier on unknown device RAM/VRAM readings; no effect on game logic or saves.
- [x] Added edit-mode tier-decision tests and verified component wiring through scene validator (tests authored but not run).
- [ ] On-device real FPS, CPU/GPU timings, temperature, memory and image-quality acceptance remains mandatory.


## Ambient environment depth and cache (2026-10-12)

- [x] Source: layered distant hills/mountains, park lanterns and subtle city-window details, merged into the existing scenery renderer.
- [x] Source: lazy cache of up to four small biome meshes, reused on every later theme switch.
- [x] Source: four distinct low-volume synthesized atmosphere loops (wind/birds/city hum) with a gentle 1.5-second crossfade; all cached and working offline.
- [x] Source: themed audio wired into the generated scene, source-level PlayMode regression test for sound and mesh reuse, and scene-reference validator updated.
- [ ] Run Unity EditMode and PlayMode tests and assess real Android FPS, battery, skyline visuals and sound comfort.

See [ENVIRONMENT_SYSTEM.md](ENVIRONMENT_SYSTEM.md).


## Ten-tree content milestone — source code (2026-10-12)

- [x] Catalog contains **10** stable tree IDs and fruit counts: Apple 120, Pear 140, Cherry 220, Peach 130, Orange 160, Apricot 180, Plum 160, Lemon 140, Mandarin 200, Pomegranate 110.
- [x] Five new procedural low-poly fruit meshes, distinct leaf/crown/wood profiles and shared 64×64 RGB24 swatches.
- [x] Source refactor moves branch/foliage/fruit dimensions and shades into `FruitSpeciesProfile` so adding species does not require expanding long `TreeGenerator` condition chains.
- [x] Existing `tree_001`–`tree_005` IDs and fruit counts preserved. Strict full-clear progression and schema-v1 saved state continue to apply.
- [x] Source tests authored for ten stable per-fruit ID sets, all ten level unlock gates, five-tree-save expansion, geometry and texture budgets.
- [ ] Tests need executing with Unity Test Runner. All ten trees must pass 100%-reachability and visual review on real phones; source-level content is **not** Google Play release acceptance.

See [TEN_TREE_ACCEPTANCE.md](TEN_TREE_ACCEPTANCE.md).


## Five-tree collection expansion (2026-10-12)

- [x] Source: Peach 130 (`tree_004`) and Orange 160 (`tree_005`) following existing Apple 120, Pear 140, Cherry 220.
- [x] Source: independently shaped peach (subtle seam) and citrus (round slight ribbing) mesh, species-specific bark/canopy/leaf color and 64×64 skin swatches.
- [x] Existing IDs, counts, earlier clear history, local save schema v1 and strict 100%-before-next unlock preserved.
- [x] EditMode tests authored for all five stable fruit-ID sets, mesh budgets, sequential unlock, replay and older three-tree-save expansion.
- [ ] Unity compile, actual fruit visibility/100%-reachability, PlayMode checks and real Android performance remain unverified.

See [FIVE_TREE_RELEASE_NOTES.md](FIVE_TREE_RELEASE_NOTES.md).

## Gentle rebloom and distinct tree shape (2026-10-12)

- [x] Source: cleared trees can rebloom through a **single shared coroutine**, with pale flower petals and staggered growth of all existing fruit instances.
- [x] Source: each blossom group uses **one merged static 3D mesh**, not 120–220 particle systems, with mesh/material reused on subsequent rounds.
- [x] Source: growing fruits keep colliders disabled; direct Pick calls also reject them until fully grown.
- [x] Source: save before visual regrowth, keep stable fruit IDs, hide old blossoms/cancel animation during a tree change, and close the collection menu on rebloom.
- [x] Source: Orchard scene no longer makes a redundant 30-fruit default tree before loading the saved 120/140/220-fruit species.
- [x] Source: pear/apple/cherry have distinct leaf profiles, canopy placement and bark tones; smaller-fruit stems now correctly connect in world space.
- [x] PlayMode/EditMode tests authored for rebloom timing, interruption, collision gates, world-space stems and leaf mesh budgets. **Tests have not been executed in Unity.**
- [ ] Visually approve blossom and bark/foliage treatment and measure initial-scene/Android frame-time improvements.


## Fruit / landscape / completion polish (2026-10-12)

- [x] Source: natural apple shoulder/lobe silhouette, softer 128×128 apple-skin freckles, real round cherry geometry, shared 64×64 pear/cherry skins and three color variants per species.
- [x] Source: smaller Apple/Pear/Cherry fruit with closer twig attachment, preserved stable picked-fruit IDs.
- [x] Source: softer short curved grass and subtle terrain tinting within existing mesh budgets.
- [x] Source: gentle nonblocking complete-harvest fade only after last real pick; no restore celebration.
- [x] Source: optional instancing for shared Standard fruit/stem materials, guarded by device support.
- [x] Added regression tests for fruit mesh, grass size and completion fade (authored, not run in Unity).
- [ ] Final Unity screenshots, visually approved apple/pear/cherry meshes, performance profiling and on-device test.

Details: [VISUAL_POLISH.md](VISUAL_POLISH.md).


## Lightweight living environments (2026-10-12)

- [x] Source: Meadow, Park, City Park, Mountains 3D themed scenery in one merged decor mesh per environment.
- [x] Source: dynamic sky/sun/fog and ground tint presets for each environment; manual Settings cycling with persistent user preference and AUTO per-tree default.
- [x] EditMode tests for geometry budgets, center clearance and deterministic theme names/defaults (authored, NOT run in Unity).
- [ ] Unity compile, actual screenshots, scene switching, device frame-time profiling and art polish.
- [ ] Additional biomes (lake, autumn, evening) after the four launch themes are approved.

See [ENVIRONMENT_SYSTEM.md](ENVIRONMENT_SYSTEM.md).


## Front-end and Google Play (2026-10-12)

- [x] Source: main menu with Continue / My Trees / Settings / How to Play.
- [x] Quiet-audio, mute and reduced-leaf-motion preferences stored locally (source committed; Editor/device QA pending).
- [x] Optional HUD-free Zen Mode with persistent in-view Exit Zen control; no score or timers added (code committed, Unity acceptance pending).
- [x] Source: Pause → Main Menu and Settings, screen-aware Android Back behaviour.
- [x] Game camera framed immediately on home screen before player input is disabled; pending Unity visual QA.
- [x] Source: in-app privacy summary, safe published-Google-Docs URL configuration and disable-on-missing-link logic.
- [x] Draft Google Docs Privacy Policy, Play listing text and release-readiness checklist.
- [x] EditMode tests for navigation and Privacy URL validation (not yet executed).
- [ ] User Unity 6000.6.5f1 compilation and portrait visual tests of new screens, Zen Mode, hint, settings and menu switching — deferred to final acceptance as requested.
- [x] Privacy policy published as a Google Doc (2026-11-26), contacts filled, AdMob/Play/Unity disclosures checked against Google docs, public URL in FruitTreePrivacyConfig.
- [ ] Actual signed Android release AAB, real device tests, store images and end-to-end ten-tree acceptance. Language is English only.


## Approved future direction (2026-10-11)

- [x] GDD: clear every fruit on one tree before unlocking the next species; replay previously cleared trees via rebloom.
- [x] Target architecture and staged migration document for multi-tree progression.
- [x] Non-breaking core: tree definitions, 100%-clear/unlock rules, rebloom, in-memory save DTO and progression EditMode tests (written, not run in Unity).
- [ ] Disk persistence, stable prefab fruit IDs and connection to Unity gameplay — not implemented.
- [x] Three-tree playable controller, local per-fruit save repository, unlock on 100%, rebloom and tree selection integrated into generated scene (code committed; NOT YET Unity-tested).
- [x] Voluntary last-ten-fruit camera guide and collection-switch pause closure (source committed; pending Unity verification).
- [ ] Verify Unity compilation, actual 120/140/220 harvest, unlock/restore and device performance.
- [x] First vertical slice species Apple, Pear, Cherry in procedural prototype form (not yet polished or play-tested).
- [ ] Expand to ten individually authored fruit-tree species after the vertical slice passes.

See [GAME_DESIGN.md](GAME_DESIGN.md), [ARCHITECTURE.md](ARCHITECTURE.md), [IMPLEMENTATION_ROADMAP.md](IMPLEMENTATION_ROADMAP.md).


## Agreed scope
- Android only, portrait.
- One fruit tree in the center; no orchard walking.
- Full 3D: 360-degree orbit around tree, zoom into branches.
- Tap to collect red apples. Relaxing and atmospheric, no timer.
- Semi-realistic appearance, low UI density, no network dependence.

## Committed code
- [x] Project editor-version metadata updated to Unity 6000.6.5f1; user confirms Editor Game view renders; Console warnings awaiting recheck
- [x] Unity project and Android configuration
- [x] Deterministic batched tree generator (wood, leaf canopy, mesh apples)
- [x] Bark texture generator, asymmetric trunk / twigs, leaf-tip wind shader
- [x] Eliminate duplicate reverse leaf faces; material-controlled front/back culling
- [x] Touch orbit, pinch zoom, two-finger focus-height pan, aspect-ratio-based automatic framing
- [x] Apple interaction, animation, counter, allocation-free round reset (meshes and materials retained)
- [x] Softer procedural wind/birds and fruit pluck, optional replacement audio clips, persisted sound toggle
- [x] Auto-generated scene with meadow / sky and safe area
- [x] Minimal pause overlay, Android back button, restart and sound controls
- [x] Automatically pause when the Android app moves to the background
- [x] Continuous curved trunk/major-branch geometry and geometry unit test (not yet executed)
- [x] Screenshot-based foliage/meadow/fruit and rounded HUD visual iteration (reviewed in Unity screenshots)
- [x] Increased gameplay instructions and pause-menu button text sizes for portrait readability (awaiting Unity verification; camera controls left unchanged)
- [x] Scene refresh command with local backup before rebuilding UI
- [x] Safe Unity Resources folder creation through AssetDatabase
- [x] Editor scene validation command to check camera, menu, audio, shaders and Android build settings (not yet executed)
- [x] 360-degree fruit reachability sampling audit (reports warnings; not yet executed)
- [x] First-import shader import ordering hardened; asset-database scene checks
- [x] Android build fails early on unsupported platform and invalid scene; output anchored at project root
- [x] Backendless Remove Ads non-consumable IAP v5 integration (source committed; not executed in Unity)
- [x] Adult-access hold gate and pause-menu purchase/restore UI (disabled without ads SDK)
- [x] Fail-closed Families ad provider interface, store entitlement and guard unit tests (not executed)
- [x] Android build menu command
- [x] Development-only FPS and frame-time logging via Debug.isDebugBuild (not yet measured)
- [x] Edit-mode geometry tests (not yet executed)
- [x] Play-mode tests for idempotent picking, stable round reset and interrupted animation (not yet executed)
- [x] Apple-skin texture, trunk occlusion and shadow draw-call reductions
- [x] Stem-to-twig attachment for every fruit (Unity test authored; not yet executed)
- [x] Explicit touch-position UI hit testing
- [x] Local Windows Unity test runner / optional APK script (not yet executed)
- [x] Static block-delimiter check across 15 C# scripts (passed; not a compiler run)
- [x] Prevent non-finite apple vertices at the top pole; regression test authored (not executed)

- [x] Source changes for Unity 6000.6.5f1 warnings CS1998, UAC0009 and CS0618 (awaiting user Editor verification)

## NOT VERIFIED OR COMPLETE
- [ ] Warning-free Unity 6000.6.5f1 compilation, scene validation and EditMode/PlayMode test run
- [ ] Real Android device build and play test
- [ ] Real recorded nature audio and tuned sounds
- [ ] Review real-time tree shape, leaf shading, apple appearance and fruit placement using Unity screenshots; improve after review
- [ ] Frame-time, battery, heating profiling on low-end phones
- [ ] Google Play Console non-consumable product `remove_ads` and license test accounts
- [ ] Connect a Google Play Families self-certified ad SDK with correct child-directed settings
- [ ] Test purchases, pending/deferred orders, refunds and restore on Play internal-testing build
- [ ] Android signing, Google Play store release assets, privacy/data-safety declarations and age-rating review

No APK is committed to git (`Builds/` and `*.apk` are ignored). A local development APK was built on 2026-10-13, before the later fruit/leaf/panorama commits, so it is outdated. Do not describe the game as production-ready without Unity builds and hardware testing.

## Testing handoff
See [SETUP.md](SETUP.md). The user's intended first manual check is near the end of development, but testing is indispensable before release.
