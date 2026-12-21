# Unity Together

**Build a Unity scene with friends in real time.** Host a room directly in the editor, share the invite, and see where everyone is working.

[**Download for Windows**](https://github.com/illya7685765/Unity-Together/releases/latest) · [Release notes](https://github.com/illya7685765/Unity-Together/releases/latest) · [0.1.1 archive](https://github.com/illya7685765/Unity-Together/releases/tag/v0.1.1) · [How it works](#synchronization-model) · [Test notes](docs/Testing.md)

**Windows launcher · Unity 6.3 LTS · Trusted LAN or VPN**

![Two Unity editors showing live cube edits in both directions](docs/live-editor.gif)

**Live editor recording** · Two real Unity 6.3 LTS editors on one Windows PC, connected over TCP loopback. The demonstration uses scripted cube moves in disposable project copies. [Verification and limitations](docs/Testing.md#live-editor-test)

### Technical snapshot

- **Unity editor tooling in C#:** room controls, live scene edits and per-object locks.
- **Host-authoritative synchronization over TCP:** the guest starts from a host scene snapshot; the host then orders incoming changes.
- **Windows packaging:** a launcher installs the embedded Unity package. Verified in a clean project with Unity `6000.3.20f1`.

> [!IMPORTANT]
> **Experimental editor tool.** Use a disposable copy or a clean Git branch. Every participant can edit or delete scene objects. Only join trusted people on a private LAN or encrypted VPN. The TCP connection itself is unencrypted. Never expose the port publicly.

![Unity Together 0.1.1 project picker with example projects](docs/setup.png)

**Windows launcher** finds local projects and shows the editor version and installation status. Select a project or drop its folder onto the window. The screenshot above is from 0.1.1; the example scenes are illustrations. The example names and paths above are fictional.

| Shortcut | Action |
| --- | --- |
| Ctrl+O | Browse for a project folder |
| ↑ / ↓ | Change the selected project |
| F5 | Refresh project status after closing Unity |

## The Windows and Unity workspaces

Version **0.2.1** uses English throughout the launcher and editor panel. The launcher puts projects in a flat table with a separate detail pane. The editor uses a compact graphite and olive theme, clearer labels and restrained controls. This is a presentation update: rooms, drafts, networking and project installation behave as before.

## Scene drafts and reconnection

Install the same Unity Together build on both editors in spare project copies. The 0.1.1 download remains available separately. Both need the same Unity patch and project revision. 0.1 room invitations cannot join 0.2 rooms.

- **Scene drafts:** a guest can stop sharing live edits and work in the guest scene copy. Submit tracked edits from **Drafts**. The host sees one row per object, can preview current and proposed positions, and can accept or dismiss each row. A competing host edit requires an explicit choice. A checkpoint is saved before applying a row.
- **Supported draft changes:** rename, move, rotate and scale existing objects; add a simple object at the root; or delete a leaf object. Component edits, reparenting, prefab creation and UI layout are not supported in drafts. Live editing retains its existing feature set.
- **Connection recovery:** if a guest disconnects after joining, the plugin can reconnect and open a fresh host snapshot without restarting Unity. It saves a local copy of modified work and never automatically replays it. A draft interrupted before submission stays local until the guest chooses to rejoin; rejoining saves a copy and ends that draft.
- **Join feedback:** malformed invitations and version mismatches get separate messages; when the host is unreachable, the editor points out what to check without claiming to know the network cause.

## First room in five minutes

1. **Start from the same project revision.** Keep the original `.meta` files, packages and project settings. Use the exact same Unity patch on each computer. Development target is `6000.3.20f1`.
2. **Install on each computer.** Extract the complete Windows download. Close the project, run `UnityTogether.exe`, select the project from the list or click **Browse folder**, then click **Install plugin**. The installer copies the editor package into `Packages/com.illya.unity-together`. It leaves the manifest alone. When updating an existing embedded install, close Unity and move the old package folder outside the project before running the new installer.
3. **Host.** Open one small saved scene. In **Tools → Unity Together**, enter a nickname, choose the LAN or VPN address your friend can reach, then click **Create Room → Copy invitation**. Send the full invite privately.
4. **Guest.** Save your current scene. Paste the invite under **Invitation** and press **Join Room**. A new local copy of the host scene opens under `Assets/TogetherSessions`.
5. **Try it.** Create a cube. Have your friend move it while you adjust a light. Use **Lock for others** before editing an object someone else might touch. Save the host scene with Ctrl+S once you have reviewed the changes.

For detailed verification and troubleshooting, see the [test notes](docs/Testing.md).

### Install without the Windows launcher

Use **Window → Package Manager → + → Install package from git URL** with Git available locally. Choose one installation method per project.

```text
https://github.com/illya7685765/Unity-Together.git?path=/Plugin
```

Alternatively download the source and select `Plugin/package.json` using **Install package from disk**. Keep that folder in a stable location. For the embedded installation, uninstall by closing Unity and moving only `Packages/com.illya.unity-together` out of the project.

## What travels over the connection

| Area | Included in 0.2 |
| --- | --- |
| Scene | Full scene copy on join, then object creation, removal, parenting, sibling order, name, layer, active state and local transforms |
| Inspector | Selected fields of RectTransform, MeshFilter, MeshRenderer, Box/Sphere/Capsule Collider, Rigidbody, Light and Camera |
| Team | Names, Scene view cameras, cursor markers, selection outlines, camera jump, chat and manual per-object locks |
| Assets | Send one selected model, texture, audio or text file up to 16 MiB. Recipients approve imports. Original GUID is retained when available and unique |
| Code | Shared C# draft with one writer at a time. Others can read and export. Local draft backup on normal exit |
| History | Host snapshot on room creation and guest admission, manual copies, three-minute checkpoints after tracked edits |
| Testing | Host can invite teammates to start separate local Play sessions. Starting Play closes the editing room |

### Synchronization model

The host runs the TCP listener and owns the canonical scene. On join it saves a scene copy and maps objects by hierarchy traversal. Each editor samples selected objects about nine times a second, rescans after hierarchy changes and periodically checks the rest. The host orders transfers and acknowledges edits. For unlocked objects, the last accepted object state wins. Locks protect individual objects only. Avoid concurrent edits to a parent and its children.

### Current limits

- One loaded scene, up to 32 MiB for the initial copy. The listener allows up to 32 connections including pending joins. Large scenes can stall the editor. No relay or public matchmaking. Automatic reconnection is available in 0.2.
- Custom MonoBehaviour fields, terrain strokes, arbitrary components, animation, prefab asset changes and project settings do not stream live. New complex objects should use prefabs already available on every machine. Rejoin after a host-only change that requires a fresh scene copy.
- Dependencies and custom import settings stay local. Distribute the same project assets before joining. A guest scene has a new file identity and may need lighting data or external references repaired.
- No shared undo stack, source-control merge, concurrent character-level code merging or networked game simulation. Save drafts before recompiling. Changing scenes, entering Prefab Mode, closing the window or reloading scripts ends the session.
- Treat scene files as trusted project content. Opening a scene can invoke existing editor scripts. Anyone with the invite and network access can join. Keep private sessions and assets out of public Git history.

## Build and verify

Run `Build.cmd` in a Windows checkout with the .NET Framework 4.x compiler. It builds the launcher and runs the two-client TCP test. The editor compiles the Unity package separately. See [test status and the manual checklist](docs/Testing.md).

| Path | Purpose |
| --- | --- |
| [Plugin/Editor](Plugin/Editor) | Editor window, room lifecycle, transport, scene state and asset inbox |
| [Source/Launcher.cs](Source/Launcher.cs) | Windows installer source |
| [Tests](Tests) | Transport check and disposable-scene test |
| [Issues](https://github.com/illya7685765/Unity-Together/issues) | Report problems with Unity version, steps and expected result. Remove invites and private paths |

Independent community project. No affiliation with Unity Technologies.
