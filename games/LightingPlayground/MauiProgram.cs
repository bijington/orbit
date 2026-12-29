using Orbit.Engine;

namespace LightingPlayground;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<App>().UseOrbitEngine();
        builder.Services.AddTransient<PlaygroundScene>();
        builder.Services.AddTransient<PlaygroundPage>();
        return builder.Build();
    }
}

public class App(IServiceProvider services) : Application
{
    protected override Window CreateWindow(IActivationState activationState) => new(services.GetRequiredService<PlaygroundPage>());
}

#if IOS || MACCATALYST
[Foundation.Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate { }
#endif
