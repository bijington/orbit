using Orbit.Audio;
using Orbit.Engine;
using Orbit.Scenes;

namespace Orbit;

public partial class MainPage : ContentPage
{
    private readonly IGameSceneManager gameSceneManager;
    private readonly UserInputManager userInputManager;
    private readonly AudioService audioService;
    private readonly IDeviceDisplay deviceDisplay;
    private readonly SettingsManager settingsManager;
    private readonly StatisticsManager statisticsManager;

    public MainPage(
        IGameSceneManager gameSceneManager,
        UserInputManager userInputManager,
        AudioService audioService,
        IDeviceDisplay deviceDisplay,
        SettingsManager settingsManager,
        StatisticsManager statisticsManager)
    {
        InitializeComponent();
#if ORBIT_SKIA
        GameView.WorldRendererFactory = info => new SkiaWorldRenderer(info);
#endif

        this.gameSceneManager = gameSceneManager;
        if (gameSceneManager is GameSceneManager engine)
        {
            engine.FrameRate = 120;
        }
        this.userInputManager = userInputManager;
        this.audioService = audioService;
        this.deviceDisplay = deviceDisplay;
        this.settingsManager = settingsManager;
        this.statisticsManager = statisticsManager;
        GameView.SizeChanged += (_, _) => ResizeWorld();
        gameSceneManager.StateChanged += OnGameSceneManagerStateChanged;
        gameSceneManager.LoadScene<HomeScene>(GameView);
    }

    private async void OnGameSceneManagerStateChanged(object sender, GameStateChangedEventArgs e)
    {
        this.deviceDisplay.KeepScreenOn = false;

        switch (e.State)
        {
            case GameState.Loaded:
                if (activeScene != null)
                {
                    activeScene.HudChanged -= HudView.Invalidate;
                }
                activeScene = (OrbitalScene)GameView.Scene;
                activeScene.Lighting.Enabled = LightingSwitch.IsToggled;
                HudView.Drawable = activeScene.Hud;
                activeScene.HudChanged += HudView.Invalidate;
                HudView.Invalidate();
                ResizeWorld();
                Pause.IsVisible = false;
                PauseMenu.IsVisible = false;
                GameOverMenu.IsVisible = false;
                Play.IsVisible = true;
                TitleLabel.IsVisible = true;

                this.audioService.Stop(AudioItem.Music.Main);
                await this.audioService.Play(AudioItem.Music.HomeBackground, true);
                break;

            case GameState.Started:
                activeScene.ResetTiming();
                this.deviceDisplay.KeepScreenOn = true;

                await Task.WhenAll(
                    Play.ScaleToAsync(0, 250, Easing.SinOut),
                    TitleLabel.FadeToAsync(0, 500, Easing.SinOut));

                Pause.IsVisible = true;
                PauseMenu.IsVisible = false;
                GameOverMenu.IsVisible = false;
                Play.IsVisible = false;
                TitleLabel.IsVisible = false;

                Play.Scale = 1;
                TitleLabel.Opacity = 1;

                this.audioService.Stop(AudioItem.Music.HomeBackground);
                await this.audioService.Play(AudioItem.Music.Main, true);
                break;

            case GameState.Paused:
                PauseMenu.IsVisible = true;
                TitleLabel.IsVisible = false;

                this.audioService.Stop(AudioItem.Music.Main);
                await this.audioService.Play(AudioItem.Music.HomeBackground, true);
                break;

            case GameState.GameOver:
                GameOverMenu.IsVisible = true;
                TitleLabel.IsVisible = false;

                ScoreLabel.Text = statisticsManager.Score.ToString();

                this.audioService.Stop(AudioItem.Music.Main);
                await this.audioService.Play(AudioItem.Music.HomeBackground, true);
                break;

            default:
                break;
        }
    }

    void OnGameViewEndInteraction(object sender, TouchEventArgs e)
    {
        userInputManager.FinishTouch();
    }

    void OnGameViewStartInteraction(object sender, TouchEventArgs e)
    {
        userInputManager.HandleTouch(e.Touches.First().X, GameView.Width);
    }

    void OnPauseButtonClicked(object sender, EventArgs e)
    {
        if (gameSceneManager.State == GameState.Paused)
        {
            gameSceneManager.Start();
        }
        else
        {
            gameSceneManager.Pause();
        }
    }

    void OnPlayButtonClicked(object sender, EventArgs e)
    {
        statisticsManager.RegisterScore(-statisticsManager.Score);
        gameSceneManager.LoadScene<MainScene>(GameView);

        gameSceneManager.Start();
    }

    void OnSlowDownButtonPressed(object sender, EventArgs e)
    {
        userInputManager.SetTouchMode(TouchMode.SlowDown);
    }

    void OnSlowDownButtonReleased(object sender, EventArgs e)
    {
        userInputManager.SetTouchMode(TouchMode.None);
    }

    void OnSpeedUpButtonPressed(object sender, EventArgs e)
    {
        userInputManager.SetTouchMode(TouchMode.SpeedUp);
    }

    void OnSpeedUpButtonReleased(object sender, EventArgs e)
    {
        userInputManager.SetTouchMode(TouchMode.None);
    }

    void OnResumeButtonClicked(object sender, EventArgs e)
    {
        gameSceneManager.Start();
    }

    void OnQuitButtonClicked(object sender, EventArgs e)
    {
        gameSceneManager.LoadScene<HomeScene>(GameView);
    }

    private OrbitalScene activeScene;

    private void ResizeWorld()
    {
        if (activeScene == null || GameView.Width <= 0 || GameView.Height <= 0)
        {
            return;
        }

        // Keep the CPU lighting pass bounded without changing the window aspect ratio.
        var pixelBudget = Environment.GetEnvironmentVariable("ORBIT_HIGH_DETAIL") == "1" ? 786432d : 307200d;
        var scale = Math.Min(1, Math.Sqrt(pixelBudget / (GameView.Width * GameView.Height)));
        activeScene.Lighting.LogicalSize = new SizeF(
            (float)Math.Ceiling(GameView.Width * scale),
            (float)Math.Ceiling(GameView.Height * scale));
        GameView.Invalidate();
    }

    void OnLightingToggled(object sender, ToggledEventArgs e)
    {
        if (activeScene != null)
        {
            activeScene.Lighting.Enabled = e.Value;
            GameView.Invalidate();
        }
    }

    void OnDebugSwitchToggled(object sender, ToggledEventArgs e)
    {
        settingsManager.ShowDebug = e.Value;
    }

    void OnShowButtonsSwitchToggled(object sender, ToggledEventArgs e)
    {
        userInputManager.SetInputMode(e.Value ? UserInputMode.Buttons : UserInputMode.TouchOnScreen);

        settingsManager.ShowControls = e.Value;

        ButtonPanel.IsVisible = e.Value;
    }
}
