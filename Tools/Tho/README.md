# Thọ project setup

Use Unity **6000.6.8f1**. Before opening a fresh clone, run from the project root:

```sh
python3 Tools/Tho/setup_mediapipe.py
```

The script downloads the [official MediaPipe Unity Plugin 0.16.3 tarball](https://github.com/homuler/MediaPipeUnityPlugin/releases/tag/v0.16.3) to `ThirdParty/`, verifies its published SHA-256 and size, and leaves the 290 MB archive ignored by Git. `Packages/manifest.json` already points to this location. It will not replace an existing file that fails verification.

For offline setup, obtain the same official tarball on another machine and run `python3 Tools/Tho/setup_mediapipe.py --archive /path/to/com.github.homuler.mediapipe-0.16.3.tgz`. Run `python3 Tools/Tho/setup_mediapipe.py --check` to verify a completed setup.

Open `Assets/Tho/Scenes/Tho_PoseGame.unity` after the package resolves. The QRCoder DLL and its MIT license are under `Assets/Tho/Plugins/`. Camera selection remains in the original MediaPipe Image Source Settings dialog. Its dropdown lists devices detected by `WebCamTexture`, including connected iPhone Continuity, Camo and external cameras. The selected device is saved in this machine's Unity `PlayerPrefs` and restored when available; use the runner's **Clear saved Thọ camera preference** context menu to reset it. Select a supported resolution on each machine.
