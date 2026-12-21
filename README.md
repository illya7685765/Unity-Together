# Unity Together

**Build a Unity scene with friends in real time.** Host a room directly in the editor, share the invite, and see where everyone is working.

[**Download Windows alpha**](https://github.com/illya7685765/Unity-Together/releases/tag/v0.1.1) · [How it works](#synchronization-model) · [Test notes](docs/Testing.md) · [Українська інструкція](docs/UA.md)

![Unity 6.3](https://img.shields.io/badge/Unity-6.3-212938) ![Alpha](https://img.shields.io/badge/status-alpha-59eac7) ![LAN and VPN](https://img.shields.io/badge/network-LAN%20%2F%20VPN-304762)

![Two Unity editors showing live cube edits in both directions](docs/live-editor.gif)

**Live editor recording** · Two real Unity 6.3 LTS editors on one Windows PC, connected over TCP loopback. The demonstration uses scripted cube moves in disposable project copies. [Verification and limitations](docs/Testing.md#live-editor-test)

### Technical snapshot

- **Unity editor tooling in C#:** room controls, live scene edits and per-object locks.
- **Host-authoritative synchronization over TCP:** the guest starts from a host scene snapshot; the host then orders incoming changes.
- **Windows packaging:** a launcher installs the embedded Unity package. Verified in a clean project with Unity `6000.3.20f1`.

> [!IMPORTANT]
> **Experimental editor tool.** Use a disposable copy or a clean Git branch. Every participant can edit or delete scene objects. Only join trusted people on a private LAN or encrypted VPN. The TCP connection itself is unencrypted. Never expose the port publicly.

![Unity Together 0.1.1 project picker with example projects](docs/setup.png)

**Windows launcher 0.1.1** finds local projects and shows the editor version and installation status. Select a project or drop its folder onto the window. The scenes in the list are decorative illustrations. The example names and paths above are fictional.

| Shortcut | Action |
| --- | --- |
| Ctrl+O | Browse for a project folder |
| ↑ / ↓ | Change the selected project |
| F5 | Refresh project status after closing Unity |

## First room in five minutes

1. **Start from the same project revision.** Keep the original `.meta` files, packages and project settings. Use the exact same Unity patch on each computer. Development target is `6000.3.20f1`.
2. **Install on each computer.** Extract the complete Windows download. Close the project, run `UnityTogether.exe`, select the project from the list or click **Обрати папку**, then click **Встановити плагін**. The installer copies the editor package into `Packages/com.illya.unity-together`. It leaves the manifest alone.
3. **Host.** Open one small saved scene. In **Tools → Unity Together**, enter a nickname, choose the LAN or VPN address your friend can reach, then click **Create Room → Скопіювати запрошення**. Send the full invite privately.
4. **Guest.** Save your current scene. Paste the invite under **Запрошення** and press **Join Room**. A new local copy of the host scene opens under `Assets/TogetherSessions`.
5. **Try it.** Create a cube. Have your friend move it while you adjust a light. Use **Заблокувати для інших** before editing an object someone else might touch. Save the host scene with Ctrl+S once you have reviewed the changes.

The interface is in Ukrainian. The [Ukrainian guide](docs/UA.md) covers the controls, recovery and troubleshooting.

### Install without the Windows launcher

Use **Window → Package Manager → + → Install package from git URL** with Git available locally. Choose one installation method per project.

```text
https://github.com/illya7685765/Unity-Together.git?path=/Plugin
```

Alternatively download the source and select `Plugin/package.json` using **Install package from disk**. Keep that folder in a stable location. For the embedded installation, uninstall by closing Unity and moving only `Packages/com.illya.unity-together` out of the project.

## What travels over the connection

| Area | Included in this alpha |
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

- One loaded scene, up to 32 MiB for the initial copy. The listener allows up to 32 connections including pending joins. Large scenes can stall the editor. No relay, public matchmaking or automatic reconnection.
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
