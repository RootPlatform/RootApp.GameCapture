# Root Game Capture Helper

`RootGameCapture.exe` is a small Windows program that captures a game's frames through the graphics hook
that ships with OBS Studio, and hands the result to another program (the Root desktop app) as a shared
Direct3D texture.

Copyright (C) 2026 Root Communications, Inc. This program is free software under the GNU General Public
License, version 2 or (at your option) any later version. See [LICENSE](LICENSE) and [NOTICE](NOTICE).

It is not made, endorsed or supported by the OBS Project. "OBS" and "OBS Studio" are the OBS Project's names;
they appear here only to say where the hook files come from.

## Status

Root's Windows app packages it in release builds once its release switch is on, which has not happened yet.
Every version Root ships has a source release here (see "Source releases").

## What it does

1. Finds the game's process from the window it is given.
2. Runs OBS Studio's unmodified, signed `get-graphics-offsets` and `inject-helper` programs, which load
   OBS Studio's unmodified, signed `graphics-hook` library into the game.
3. Talks to the hook over its named events, mutexes, shared memory and log pipe, the same way OBS Studio's
   own game capture does.
4. Each time the hook has a shared texture ready, prints its handle, size and format on standard output.
5. Leaves the game to any other program capturing it through the same hook, such as OBS Studio: it does not
   start when one already is, and it stops when one starts, so the hook restarts for that program.

The hook copies each frame into that texture inside the game. The program reading the texture opens it with
`ID3D11Device::OpenSharedResource` on the same GPU.

The helper contains no injection code and no hooking code of its own, and links no OBS code. It only starts
OBS Studio's programs and speaks the hook's protocol.

## Hook files

The helper runs these files from OBS Studio 33.0.3 (hook version 1.8.8), from the official release
`OBS-Studio-33.0.3-Windows-x64.zip`, folder `core/win-capture/data/`:

| File | SHA-256 |
| --- | --- |
| graphics-hook64.dll | 1261cf476829354a3831e97bc77b9af6a1340832e3ed4e079dc2b98b79857d2a |
| graphics-hook32.dll | e51b81645df3b06458547d9433eaa6b679b1e8feb214ec14ecdfeb23e2a34b66 |
| inject-helper64.exe | 4ecc338f9232817f19a3f0228bd3de4fb8bddabffa65a94b9227c02a1545bb0d |
| inject-helper32.exe | 2bcd432d538ef4a9999ff9be5be1cd9079dff94eb60c7e1ad0886bf6a822d122 |
| get-graphics-offsets64.exe | 46aa1bd9b246d5165a27b597b791b3b6d5e8bf6a1b4008f510bc9995cccebdac |
| get-graphics-offsets32.exe | d761a8abfc2afb8392d561766a06a7d44d072558c49996dc78952ca221b6ad13 |

They are signed by `OBS Project, LLC`. The helper refuses to run any file whose hash differs.

OBS Studio is licensed under the GNU General Public License, version 2 or later. The source code for these
files is the `33.0.3` tag of https://github.com/obsproject/obs-studio (`plugins/win-capture/graphics-hook`,
`plugins/win-capture/inject-helper`, `plugins/win-capture/get-graphics-offsets`).

Get them with:

```powershell
./scripts/fetch-obs-hook.ps1
```

The script downloads the pinned release (or takes `-Zip <path>`), checks the zip's hash, extracts the files to
`hook/`, and checks each file's hash and signature. The build copies `hook/` next to the helper.

## Notices and source releases

The build copies four text files next to the helper, and they ship with it:

| File | What it is |
| --- | --- |
| `LICENSE.txt` | GNU GPL version 2 ([LICENSE](LICENSE)) |
| `LICENSE-GPL3.txt` | GNU GPL version 3 ([LICENSE-GPL3](LICENSE-GPL3)) |
| `NOTICE.txt` | Copyright notices, the OBS Studio credit, and the licenses of the code inside the hook ([NOTICE](NOTICE)) |
| `SOURCE.txt` | Where the complete source is ([SOURCE.txt](SOURCE.txt)) |

Root distributes the OBS Studio files under GPL version 3, which their "or any later version" grant allows. The
hook is compiled with the Khronos Vulkan headers 1.3.216, which are Apache-2.0 only, and Apache-2.0 works with GPL
version 3 but not version 2.

Each helper version Root ships needs a GitHub release `v<version>` here with the complete source:

1. Bump `<Version>` in `src/RootGameCapture/RootGameCapture.csproj` and the version in `SOURCE.txt`.
2. Tag the commit `v<version>` and push the tag.
3. Run `./scripts/build-source-release.ps1 -Publish`. It packs the helper's source at the tag, downloads OBS
   Studio's source release (checking its hash), obs-deps, Detours and the Vulkan headers, writes `SHA256SUMS`, and
   creates the release.

Do this before a Root build carrying that version reaches anyone outside Root, and never delete a release. When
moving to another OBS Studio version, update the pins in both scripts, `HookFiles.cs`, `NOTICE` and `SOURCE.txt`
together; the tests check that they agree.

## Build and test

```powershell
dotnet build RootApp.GameCapture.slnx
dotnet tests/RootGameCapture.Tests/bin/Debug/net10.0-windows/RootGameCapture.Tests.dll
```

A release build is a single Native AOT exe that needs no .NET runtime (it needs the Visual Studio C++ tools to
link, and `hook/` filled first):

```powershell
dotnet publish src/RootGameCapture/RootGameCapture.csproj -c Release -r win-x64 -o artifacts/publish
```

The x64 helper uses the 32-bit hook files for 32-bit games. Ship the hook files exactly as fetched:
re-signing or otherwise changing them changes their hashes, and the helper then refuses to run them.

## Test game

`tools/RootTestGame` is a small Direct3D 11 program to capture instead of a real game. It draws red, green,
blue and white quadrants with a yellow bar moving across the middle, so a capture can be checked pixel by pixel.

```
RootTestGame [--width <n>] [--height <n>] [--format bgra|rgba|rgb10a2|fp16] [--exit-after <seconds>] [--title <text>]
             [--adapter <HHHHHHHH:LLLLLLLL>]
```

It prints `window=0x<hwnd> pid=<pid> format=<format> adapter=<luid> <name>` on its first line and reads commands on
standard input: `resize <width> <height>` (client area), `probe` (prints its own back buffer at the four quadrant
centres) and `quit`. `fp16` draws in a 16-bit float swap chain, which is how an HDR game looks to the hook.
`--adapter` renders on the GPU with that LUID (high and low part in hex) instead of the default one, to test a game on
another GPU than the capturing program's.

Root's explicit end-to-end tests (`GameCaptureHarnessTests` in RootApp.Client.Desktop) start it, capture it
through the helper and check the frames.

## Command line

```
RootGameCapture --window <hwnd> [--pid <pid>] [--fps <n>] [--hook-dir <path>]
                [--no-anticheat-compat] [--capture-overlays] [--ready-timeout <seconds>]
```

- `--window`: the game's top-level window, decimal or `0x` hex.
- `--pid`: the process the window must belong to; the helper fails if it does not.
- `--fps`: the frame rate the reader wants; the hook copies at most twice this often (OBS Studio's default).
- `--no-anticheat-compat`: load the hook by remote thread instead of a window hook. The default (a window hook
  on the game's UI thread) is what OBS Studio calls its anti-cheat compatibility hook. In that mode
  `inject-helper` keeps re-posting its hook message for about 4 seconds before it exits, although the hook
  loads on the first one, so the helper waits for the hook's own objects rather than for `inject-helper`
  (as OBS Studio does). The first `ready` line comes about 1.2 seconds after start.

The helper runs until standard input closes or reads the line `stop`, the game exits, or its window closes.

## Output

One line per message on standard output, UTF-8:

| Line | Meaning |
| --- | --- |
| `log <text>` | The helper's own progress. |
| `hook <text>` | A log line from the hook inside the game. |
| `ready texture=0x<handle> width=<n> height=<n> format=<dxgi format> flip=<0\|1> map=<n> window=0x<hwnd>` | A new shared texture, and the window the game draws it for (its client area matches the texture). Sent again whenever the hook rebuilds it (for example when the game resizes). |
| `failed <reason> <text>` | Capture could not start or stopped working; the helper exits with code 1. |
| `ended <reason>` | Capture ended normally (`stopped`, `process-exited`, `window-closed`, `another-capture`); exit code 0. |

`failed` reasons include `already-captured` (OBS Studio or another program is capturing the game),
`hook-not-loaded`, `inject-failed`, `no-frames` and `memory-capture` (the game runs on a different GPU than the
reader; the hook's shared-memory mode is not supported yet).

## Known gaps

- Shared-memory capture (game and reader on different GPUs) is not supported.
- Vulkan games need OBS Studio's Vulkan layer registered; the helper does not register it.
- The mouse pointer is not in the texture; the reader has to draw it (Root does, while the game is in front).
- Games inside app containers (Microsoft Store/UWP) are not supported.
