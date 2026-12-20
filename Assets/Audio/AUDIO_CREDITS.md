# Nebula Ascent — Audio Credits and Licences

All audio in this project is **original, self-generated work**. No third-party music,
sound effects, sample packs, or assets from Jetpack Joyride (or any other commercial game) are used.
Nothing was downloaded, so there are no third-party licence terms to comply with.

## How the audio was made

Every clip was synthesised procedurally in C# inside this repository by
`Assets/_Project/Editor/AudioAssetGenerator.cs` (square / triangle / sine / saw oscillators, filtered noise,
simple envelopes, a soft-clip limiter). The generator is part of the project source, so the assets can be
reproduced or edited at any time with:

`Space Adventure > Audio > Regenerate All Audio (Synth + Mixer + Library)`

The same generator also creates the AudioMixer (`Assets/Audio/Resources/AudioMixer.mixer`) and the
`AudioLibrary` asset (`Assets/Audio/Resources/AudioLibrary.asset`).

## Licence

The synthesised clips, the generator code and the project are original work created for this
semester project. You may use, modify and redistribute them with the project. No attribution to any
third party is required because no third-party material is included.

## Asset list (all 44.1 kHz, 16-bit mono WAV, original synth)

### Music (`Assets/Audio/Music/`)

| File | Length | Use | Loops |
| --- | --- | --- | --- |
| `music_menu.wav` | 20.00 s | Main menu / level select / hangar | Yes |
| `music_gameplay.wav` | 15.00 s | Gameplay run | Yes |
| `music_shop.wav` | 19.20 s | Shop / hangar panel | Yes |
| `music_victory.wav` | 8.00 s | Level-complete screen | No (sting) |
| `music_defeat.wav` | 10.97 s | Level-failure / game-over screen | No (sting) |

### Player SFX (`Assets/Audio/SFX/Player/`)

| File | Length | Event |
| --- | --- | --- |
| `sfx_player_ignition.wav` | 0.36 s | Thrust starts |
| `sfx_player_thrust_loop.wav` | 1.00 s | Continuous jetpack thrust (seamless loop) |
| `sfx_player_shutdown.wav` | 0.32 s | Thrust stops |
| `sfx_player_launch.wav` | 0.62 s | Run starts |
| `sfx_player_landing.wav` | 0.26 s | Touchdown on a pad / platform |
| `sfx_player_refuel.wav` | 0.52 s | Refuel on landing (fuel top-up event) |
| `sfx_player_damage.wav` | 0.32 s | Non-lethal hit |
| `sfx_player_death.wav` | 1.05 s | Hull reaches zero |
| `sfx_player_respawn.wav` | 0.62 s | Pit-fall respawn |

### Pickups and run events (`Assets/Audio/SFX/Events/`)

| File | Length | Event |
| --- | --- | --- |
| `sfx_coin_pickup.wav` | 0.20 s | Coin actually collected |
| `sfx_beacon_activate.wav` | 1.05 s | Goal beacon reached |
| `sfx_level_complete.wav` | 1.45 s | Victory jingle |
| `sfx_level_failure.wav` | 1.30 s | Defeat jingle |

### Hazards and enemies (`Assets/Audio/SFX/World/`)

| File | Length | Event |
| --- | --- | --- |
| `sfx_asteroid_collision.wav` | 0.42 s | Player hits an asteroid |
| `sfx_mine_explosion.wav` | 0.85 s | Player hits a space mine |
| `sfx_turret_fire.wav` | 0.22 s | Sentry turret shoots |
| `sfx_projectile_impact.wav` | 0.22 s | Turret bullet hits the player |
| `sfx_drone_attack.wav` | 0.38 s | Patrol drone lunges |
| `sfx_player_collision.wav` | 0.26 s | Generic non-asteroid/mine/projectile player damage |
| `sfx_enemy_destroyed.wav` | 0.55 s | Reserved: no destructible enemy exists in the MVP yet, so nothing calls it |

### UI (`Assets/Audio/SFX/UI/`)

| File | Length | Event |
| --- | --- | --- |
| `sfx_ui_click.wav` | 0.09 s | Any enabled button clicked |
| `sfx_ui_hover.wav` | 0.06 s | Pointer enters an enabled button |
| `sfx_ui_pause.wav` | 0.22 s | Pause opened |
| `sfx_ui_resume.wav` | 0.22 s | Run resumed |
| `sfx_ui_purchase.wav` | 0.52 s | Upgrade bought |
| `sfx_ui_insufficient.wav` | 0.32 s | Purchase attempted without enough coins |
| `sfx_ui_unlock.wav` | 0.74 s | New jetpack unlocked |
| `sfx_ui_level_select.wav` | 0.22 s | Unlocked zone started / owned jetpack equipped |
| `sfx_ui_locked.wav` | 0.28 s | Locked zone, locked jetpack or maxed upgrade clicked |
| `sfx_ui_click`/`hover` etc. | | Shared 2D UI feedback for runtime-created buttons |
