# Yashneil's Survival tasks only

These rules apply exclusively to Yashneil's Survival work. Use Unity MCP for
Editor operations and filesystem reads for source analysis. Stop on conflicts.

Work only in Assets/Scenes/Yash.unity and feature folders under
Assets/<category>/Survival/ (Scripts, Prefabs, Materials, Objects, Models,
Audio, Textures). Reuse existing folders and create only required folders.
Preserve existing paths. Assets/Objects/Generator/ and its imports are read-only.

Protect all other scenes, scripts, prefabs and assets, including Player and
__Core prefabs and instances. Never edit Assets/Scripts/{Core,Movement,Camera,
Interaction,UI,Database}/, ProjectSettings/, Packages/, Assets/Settings/,
shared materials, fonts, TMP, input, URP, rendering or project configuration.
No indirect edits through overrides, reflection, patches, editor scripts or tools.

Team lead exception for Phase B.1 only: Assets/Scripts/Core/PlayerInputHandler.cs
may expose a reversible public camera-look gate and apply it to the Look vector.
Keep LookEnabled's interaction eligibility, cursor handling, shared bindings,
movement and all other core behavior intact. Restore the prior look setting at
session end. This exception grants no other core or shared-system permissions.

Use public APIs, IInteractable, events and independent Survival components.
Preserve shared behavior. Report limitations when safe integration is unavailable.
Check Git, scene and protected state before each approved unit. Verify compilation,
Console and runtime behavior in Yash, exit Play Mode and review the diff.
Preserve existing changes. Do not stage, commit, push, stash or reset automatically.
Report results and wait for approval before the next unit.
