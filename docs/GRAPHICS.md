# Graphics: twelve techniques, each with a switch

Every technique below is in the shipped game, on desktop, web and phone, from Medium quality up. On Low the reflection of the island, the light shafts and screen-space occlusion are left out to keep old machines quick. Settings, "Graphics lab", turns each one off and on while you play. The pictures come straight from the game: one frozen moment, one camera, only the switch differs. Nothing was retouched.

The switches are in `Scripts/Lab.cs` (`Lab.Set(int, bool)`, or `-lab N off` on the command line, counted from 0). It hands three vectors to every shader (`_LabA`, `_LabB`, `_LabC`). Shared light and air live in `Shaders/Nls.hlsl`. All paths are under `unity/Assets/`. To take the pictures again: `tools/graphics.sh`.

## 01 Procedural noise

A tileable four-channel noise picture, made by our own program, read at several sizes at once. It decides where one rock ends and the next begins, stains and bleaches every surface, breaks up foam, shapes the clouds and drifts the haze.

- **Where it lives:** `Noise()` and `NoiseLod()` in `Shaders/Nls.hlsl`; used by `Land.shader` (`frag`: n0, n1, n2), `Sea.shader`, `Thing.shader`
- **Where to look:** The ground: with it, patches of old and new rock, sand and green run into each other in ragged edges. Without it every border is a smooth line and every slope one flat colour.

| On | Off |
| --- | --- |
| ![Procedural noise on](graphics/01-noise-on.jpg) | ![Procedural noise off](graphics/01-noise-off.jpg) |

## 02 Normal mapping

Ropes, cracks and gravel that are not in the mesh. On the ground each skin of rock is read twice, once close and once four times as large. The waves of the sea are three sheets of ripples sliding over each other.

- **Where it lives:** `Bump()` and `TriBump()` in `Nls.hlsl`; `Land.shader` (`Look`, tn), `Sea.shader` (n1, n2, n3)
- **Where to look:** The rock and the water in front: without it the lava field is a smooth cushion and the sea is a sheet of plastic.

| On | Off |
| --- | --- |
| ![Normal mapping on](graphics/02-normals-on.jpg) | ![Normal mapping off](graphics/02-normals-off.jpg) |

## 03 Roughness map

Every rock and plant picture carries roughness in its alpha channel; wetness, glass and ash change it on the spot. The switch puts one middle value everywhere.

- **Where it lives:** `Surface()` in `Nls.hlsl` (GGX highlight and sky reflection); `Land.shader` (rough, damp, glass)
- **Where to look:** The fresh rock and the wet edge of the shore: with it they glint while the ash and soil beside them stay dull.

| On | Off |
| --- | --- |
| ![Roughness map on](graphics/03-roughness-on.jpg) | ![Roughness map off](graphics/03-roughness-off.jpg) |

## 04 Ambient occlusion

Three kinds together: baked into the models, painted in the rock pictures, and worked out from the depth of the picture itself (screen space, Medium and up). Hollows in the height field are darkened as well.

- **Where it lives:** `Ssao()` and ao in `Surface()`, `Nls.hlsl`; `Editor/Setup.cs` (`Pipeline`, ScreenSpaceAmbientOcclusion); `tools/bake`
- **Where to look:** Under trees and huts and in the cracks: without it things float on the ground.

| On | Off |
| --- | --- |
| ![Ambient occlusion on](graphics/04-occlusion-on.jpg) | ![Ambient occlusion off](graphics/04-occlusion-off.jpg) |

## 05 Soft directional shadows

One sun (or moon), up to four cascades that follow the zoom, nine filtered looks at the shadow map on a disc. The switch leaves one hard look on a coarse grid.

- **Where it lives:** `Shadow()` in `Nls.hlsl`; `Scripts/Tiers.cs` (`Fit`); `Scripts/Sky.cs` (`Shade`)
- **Where to look:** The edges of the shadows of palms and huts on the ground.

| On | Off |
| --- | --- |
| ![Soft directional shadows on](graphics/05-shadows-on.jpg) | ![Soft directional shadows off](graphics/05-shadows-off.jpg) |

## 06 Subsurface scattering

Light that comes through things: leaves and wings glow when the sun stands behind them, skin and wax are lit softly past the edge, wave crests turn green.

- **Where it lives:** `Surface()` in `Nls.hlsl` (trans: wrap and back); `Thing.shader` (sss per material); `Sea.shader` (crest)
- **Where to look:** Leaves against the low sun.

| On | Off |
| --- | --- |
| ![Subsurface scattering on](graphics/06-scattering-on.jpg) | ![Subsurface scattering off](graphics/06-scattering-off.jpg) |

## 07 Planar reflection

A second camera under the water draws the island upside down, cut off exactly at the surface. The waves then bend that picture. Without it the water still mirrors the sky, but not the island.

- **Where it lives:** `Scripts/Sea.cs` (`Reflect`), `Sea.shader` (_Mirror)
- **Where to look:** The water in front of the island.

| On | Off |
| --- | --- |
| ![Planar reflection on](graphics/07-reflection-on.jpg) | ![Planar reflection off](graphics/07-reflection-off.jpg) |

## 08 Water caustics

Sunlight knitted into threads by the waves: two layers of a caustic picture, split slightly into colours, laid on the bottom along the direction of the sun and fading with depth. Just above the tide line they shimmer on wet rock.

- **Where it lives:** `Caustic()` in `Nls.hlsl`, called by `Land.shader` and `Thing.shader`
- **Where to look:** The shallow seabed near the shore.

| On | Off |
| --- | --- |
| ![Water caustics on](graphics/08-caustics-on.jpg) | ![Water caustics off](graphics/08-caustics-off.jpg) |

## 09 Fresnel rim light

A thin edge of sky and sun light where a surface turns away from you. It lifts trees, people and ridges off what is behind them.

- **Where it lives:** `Surface()` in `Nls.hlsl` (last lines, `_LabC.x`), a second soft edge in `Thing.shader`
- **Where to look:** The outlines of trees, huts and ridges.

| On | Off |
| --- | --- |
| ![Fresnel rim light on](graphics/09-rim-on.jpg) | ![Fresnel rim light off](graphics/09-rim-off.jpg) |

## 10 Volumetric fog

Haze that is thicker near the water and takes the colour of the sky behind it, plus a walk of 20 steps through the shadow map in every pixel, so light shafts show where the island blocks the sun.

- **Where it lives:** `Haze()` in `Nls.hlsl`; `Shaders/Fog.shader` and `Scripts/Air.cs` (`Walk`)
- **Where to look:** The far water and the far side of the island; without it the distance is as sharp as the front.

| On | Off |
| --- | --- |
| ![Volumetric fog on](graphics/10-fog-on.jpg) | ![Volumetric fog off](graphics/10-fog-off.jpg) |

## 11 Emissive bloom

Only what is brighter than sunlit foam glows past its edges: lava, lanterns, the sun and its path on the water. The threshold follows the exposure, so there is never a grey haze over the picture.

- **Where it lives:** `Scripts/Air.cs` (`Frame`: bloom.threshold), `Ember()` in `Shaders/Lava.hlsl`
- **Where to look:** The vent and the running lava.

| On | Off |
| --- | --- |
| ![Emissive bloom on](graphics/11-bloom-on.jpg) | ![Emissive bloom off](graphics/11-bloom-off.jpg) |

## 12 ACES filmic tone mapping

The picture is worked out in high dynamic range and brought to the screen with the film curve of the Academy, with an exposure for every hour of every act. The switch shows the raw numbers, cut off at white.

- **Where it lives:** `Scripts/Air.cs` (`Frame`: tone.mode), exposure `Ev` in `Scripts/Sky.cs`
- **Where to look:** Lava, sun and bright foam: with it they roll off into colour, without it they burn out to flat yellow and white.

| On | Off |
| --- | --- |
| ![ACES filmic tone mapping on](graphics/12-aces-on.jpg) | ![ACES filmic tone mapping off](graphics/12-aces-off.jpg) |

