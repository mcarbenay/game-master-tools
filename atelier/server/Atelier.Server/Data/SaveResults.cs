namespace Atelier.Server.Data;

public static class SaveResults
{
    /// <summary>409 carries the newer document, so that the person can choose between the two.</summary>
    public static IResult ToHttp<T>(this SaveResult<T> result)
        where T : VersionedDocument => result.Outcome switch
        {
            SaveOutcome.Saved => Results.Ok(result.Current),
            SaveOutcome.Outdated => Results.Conflict(result.Current),
            _ => Results.NotFound(),
        };
}
