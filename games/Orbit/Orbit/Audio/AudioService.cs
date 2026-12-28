using System;
using Plugin.Maui.Audio;

namespace Orbit.Audio;

public class AudioService
{
    readonly IDictionary<string, IAudioPlayer> players = new Dictionary<string, IAudioPlayer>();
    private readonly IAudioManager audioManager;
    private readonly IFileSystem fileSystem;

    public AudioService(
        IAudioManager audioManager,
        IFileSystem fileSystem)
    {
        this.audioManager = audioManager;
        this.fileSystem = fileSystem;
    }

    public async Task Play(string audioItem, bool loop)
    {
        if (!players.TryGetValue(audioItem, out var audioPlayer))
        {
            audioPlayer = audioManager.CreatePlayer(await fileSystem.OpenAppPackageFileAsync(audioItem));

            players[audioItem] = audioPlayer;

            audioPlayer.Volume = 0.3;

            audioPlayer.Loop = loop;
        }

        if (!audioPlayer.IsPlaying)
        {
            audioPlayer.Play();
        }
    }

#if IOS || MACCATALYST
    private Task pulsePlayback = Task.CompletedTask;
    private IAudioPlayer pulse;
#endif

    public void PlayPulse()
    {
#if IOS || MACCATALYST
        // Restarting a still-playing effect can block the display callback.
        // This player belongs exclusively to one worker at a time. Drop stale
        // requests instead of queuing a burst of sounds if playback stalls.
        if (!pulsePlayback.IsCompleted)
        {
            return;
        }

        pulsePlayback = Task.Run(async () =>
        {
            try
            {
                if (pulse == null)
                {
                    using var stream = await fileSystem.OpenAppPackageFileAsync(AudioItem.SoundEffect.Pulse);
                    pulse = audioManager.CreatePlayer(stream);
                    pulse.Volume = 0.3;
                }
                if (pulse.IsPlaying)
                {
                    pulse.Stop();
                }
                pulse.Play();
            }
            catch (Exception error)
            {
                Console.WriteLine($"Pulse playback failed: {error.Message}");
            }
        });
#else
        Stop(AudioItem.SoundEffect.Pulse);
        _ = Play(AudioItem.SoundEffect.Pulse, false);
#endif
    }

    public void Stop(string audioItem)
    {
        if (players.TryGetValue(audioItem, out var audioPlayer))
        {
            if (audioPlayer.IsPlaying)
            {
                audioPlayer.Stop();
            }
        }
    }
}