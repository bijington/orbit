# Platform game

## Interactive lighting demo

Build and run the sample from the repository root on Apple Silicon using .NET 11 MAUI and Xcode. Release is recommended because the software lighting pass is considerably slower in Debug.

```sh
dotnet build games/Platformer/Platformer.csproj -f net11.0-maccatalyst -c Release -r maccatalyst-arm64
open games/Platformer/bin/Release/net11.0-maccatalyst/maccatalyst-arm64/Platformer.app
```

Walk under both lamps using A and D or the arrow buttons. Press Space or Jump to jump. Click or tap inside the scene to move the nearer lamp horizontally. Its light and emissive bulb move together. Taps in the letterbox margins are ignored.

| Mode | What to look for |
| --- | --- |
| Normal | Warm and cool light overlap on the tiled wall and tint the moving character. |
| Neon | The same scene switches to pink and cyan. |
| Dim | Both pools of light weaken while the lamp bulbs remain bright. |
| Off | The same artwork is drawn unlit at the same logical size. |

Drag **Ambient** to change the background illumination. Choosing a preset restores its ambient value and keeps the lamp positions. **Active** confirms a composited frame. **Fallback** means the renderer could only draw the unlit scene. **Unlit** is expected in Off mode. The controls and status are MAUI elements outside the lighting pass.

[LightingDemo.cs](GameScenes/LightingDemo.cs) configures the two point lights, two emissive regions and 640×360 viewport. [FirstScene.cs](GameScenes/FirstScene.cs) draws the lamps and existing sprites. [MainPage.xaml.cs](MainPage.xaml.cs) handles input and displays renderer status. Run `dotnet test games/Platformer.Tests` to check preset changes, pointer mapping and jump behavior. See the [renderer notes](../../docs/lighting-renderer.md) for platform limitations.

## Acknowledgements

The most important part! Inspiration and help has come from:

### Artwork

This is a fantastic piece of open source art:

https://pixelfrog-assets.itch.io/pixel-adventure-1
