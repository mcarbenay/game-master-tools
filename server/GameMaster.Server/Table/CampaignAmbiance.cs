using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Lights;
using GameMaster.Server.Ambiance.Scenes;

namespace GameMaster.Server.Table;

/// <summary>Turns a campaign into what the ambiance module knows: scenes and sounds.</summary>
public static class CampaignAmbiance
{
    /// <summary>
    /// The scenes of the session in their order, then what is offered in every session:
    /// the generic steps and the general ambiances.
    /// </summary>
    public static List<Scene> ScenesOf(CampaignContent content, string? sessionId)
    {
        Dictionary<string, CampaignContent.Ambiance> ambiances = content.Ambiances.ToDictionary(ambiance => ambiance.Id);
        string? session = content.Sessions.FirstOrDefault(session => session.Id == sessionId)?.Name;
        List<Scene> scenes = [];
        foreach (CampaignContent.Scene scene in content.Scenes
            .Where(scene => scene.SessionId is null || (session is not null && scene.SessionId == sessionId))
            .OrderBy(scene => scene.SessionId is null)
            .ThenBy(scene => scene.Position))
        {
            scenes.Add(ToScene(
                scene.Id, scene.Name, scene.SessionId is null ? null : session, ambiances.GetValueOrDefault(scene.AmbianceId ?? "")));
        }
        scenes.AddRange(content.Ambiances
            .Where(ambiance => ambiance.General)
            .Select(ambiance => ToScene(ambiance.Id, ambiance.Name, null, ambiance)));
        return scenes;
    }

    public static List<Sound> SoundsOf(CampaignContent content, Func<CampaignContent.Media, string> pathOf) =>
        [.. from media in content.Medias
            let category = CategoryOf(media.Kind)
            let path = pathOf(media)
            where category is not null && File.Exists(path)
            select new Sound(media.Id, media.Name, content.Campaign.Name, category.Value) { FilePath = path }];

    private static Scene ToScene(string id, string name, string? scenario, CampaignContent.Ambiance? ambiance)
    {
        if (ambiance is null)
            return new Scene(id, name, scenario, new SceneMusic(SceneMusicMode.Keep, null, 1f), [], [], Locked: true, KeepSound: true);

        (SceneMusicMode mode, string? sound) = ambiance.Music switch
        {
            { Mode: "jouer", MediaId: { } media } => (SceneMusicMode.Play, media),
            { Mode: "silence" } => (SceneMusicMode.Silence, null),
            _ => (SceneMusicMode.Keep, (string?)null),
        };
        return new Scene(
            id,
            name,
            scenario,
            new SceneMusic(mode, sound, Volume(ambiance.Music.Volume)),
            [.. ambiance.Backgrounds.DistinctBy(b => b.MediaId).Select(b => new SceneAmbience(b.MediaId, Volume(b.Volume)))],
            [.. ambiance.EffectIds.Distinct()],
            Locked: true,
            Light: ambiance.Light is { } light ? SceneLight.Of(light.Color, light.Power, light.Movement, light.Color2, light.Color3) : null);
    }

    private static float Volume(float percent) => Math.Clamp(percent / 100f, 0f, 1f);

    private static SoundCategory? CategoryOf(string kind) => kind switch
    {
        "musique" => SoundCategory.Music,
        "fond" => SoundCategory.Ambience,
        "effet" => SoundCategory.Effect,
        _ => null,
    };
}
