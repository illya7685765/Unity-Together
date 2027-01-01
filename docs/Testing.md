# Verification • 0.1.1 launcher / 0.1.0 editor alpha

| Check | Status |
| --- | --- |
| Compile the editor code and scene test with Roslyn against Unity 6000.3.20f1 managed assemblies | Passed |
| Windows launcher build, empty and populated previews, install into a scratch project, switch to Open Unity | Passed |
| Windows TCP loopback with one host and two clients | Passed |
| Room protocol, scene changes and file handling with editor test doubles | 21 checks passed in four runs with byte-identical CSV output |
| Execute the scene test in Unity | Passed in a disposable project on Windows |
| Two real Unity editors on one Windows PC | Passed: both editors observed the other editor's scene edit over TCP loopback |
| Two Unity editors on separate PCs, VPN latency, large scenes and sustained use | Unverified |

## Live editor test

On Unity `6000.3.20f1`, the packaged Windows launcher installed the plug-in in a clean test project. The scene check passed in the real editor. Two Unity Editor processes then used separate disposable project copies on one Windows PC. The host moved one cube, the guest moved another, and each receiving editor verified the new transform. The [live GIF](live-editor.gif) is a recording of those editor windows, not a rendered replay. The moves were scripted; separate-PC network behavior remains unverified.

## Reproduce

Run `Build.cmd` in a Windows checkout. The transport check uses the shipping Wire class and an ephemeral loopback port. It checks Unicode, two 2 MB transfers, an ordered stream of 100 messages, a response in the opposite direction and disconnect detection. It does not simulate the Unity scene graph or the room protocol.

## Room test and GIF

The [loopback harness](../Tests/Loopback) compiles the shipping `Wire`, `Room`, `SceneMirror` and `Files` sources directly. Two room instances run in one process on Windows, with separate scene state and a real TCP connection on 127.0.0.1. The tests replace Unity's scene and asset APIs with in-memory objects, use System.Text.Json for serialization and advance the editor clock manually. A temporary directory isolates snapshot and file writes.

The assertions exercise a rejected invite, the initial snapshot, presence, Unicode chat, object locking and rollback, two-way edits, cube creation, parenting, component fields, deletion, draft ownership, file approval and overwrite protection, a Play invitation, checkpoint scheduling and disconnect cleanup.

The GIF is a **rendered replay of test data**. A scripted drag moves the blue cube from the host, then the guest lifts and stacks the orange cube. The sequence reverses to loop. At each step the test waits for the rooms to agree and records both sets of positions independently. The cursor indicates the scripted input. The renderer uses two camera angles and plays the 88 samples at 10 fps. This measures convergence only. This replay does not itself verify actual editor interaction, native serialization, asset imports, Play mode or latency between PCs. See the separate live editor test above.

From a checkout with the .NET 10 SDK, run the following in PowerShell to generate a new trace. No Unity installation is needed for this step.

```powershell
dotnet run --project Tests/Loopback -- trace.csv
```

For the optional GIF, use Windows with the .NET Framework compiler and FFmpeg. The last command writes a new file in the current folder.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:Replay.exe Tests\Replay.cs
.\Replay.exe trace.csv replay-frames
ffmpeg -framerate 10 -i replay-frames/%03d.png -frames:v 88 -filter_complex "scale=936:-2:flags=lanczos,split[a][b];[a]palettegen=max_colors=128:stats_mode=full[p];[b][p]paletteuse=dither=none:diff_mode=rectangle" -loop 0 cubes.gif
```

## Unity editor check

For the editor check, use a **fresh disposable project** with Unity 6000.3.20f1. Copy the embedded Plugin folder into Packages/com.illya.unity-together. Copy Tests/Check.cs into that package's Editor folder so it shares the assembly. Close the project. From a command prompt with the editor on PATH, run

```bat
Unity.exe -batchmode -nographics -quit -projectPath "C:\Scratch\TogetherCheck" -executeMethod TogetherStudio.Check.Run -logFile "C:\Scratch\TogetherCheck.log"
```

Look for `Together scene check passed`. The test opens an empty scene, creates a cube and child, applies an edit, then replays creation, scale and deletion in a fresh mirror.

## Before using a real scene

- Open two separate project copies, start a room and join from a clean scene. Verify the host gets a checkpoint and the guest gets a separate file.
- Move two different objects simultaneously. Check parenting, mesh references, lights and deletion in both directions.
- Lock a cube, then try to move it as another user. Check that the owner can edit it and leaving releases the lock.
- Send a small PNG. Reject it first, accept it on a second send and check the GUID. Confirm existing files are preserved.
- Transfer the code draft between writers. Export outside Assets and compare text.
- Save on the host, disconnect, reopen the scene and compare with the checkpoint. Verify no private snapshots enter your game repository.


## 0.2 preview: draft and reconnection checks

Run the same loopback fixture to cover a private guest draft, three types of proposed changes, selective approval, conflict detection, explicit keep/replace decisions, and reconnect to a fresh host snapshot after a transport drop. The fixture uses real TCP connections and Unity API doubles. It does **not** verify the Unity editor GUI or networking across physical computers.

**Verified on Windows:** 30 checks passed in the loopback fixture; the Windows launcher and transport check built and ran; the packaged launcher installed 0.2.0-preview.1 in a fresh project. Two actual Unity `6000.3.20f1` editors in batch mode on one PC also passed a scripted smoke test: a private draft did not leak, a conflicting move was not accepted silently, the host accepted a new object while retaining its own move, and the guest recreated its scene from the host after disconnecting. The interactive workflow was also checked on the same PC: create and join a room, start and submit a draft through the UI, keep the host's conflicting version, accept a new object, and verify the guest sees both results after rejoining. The multi-PC network path is not verified.

### One-PC editor smoke test

1. Start two Unity editors with separate disposable projects on the exact same 6000.3 patch. Install the 0.2 preview package in both; use `127.0.0.1`.
2. On the guest open **Drafts → Start draft**. Move and rename a cube, add a different root cube, and delete a leaf. Verify the host has not changed.
3. Move the first cube at the host. Submit the guest draft and verify the guest rejoins the current host scene. Use **Preview** on the host to see both positions. Accept the new cube, keep the host move, and reject the deletion.
4. Disconnect the guest's TCP connection without closing either editor. Change a host object. The guest should display reconnection status, then open the latest scene with no extra cubes. Check for a saved local copy if the guest scene was dirty.

External TCP/LAN/VPN across two PCs remains out of this test.


## 0.3.0 Workspace refresh

Verified on Windows using Unity 6000.3.20f1: the .NET Framework launcher compiled, the existing two-peer TCP transport test passed (Unicode, 2 MB payloads, 100 ordered frames, reverse update and disconnect), the launcher installed version 0.3.0 into a disposable project, and Unity compiled the embedded editor package and passed its scene creation/update/deletion smoke check in batch mode. The launcher screenshots are real output from its built-in preview mode. The redesigned live editor panel was compiled but was not captured or interactively tested; the older live-editor footage remains historical. Multi-PC LAN/VPN behavior was not retested. The room wire protocol is unchanged.
