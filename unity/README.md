# Fly Guard (Unity game)

A fruit fly in a guard's cap sits at a desk and watches security-camera clips. When the fly-brain model
thinks it sees a fight, the alarm goes off and the fly flies to the screen and whacks the troublemakers
with a rolled-up newspaper. A scoreboard counts fights stopped, fights missed and innocent people whacked.
You can play against the fly: press SPACE when you think a clip shows a fight.

The fly's decisions are real. They come from the flyvis fly-brain model in notebook 07
(`07_fly_security_guard.ipynb`). Each clip in the game was judged by a guard that never saw any clip from
the same source video, so the game shows the guard's honest performance (about 75% correct), mistakes included.

## What is in this folder

| Path | What it is |
|---|---|
| `FlyGuard/Assets/FlyGuard/Scripts/FlyGuardGame.cs` | The whole game: builds the room and the fly from code, plays the clips, keeps score |
| `FlyGuard/Assets/StreamingAssets/FlyGuardDemo/` | The clips and the fly's verdicts (not in git; created by the script below) |
| `export_demo_clips.py` | Runs the fly model on 12 random clips and writes the game data |

## Setup

1. Install Unity Hub and a Unity editor (any recent LTS version; the script uses only basic features).
2. In Unity Hub, create a new project with the **3D** template (Built-in or URP both work).
3. Copy `FlyGuard/Assets/FlyGuard` and `FlyGuard/Assets/StreamingAssets` into the new project's `Assets` folder.
4. Press **Play**. No scene setup is needed: the script creates the camera, room, monitors and fly by itself.

If the screen says "No game data found", run this from the project's main folder (needs notebook 07 to
have been run, the video dataset in `data/raw_video/`, and `ffmpeg`):

```bash
python unity/export_demo_clips.py
```

## Controls

- **SPACE**: "I think this is a fight" (your guess for the current clip)
- **R**: play again (after the last clip)
- **ESC**: quit (in a built game)

## On screen

- **Big monitor:** the security-camera clip.
- **Small monitor:** the same clip as the fly's eye receives it (721 hexagonal eye-pixels).
- **Motion cells bar:** how strongly the fly's motion-detector cells (T4 and T5) are responding right now.
- **Fight probability:** the fly guard's verdict for the clip, shown after it has watched.

## Honest notes

- The game plays back verdicts that were computed beforehand. The fly-brain model does not run inside Unity.
- The clips show real people filmed by public cameras (Surveillance Camera Fight Dataset, MIT license).
  That is why the frames are not stored in git.
- `FlyGuardGame.cs` was written without a Unity editor at hand. If Unity reports a compile error on first
  open, the error message will point to the line.
