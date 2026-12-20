# Nebula_Ascent

**A 2D Space Jetpack Arcade Game**

Nebula Ascent is a 2D space-themed arcade game developed in Unity 6.5. Players pilot a jetpack-equipped character through hazardous environments, collect coins, upgrade equipment, and progress through increasingly challenging space zones.

## Game Overview

- **Genre:** 2D Arcade / Action
- **Engine:** Unity 6.5
- **Platform:** Windows
- **Programming Language:** C#
- **Physics:** Unity Rigidbody2D

## Features

- Rigidbody2D-based jetpack flight and movement.
- Ten planned playable space zones.
- Four obstacle/enemy types: asteroids, space mines, sentry turrets, and patrol drones.
- Enemy behaviour using state-based logic.
- Three player animation states: Idle, Thrust, and Fall.
- Upgrade system using ScriptableObjects.
- Coins, shop, and unlockable jetpacks.
- Persistent progression and settings using PlayerPrefs.
- Audio system with background music, sound effects, and volume controls.
- Online leaderboard functionality with an offline fallback.
- Object pooling and performance monitoring.

## Controls

| Input | Action |
|---|---|
| Space | Jetpack thrust |
| A / D | Move left / right |
| Arrow keys | Move left / right |
| Escape | Pause / Resume |
| Mouse | Navigate menus and UI |

## Upgrade System

The game includes four upgrade categories:

1. **Fuel Tank** – Increases available fuel.
2. **Thruster Nozzle** – Improves thrust power.
3. **Coin Magnet** – Increases coin collection radius.
4. **Hull Plating** – Improves player durability.

## Development

This project was developed as a semester project for the Computer Game Development course.

The project uses Unity's 2D physics, Animator, ScriptableObjects, UI systems, audio tools, and local persistence.

## Requirements

- Unity Editor 6000.5.0f1
- Unity 2D support
- Windows for the standalone build

## Running the Project

1. Clone or download this repository.
2. Open Unity Hub.
3. Select **Add project from disk**.
4. Select the cloned `Nebula-Ascent` folder.
5. Open the project using Unity 6000.5.0f1.
6. Open the main menu scene and run the game.

## Audio Credits

The project's original procedural audio assets were generated for Nebula Ascent. See `Assets/Audio/AUDIO_CREDITS.md` for audio documentation.

## Testing

The development test report records 53 successful PlayMode tests. Manual gameplay, audio listening, and testing on a second machine should be completed separately before final submission.

## Online Feature

The leaderboard uses a REST-based test service. It is a demonstration implementation and is not intended as a production-secure backend.

## AI Usage Disclosure

AI-assisted tools were used during development for coding assistance, debugging, and documentation. The final submission should include an accurate record of the tools used and the work they assisted with.

## Project Status

This repository contains the Unity project source files. The final Windows build, gameplay trailer, technical report, and other submission materials are provided separately.
