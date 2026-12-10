# Hunter Assassin

A 3D stealth-action prototype built with Unity. Move through a guarded arena, eliminate unaware guards, collect data cores, and reach the extraction zone.

## Requirements

- **Unity Version:** Unity **6000.6.12f1**
- Open the project with Unity Hub, then load `Assets/Scenes/HunterAssassin_Main.unity`.

## Controls

| Input | Action |
| :--- | :--- |
| **Left-Click / Tap** (walkable area) | Move to that location |
| **WASD / Arrow Keys** | Move |
| **Space** | Attempt a stealth takedown |

> **Note:** A takedown works only when you are close to a **patrolling** guard and approach from behind or the flank with a clear path. It will not work on a suspicious or alerted guard.

## Gameplay

- Avoid guards' vision cones and use cover.
- Guards patrol, investigate, and chase when they detect you.
- If a guard becomes alerted, evade it and break line of sight—there is no counterattack mechanic.
- Eliminate all guards to unlock the extraction zone.
- Collect the data cores dropped by defeated guards for score.
- Reach the unlocked extraction zone to complete the mission.

## Build the Scene

The repository includes the generated scene and its assets. To regenerate them in the Unity Editor, use:

**IdeaLab → Build Hunter Assassin Scene**

The builder outputs the dedicated Hunter Assassin scene and project assets while keeping the existing tutorial scene separate.

## Project Layout

- `Assets/Scenes/HunterAssassin_Main.unity` — Playable prototype scene
- `Assets/Scripts/` — Player, guard AI, game flow, pickups, and camera scripts
- `Assets/Prefabs/HunterAssassin/` — Generated gameplay prefabs
- `Assets/Materials/HunterAssassin/` — Generated materials
- `Assets/Navigation/HunterAssassin/` — Baked navigation data
- `Assets/Editor/HunterAssassinBuilder.cs` — Scene builder and validation tools

## Status

This is a playable prototype. Gameplay feel and balance may change as the project develops.
