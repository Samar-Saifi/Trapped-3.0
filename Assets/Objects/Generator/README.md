# GameCrew importer

Editor scripts that import GameCrew's models and textures into a Unity project that uses URP (Unity 6).

- Put this folder anywhere under Assets/ (it is Editor-only: its own assembly, GameCrew.Importer).
- Models: put each model's files from list_assets in ArtSource/models/<name>/ at the project's root (beside Assets/),
  then choose Game > Import Studio Models. Each becomes Assets/Game/Models/<name>/<name>.prefab, with URP Lit
  materials from its texture maps, LODs for a prop, and for a rigged model an Animator with a state per clip.
  CCGD.Editor.GameModels.Place(name, parent, position, yaw, height, collider) places one from an editor script.
- Textures: put them in Assets/Game/Textures/. They import tiled (Repeat wrap, trilinear, 8x anisotropic).
- Sounds: put them anywhere under Assets/; they are game-ready WAVs (trimmed, levelled, loops seamless).
