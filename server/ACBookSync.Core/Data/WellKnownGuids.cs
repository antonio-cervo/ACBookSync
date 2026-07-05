namespace ACBookSync.Core.Data;

/// <summary>
/// Guid fissi e noti delle 3 cartelle radice canoniche. Ogni browser mappa le proprie
/// radici native (bookmarks bar / other / mobile per Chrome, toolbar / menu / unfiled / mobile
/// per Firefox) su queste 3 radici condivise lato server.
/// </summary>
public static class WellKnownGuids
{
    public static readonly Guid Toolbar = new("00000000-0000-0000-0000-000000000001");
    public static readonly Guid Other = new("00000000-0000-0000-0000-000000000002");
    public static readonly Guid Mobile = new("00000000-0000-0000-0000-000000000003");

    public static IReadOnlyList<Guid> All { get; } = new[] { Toolbar, Other, Mobile };
}
