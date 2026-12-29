# Fonts

Both families are under the SIL Open Font License 1.1. The licence texts ship next to the fonts in `unity/Assets/Fonts`. Source: the Google Fonts repository (`ofl/sansitaswashed`, `ofl/atkinsonhyperlegiblenext`).

| File | Made from | Used for |
| --- | --- | --- |
| `Display.ttf` | Sansita Swashed, weight 900. Copyright 2020 The Sansita Swashed Project Authors | The name of the game, headings, the offerings counter |
| `Text.ttf` | Atkinson Hyperlegible Next, weight 500. Copyright 2020-2024 The Atkinson Hyperlegible Next Project Authors | Everything you read |
| `TextBold.ttf` | Atkinson Hyperlegible Next, weight 700 | Buttons, names, numbers |

Changes: a fixed weight was cut from each variable font, the character set was reduced to Latin, and the figures of equal width (`tnum`) were made the normal ones, because the text engine does not switch OpenType features on and a counter must not wobble. The changed fonts carry other names (NLS Display, NLS Text, NLS Text Bold). Neither family has a reserved font name.
