namespace GameOptimizer.Core;

/// <summary>Per-game profile rules. A game can use the Competitive or Chill preset without changing the global settings.</summary>
public static class GameProfileRules
{
    public const string Default = "Default";

    public static readonly string[] Choices = { Default, ProfilePresets.Competitive, ProfilePresets.Chill };

    /// <summary>Returns Default, Competitive or Chill.</summary>
    public static string CleanProfile(string? profile)
    {
        if (string.Equals(profile, ProfilePresets.Competitive, StringComparison.OrdinalIgnoreCase))
        {
            return ProfilePresets.Competitive;
        }

        if (string.Equals(profile, ProfilePresets.Chill, StringComparison.OrdinalIgnoreCase))
        {
            return ProfilePresets.Chill;
        }

        return Default;
    }

    /// <summary>Stores, changes or removes the profile for one game.</summary>
    public static void SetProfile(AppSettings settings, string game, string? profile)
    {
        var name = ProcessNameRules.Normalize(game);
        if (name == null || settings == null)
        {
            return;
        }

        var choice = CleanProfile(profile);
        settings.GameProfiles.RemoveAll(p => string.Equals(p.Game, name, StringComparison.OrdinalIgnoreCase));
        if (choice != Default)
        {
            settings.GameProfiles.Add(new GameProfile { Game = name, Profile = choice });
        }
    }

    /// <summary>Returns the profile choice saved for a game.</summary>
    public static string ProfileFor(AppSettings settings, string? game)
    {
        var entry = settings?.FindGameProfile(game);
        return entry == null ? Default : CleanProfile(entry.Profile);
    }

    /// <summary>
    /// Returns a copy of the settings that applies the game's saved profile (Competitive or Chill).
    /// The global settings are never changed. When the game has no profile, the copy equals the settings.
    /// </summary>
    public static AppSettings EffectiveForGame(AppSettings settings, string? game)
    {
        var effective = settings.Clone();
        var choice = ProfileFor(settings, game);
        if (choice == ProfilePresets.Competitive)
        {
            ProfilePresets.ApplyCompetitive(effective);
            effective.Profile = settings.Profile;
        }
        else if (choice == ProfilePresets.Chill)
        {
            ProfilePresets.ApplyChill(effective);
            effective.Profile = settings.Profile;
        }

        return effective;
    }
}
