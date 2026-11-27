# Graduation Project

Unity graduation project with an illustrated factory blockout and a point-and-click prototype.

## Requirements

- Unity `6000.3.8f1` (the version recorded in `ProjectSettings/ProjectVersion.txt`)
- Git

Open the repository root in Unity Hub. On first open, Unity resolves the packages in `Packages/manifest.json` and creates the local `Library/` cache.

## Scenes

- `Assets/Scenes/FactoryIllustratedBlockout.unity` — illustrated 2.5D factory prototype with the playable goat, point-and-click movement, and factory interactions; this is the current build scene.
- `Assets/Scenes/WorkshopQuestRoom.unity` — connected workshop quest room prototype.
- `Assets/Scenes/SampleScene.unity` — original Unity sample scene.

The Build Settings scene list currently contains `FactoryIllustratedBlockout`. Open either prototype scene directly in Unity to work on it. Add other scenes to **File > Build Profiles** if you want them included in a player build.

## Controls

- Left-click a walkable floor to move.
- Left-click a marked object to approach and inspect it.
- Right-click to cancel the current command.

## Blockout generators

In Unity, use **Tools > Crew > Generate Factory Blockout** or **Tools > Crew > Generate Illustrated Factory Blockout**. The illustrated generator also installs the playable character and factory quest objects. Generators save scenes under `Assets/Scenes/`, keep baked NavMesh data in `Assets/Blockout/NavMeshes/`, and write preview images to `Builds/BlockoutPreviews/` (ignored by Git). Running a generator replaces its generated scene.

## Team workflow

1. Update your local `main` branch before starting a task.
2. Create a branch for the change, for example `feature/interactions`, `fix/movement`, or `art/factory-props`.
3. Keep commits focused and include the matching `.meta` file whenever you add, move, or remove an asset.
4. Push the branch and open a Pull Request into `main` so the other person can review it.

The project is already configured to serialize Unity scenes as text and to keep visible `.meta` files. Keep those settings enabled. On Windows, run `.\scripts\Configure-UnityYamlMerge.ps1` once after cloning to set up Unity's scene and prefab merge tool for this checkout. On macOS or Linux, configure UnityYAMLMerge using the [Smart Merge guide](https://docs.unity3d.com/6000.3/Documentation/Manual/SmartMerge.html). Coordinate edits to the same scene or prefab; Unity scene files can still conflict when both people change the same objects.

Do not commit Unity's generated `Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`, or local build output. Git ignores these folders.
