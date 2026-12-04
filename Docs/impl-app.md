# App, input and camera: where the arguments live

Paths are relative to `Assets/`.

| Topic | File · symbol |
| :-- | :-- |
| Matte texture owned by the app, sRGB format | `VFX/Runtime/App/AppController.cs` `OnEnable` |
| Retrying a frame RVM was too busy for | `VFX/Runtime/App/AppController.cs` `Update` |
| Rim light glide rate | `VFX/Runtime/App/AppController.cs` `RimTransitionRate` |
| Clearing the matte on reset | `VFX/Runtime/App/AppController.cs` `OnResetRequested` |
| Preset as a group of layers plus rim light | `VFX/Runtime/App/EffectPreset.cs` |
| Overlay placement and hiding | `Common/UI/AppView.cs` header, `Common/UI/Main.uss` |
| Reset events and why video loops raise one | `Common/Input/InputSource.cs` `ResetRequested`, `RestartVideoLoop` |
| Stale VideoPlayer callbacks | `Common/Input/InputSource.cs` `IsCurrentVideoEvent` |
| Origin in RvmInputSource | `Common/Input/InputSource.cs` header |
| Camera drift: why it barely moves | `Common/Camera/CameraDrift.cs` header |
