using GameMaster.Server.Ambiance.Settings;

namespace GameMaster.Server.Table;

public interface IMatch
{
    /// <summary>Changes with each action: a command given about an older step comes too late.</summary>
    int Step { get; }
}

/// <summary>The match of a board game. It is kept with the settings: a table that restarts finds it again.</summary>
public abstract class MatchTable<TMatch>(SettingsStore settings, TableService table)
    where TMatch : class, IMatch
{
    public event Action? Changed;

    /// <summary>Null unless the table plays this game.</summary>
    protected TMatch? Match => settings.Read(Find);

    protected abstract TMatch? Find(AppSettings settings);

    protected abstract void Keep(AppSettings settings, TMatch match);

    protected void Launch(string game, TMatch match)
    {
        table.LaunchBoardGame(game, s => Keep(s, match));
        Changed?.Invoke();
    }

    protected void Change(int step, Func<TMatch, TMatch> change)
    {
        bool changed = false;
        settings.Update(s =>
        {
            TMatch match = Find(s) ?? throw new CampaignException(Texts.Say($"La partie est finie."));
            // Pressed twice, or too late.
            if (match.Step != step)
                return;
            Keep(s, change(match));
            changed = true;
        });
        if (changed)
            Changed?.Invoke();
    }
}
