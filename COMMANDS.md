# Commands

Every command for building, packaging and testing The Shift. Run them from the project folder
(`C:\workspace\codebase\unity\TheShift`) in PowerShell, unless a section says otherwise.

The Unity commands use Unity 6000.6.2f1. Set its path once per PowerShell window:

```powershell
$Unity = "C:\Program Files\Unity\Hub\Editor\6000.6.2f1\Editor\Unity.exe"
```

Close the Unity Editor first: batch mode cannot open a project that is already open. Each command writes its full log
to the file after `-logFile`; search it for `[TheShift]` to find the result.

## Build the game

| Platform | Output |
| --- | --- |
| Web (WebGL 2) | `Builds/Web` |
| Windows (64-bit) | `Builds/Windows/TheShift.exe` |
| Linux (64-bit) | `Builds/Linux/TheShift.x86_64` |

**Web**

```powershell
& $Unity -batchmode -nographics -quit -projectPath . -executeMethod TheShift.EditorTools.BuildScript.BuildWeb -logFile Builds/test-logs/build-web.log
```

**Windows**

```powershell
& $Unity -batchmode -nographics -quit -projectPath . -executeMethod TheShift.EditorTools.BuildScript.BuildWindows -logFile Builds/test-logs/build-windows.log
```

**Linux**

```powershell
& $Unity -batchmode -nographics -quit -projectPath . -executeMethod TheShift.EditorTools.BuildScript.BuildLinux -logFile Builds/test-logs/build-linux.log
```

**All three** (Windows, then Linux, then web)

```powershell
& $Unity -batchmode -nographics -quit -projectPath . -executeMethod TheShift.EditorTools.BuildScript.BuildAll -logFile Builds/test-logs/build-all.log
```

**Set up the project, then build all three.** Recreates the main scene, the render pipeline settings and the player
options first. Use it on a fresh checkout or after changing `ProjectSetup.cs`.

```powershell
& $Unity -batchmode -nographics -quit -projectPath . -executeMethod TheShift.EditorTools.BuildScript.SetupAndBuildAll -logFile Builds/test-logs/build-all.log
```

A successful build logs a line like `[TheShift] Build WebGL: Succeeded, 44.8 MB, 148s, errors 0`. A failed build in
batch mode exits with code 1.

The same builds are in the Editor under **The Shift > Build web / Build Windows / Build Linux**, and the project
setup under **The Shift > Set up project**.

## Package releases

`Tools/installer/package.sh` turns the builds in `Builds/` into release files in `Builds/release`:

| Platform | Files |
| --- | --- |
| Windows | `The-Shift-<version>-Windows.zip`, `The-Shift-<version>-Windows-Setup.exe` |
| Linux | `The-Shift-<version>-Linux.zip`, `The-Shift-<version>-Linux-x86_64.AppImage`, `The-Shift-<version>-Linux-amd64.deb` |
| Web | `The-Shift-<version>-Web.zip` |

It is a bash script: run it on Linux or in WSL, from the project folder. It needs `zip`, `makensis` (for the Windows
installer), and `appimagetool` and `dpkg-deb` (for the Linux packages). Build the platforms with Unity first.

**Everything**, with the version from the project settings:

```bash
Tools/installer/package.sh
```

**One version and some platforms only:**

```bash
Tools/installer/package.sh 1.2.0 Windows Web
```

Environment variables: `OUT_DIR` changes the output folder, and `MAKENSIS`, `APPIMAGETOOL` and `NSISDIR` point at the
tools when they are not on `PATH`.

## Play the web build locally

Browsers will not load WebAssembly from `file://`, so serve the folder over HTTP. With the project's own server
(needs Node.js):

```powershell
node Tools/playtest/serve.js Builds/Web 8000
```

Or with Python, from inside `Builds/Web`:

```powershell
python -m http.server 8000
```

Then open `http://localhost:8000`.

## Check the world

Generates every level's world in the Editor and reports the islands on the climb, the route waypoints, the spawn,
the beacon, the glowing blocks and how close the whale's paths come to any block.

```powershell
& $Unity -batchmode -nographics -quit -projectPath . -executeMethod TheShift.EditorTools.WorldCheck.Run -logFile Builds/test-logs/worldcheck.log
```

## Automated playtests in a headless browser

These drive the web build in headless Chromium with Playwright. Build the web version first. Install the
dependency once:

```powershell
cd Tools/playtest; npm install; cd ../..
```

They use an installed Playwright Chromium if there is one, otherwise Microsoft Edge. The server uses port 8765; set
`PLAYTEST_PORT` when that port is taken or reserved by Windows.

**Full playtest of both levels.** Clicks "Begin level 1", checks walking, jumping, looking, mining, choosing a slot and
placing with the real keyboard and mouse, then lets the autopilot climb to the summit. It does the same in level 2
after clicking "On to level 2", then goes back to the title. It checks the long fall, a tuft reacting, no rescue
teleports, 60 fps and no console errors. Results go to `Tools/playtest/output/playtest-report.json`.

```powershell
node Tools/playtest/playtest.js
```

With another port and longer time limits (minutes per level, defaults 16 and 30):

```powershell
$env:PLAYTEST_PORT = "9765"; $env:PLAYTEST_MINUTES = "20"; $env:PLAYTEST_MINUTES_LEVEL2 = "40"; node Tools/playtest/playtest.js
```

**Screenshots of both levels** from fixed spots, into `Tools/playtest/output/`:

```powershell
node Tools/playtest/screenshots.js
```

## Desktop build test modes

The Windows and Linux builds take these options. Examples use the Windows build; on Linux run
`./Builds/Linux/TheShift.x86_64` with the same options. Unity writes the output to the player log
(`%USERPROFILE%\AppData\LocalLow\The Shift\The Shift\Player.log` on Windows, `~/.config/unity3d/The Shift/The Shift/Player.log`
on Linux), or to the file after `-logFile`.

**Autopilot climb** of level 1, ending with a `[TheShift test] RESULT` line:

```powershell
.\Builds\Windows\TheShift.exe -autoplay -logFile Builds/test-logs/autoplay.log
```

**Autopilot climb of level 2**, sped up two times:

```powershell
.\Builds\Windows\TheShift.exe -autoplay -level 2 -timescale 2 -logFile Builds/test-logs/autoplay-level2.log
```

**Fall checks** of one level, ending with a `[TheShift test] FALLTEST` line: the fall line lies below every block,
high drops onto blocks do not start the fall, and three falls in a row each respawn at the start of the first island
(add `-level 2` for level 2):

```powershell
.\Builds\Windows\TheShift.exe -falltest -logFile Builds/test-logs/falltest.log
```

**Audio watch.** Add `-audiowatch` to `-autoplay` to listen to the mixed output during the climb and log every
silent stretch, every stretch of invalid (NaN) samples and every cut in the ambience, with an
`[TheShift audio] RESULT` line at the end:

```powershell
.\Builds\Windows\TheShift.exe -autoplay -audiowatch -logFile Builds/test-logs/audio.log
```

**Screenshot tour** into a folder (add `-level 2` for level 2):

```powershell
.\Builds\Windows\TheShift.exe -screenshots Builds/test-logs/shots
```

**Press kit renders** (title, clean views, a tuft close-up, the fall and the ending at double resolution):

```powershell
.\Builds\Windows\TheShift.exe -presskit Builds/press
```

**Store cover renders** of the title scene:

```powershell
.\Builds\Windows\TheShift.exe -coverkit Builds/cover
```

**Two-player LAN test.** Start the host, then the guest in a second window. Use `direct` instead of `join` to connect
by typed address instead of from the list.

```powershell
.\Builds\Windows\TheShift.exe -lantest host -logFile Builds/test-logs/lan-host.log
```

```powershell
.\Builds\Windows\TheShift.exe -lantest join -logFile Builds/test-logs/lan-guest.log
```

## Make the art and sound assets

**Models (Blender 5.2).** Rebuilds the creature and prop models as FBX into `Assets/TheShift/Resources/Models`
(or the folder after `--`). Unity imports them with the settings in `ModelImport.cs` the next time it opens.

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup -P Tools/blender/make_models.py -- Assets/TheShift/Resources/Models
```

**Model previews.** Renders the imported models to images for checking them:

```powershell
& $Unity -batchmode -nographics -quit -projectPath . -executeMethod TheShift.EditorTools.ModelPreview.Run -previewOut Builds/test-logs/models -logFile Builds/test-logs/models.log
```

**Sound export.** Writes every sound the game synthesises in code to WAV files, for listening to them outside the game:

```powershell
& $Unity -batchmode -nographics -quit -projectPath . -executeMethod TheShift.EditorTools.SoundExport.ExportAll -soundOut Builds/sounds -logFile Builds/test-logs/sounds.log
```
