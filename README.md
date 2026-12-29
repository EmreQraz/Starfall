# Starfall

A first-person educational sci-fi game for learning basic programming. The player wakes up on a damaged space station and repairs broken devices by answering short coding questions about conditions, variables, loops, arrays and functions.

Graduation project by Group 36, Software Engineering, İstanbul Nişantaşı University (2026-2027 Fall).

## Requirements

- Unity Hub and Unity **6000.6.5f1** (use exactly this version)
- Git and [Git LFS](https://git-lfs.com) (models, textures and other large files are stored with LFS)
- Internet connection for the first launch, when Unity downloads the packages

Developed and tested on Windows.

## How to run

1. Clone the repository:

   ```bash
   git lfs install
   git clone https://github.com/EmreQraz/Starfall.git
   ```

   Do not use "Download ZIP": it may leave out the files stored with LFS.
2. In Unity Hub, choose **Add > Add project from disk** and select the `Starfall` folder.
3. Open the project. The first launch can take a long time.
4. Open the scene `Assets/Starfall/Scenes/MainMenu`.
5. Press **Play**.

## Controls

| Input | Action |
|---|---|
| W A S D / arrow keys | Move |
| Mouse | Look around |
| Left Shift | Sprint |
| Space | Jump |
| E | Interact with devices and items |
| Left click | Fire |
| R | Reload |
| Esc | Pause menu / close question panel |

## Game flow

Main Menu → Intro → Level 1 → Transit → Level 2 → Ending

## Project structure

| Folder | Contents |
|---|---|
| `Assets/Starfall/Scripts` | C# source code |
| `Assets/Starfall/Scenes` | Game scenes |
| `Assets/Starfall/Data` | Questions and items |
| `ArtSource` | Blender source files |
