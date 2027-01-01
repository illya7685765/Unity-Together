# Unity Together

Edit the same Unity scene from two editors. Host a room, share an invite, and move objects together without leaving Unity.

[**Download for Windows**](https://github.com/illya7685765/Unity-Together/releases/download/v0.3.0/UnityTogether-0.3.0-Windows.zip) · [Direct ZIP mirror](https://github.com/illya7685765/Unity-Together/raw/main/downloads/UnityTogether-0.3.0-Windows.zip) · [Release notes](https://github.com/illya7685765/Unity-Together/releases/tag/v0.3.0) · [First room](#first-room-in-five-minutes) · [Test notes](docs/Testing.md)

**Unity 6.3 LTS · Windows launcher · Trusted LAN or VPN**

![Unity Together 0.3.0 — new workspace launcher](docs/launcher-empty-0.3.0.png)

[Workspace with demo projects](docs/launcher-0.3.0.png)

## What's new in 0.3.0 — Workspace

- **Unified dark workspace:** graphite panels, restrained indigo accents and clear project cards in the Windows launcher.
- **Live team room:** the Unity editor panel displays the connected team as compact participant cards, with truthful online and host status. No simulated or decorative participants are shown.
- **Consistent editor controls:** improved navigation, status and credits. Existing collaboration, drafts, locks, code, chat and reconnect behavior remains unchanged; the UT2 transport protocol has not changed.

## See it in action

The screenshots above were rendered by the actual Windows launcher in its built-in preview mode using demo project names.

![Live editing demonstration: two Unity editors moving cubes in both directions](docs/live-editor.gif)

Earlier live editing recording — two real Unity 6.3 LTS editors on one Windows PC over TCP loopback, recorded before this visual refresh. It demonstrates the collaboration workflow, not the 0.3.0 interface. A new live-editor recording is not included in this release. [Verification and limitations](docs/Testing.md)

> [!IMPORTANT]
> **Experimental editor tool.** Use a disposable project copy or a clean Git branch. Participants can edit or delete scene objects. Use a trusted private LAN or encrypted VPN. The plugin's TCP traffic is not encrypted; do not expose its port publicly.

## Scene drafts and reconnection

Install the same Unity Together build on both editors in spare project copies. The 0.1.1 download remains available separately. Both need the same Unity patch and project revision. 0.1 room invitations cannot join 0.2 rooms.

- **Scene drafts:** a guest can stop sharing live edits and work in the guest scene copy. Submit tracked edits from **Drafts**. The host sees one row per object, can preview current and proposed positions, and can accept or dismiss each row. A competing host edit requires an explicit choice. A checkpoint is saved before applying a row.
- **Supported draft changes:** rename, move, rotate and scale existing objects; add a simple object at the root; or delete a leaf object. Component edits, reparenting, prefab creation and UI layout are not supported in drafts. Live editing retains its existing feature set.
- **Connection recovery:** if a guest disconnects after joining, the plugin can reconnect and open a fresh host snapshot without restarting Unity. It saves a local copy of modified work and never automatically replays it. A draft interrupted before submission stays local until the guest chooses to rejoin; rejoining saves a copy and ends that draft.
- **Join feedback:** malformed invitations and version mismatches get separate messages; when the host is unreachable, the editor points out what to check without claiming to know the network cause.

## First room in five minutes

**Launcher shortcuts:** Ctrl+O browses for a project, arrow keys change the selection, and F5 refreshes the list.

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

## Contributors

See [CONTRIBUTORS.md](CONTRIBUTORS.md).

- **illya7685765** — project maintainer.
- **ChatGPT** — AI-assisted development, interface design and documentation.
