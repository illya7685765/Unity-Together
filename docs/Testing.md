# Verification • 0.1.1 launcher / 0.1.0 editor alpha

| Check | Status |
| --- | --- |
| Compile the editor code and scene test with Roslyn against Unity 6000.3.20f1 managed assemblies | Passed |
| Windows launcher build, empty and populated previews, install into a scratch project, switch to Open Unity | Passed |
| Windows TCP loopback with one host and two clients | Passed |
| Execute the scene test in Unity | Blocked by local Unity Licensing Client initialization |
| Two Unity editors on separate PCs, VPN latency, large scenes and sustained use | Unverified |

## Reproduce

Run `Build.cmd` in a Windows checkout. The transport check uses the shipping Wire class and an ephemeral loopback port. It checks Unicode, two 2 MB transfers, an ordered stream of 100 messages, a response in the opposite direction and disconnect detection. It does not simulate the Unity scene graph or the room protocol.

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
