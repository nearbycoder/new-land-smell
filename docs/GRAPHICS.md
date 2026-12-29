# Graphics: twelve techniques, each with a switch

Every technique below runs in the shipped game, on desktop, web and phone. Settings, "Graphics lab", turns each one off and on while you play. The pictures are taken from the game itself: one frozen moment, one camera, only the switch differs. No picture was retouched.

The switches are in `Scripts/Lab.cs` (`Lab.Set(int, bool)`), which hands three vectors to every shader (`_LabA`, `_LabB`, `_LabC`). Shared light and air live in `Shaders/Nls.hlsl`. To take the pictures again: `tools/graphics.sh`.

| # | Technique | On | Off |
| --- | --- | --- | --- |
| 01 | Procedural noise | ![](graphics/01-noise-on.jpg) | ![](graphics/01-noise-off.jpg) |
| 02 | Normal mapping | ![](graphics/02-normals-on.jpg) | ![](graphics/02-normals-off.jpg) |
| 03 | Roughness map | ![](graphics/03-roughness-on.jpg) | ![](graphics/03-roughness-off.jpg) |
| 04 | Ambient occlusion | ![](graphics/04-occlusion-on.jpg) | ![](graphics/04-occlusion-off.jpg) |
| 05 | Soft directional shadows | ![](graphics/05-shadows-on.jpg) | ![](graphics/05-shadows-off.jpg) |
| 06 | Subsurface scattering | ![](graphics/06-scattering-on.jpg) | ![](graphics/06-scattering-off.jpg) |
| 07 | Planar reflection | ![](graphics/07-reflection-on.jpg) | ![](graphics/07-reflection-off.jpg) |
| 08 | Water caustics | ![](graphics/08-caustics-on.jpg) | ![](graphics/08-caustics-off.jpg) |
| 09 | Fresnel rim light | ![](graphics/09-rim-on.jpg) | ![](graphics/09-rim-off.jpg) |
| 10 | Volumetric fog | ![](graphics/10-fog-on.jpg) | ![](graphics/10-fog-off.jpg) |
| 11 | Emissive bloom | ![](graphics/11-bloom-on.jpg) | ![](graphics/11-bloom-off.jpg) |
| 12 | ACES filmic tone mapping | ![](graphics/12-aces-on.jpg) | ![](graphics/12-aces-off.jpg) |
