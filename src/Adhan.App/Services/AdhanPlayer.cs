using Windows.Media.Core;
using Windows.Media.Playback;

namespace Adhan.App.Services;

public static class AdhanPlayer
{
    private static MediaPlayer? _player;

    /// <summary>Starts playback of a local audio file. False when there is nothing to play.</summary>
    public static bool Play(string? path, double volume)
    {
        Stop();
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;

        try
        {
            _player = new MediaPlayer
            {
                AudioCategory = MediaPlayerAudioCategory.Alerts,
                Volume = Math.Clamp(volume, 0, 1),
                Source = MediaSource.CreateFromUri(new Uri(path)),
            };
            _player.MediaFailed += (_, e) =>
            {
                Log.Write(new InvalidOperationException($"Playback failed: {e.Error} {e.ErrorMessage}"));
                Notifier.Show(AppState.Text["PlaybackFailed"], Path.GetFileName(path), silent: false);
            };
            _player.Play();
            return true;
        }
        catch (Exception e)
        {
            Log.Write(e);
            return false;
        }
    }

    public static void Stop()
    {
        _player?.Dispose();
        _player = null;
    }
}
