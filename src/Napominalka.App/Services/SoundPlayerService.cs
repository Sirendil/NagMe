using System.IO;
using System.Windows.Media;
using Napominalka.Core.Models;
using Napominalka.Core.Services;

namespace Napominalka.App.Services;

public sealed class SoundPlayerService : IDisposable
{
    private readonly MediaPlayer _player = new();

    public void PlayReminderSound(
        string soundsDirectory,
        AppSettings settings,
        BuiltInSound? soundOverride = null,
        string? customPathOverride = null)
    {
        var sound = soundOverride ?? settings.DefaultSound;
        var customPath = !string.IsNullOrWhiteSpace(customPathOverride)
            ? customPathOverride
            : settings.CustomSoundPath;

        PreviewSound(soundsDirectory, sound, customPath, settings.SoundVolume);
    }

    public void PreviewSound(string soundsDirectory, BuiltInSound sound, string? customPath, double volume)
    {
        if (sound == BuiltInSound.None || volume <= 0.001)
            return;

        try
        {
            SoundSynthesizer.EnsureBuiltInSounds(soundsDirectory);
            var filePath = SoundSynthesizer.GetSoundFilePath(soundsDirectory, sound, customPath);
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return;

            _player.Stop();
            _player.Open(new Uri(filePath, UriKind.Absolute));
            _player.Volume = Math.Clamp(volume, 0.0, 1.0);
            _player.Play();
        }
        catch
        {
            try
            {
                System.Media.SystemSounds.Asterisk.Play();
            }
            catch
            {
                // Ignore audio playback errors
            }
        }
    }

    public void Dispose()
    {
        try
        {
            _player.Stop();
            _player.Close();
        }
        catch
        {
            // Ignore cleanup errors
        }
    }
}
