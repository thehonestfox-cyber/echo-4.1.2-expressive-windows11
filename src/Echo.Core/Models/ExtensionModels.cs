namespace Echo.Core.Models;

public enum ExtensionType { Music, Tracker, Lyrics, Misc }

/// <summary>Mirror of common/models/Metadata.kt. The Windows loader reads the
/// .echoext.json form of this record (ClassName = entry-point id).</summary>
public sealed record ExtensionMetadata
{
    public required string ClassName { get; init; }
    public required string Path { get; init; }
    public string ImportType { get; init; } = "File";
    public ExtensionType Type { get; init; } = ExtensionType.Music;
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public string Description { get; init; } = "";
    public string Author { get; init; } = "";
    public string? AuthorUrl { get; init; }
    public string? Icon { get; init; }
    public string? RepoUrl { get; init; }
    public string? UpdateUrl { get; init; }
    public bool IsEnabled { get; init; } = true;
}

public sealed record ExtensionUser(string Id, string Name, string? Cover = null);

/// <summary>Mirror of common/settings/SettingItem.kt family (F31).</summary>
public abstract record SettingItem(string Key, string Title, string? Summary = null);

public sealed record SettingSwitchItem(string Key, string Title, bool Default, string? Summary = null)
    : SettingItem(Key, Title, Summary);

public sealed record SettingSliderItem(string Key, string Title, double Min, double Max, double Default, string? Summary = null)
    : SettingItem(Key, Title, Summary);

public sealed record SettingTextInputItem(string Key, string Title, string Default = "", string? Summary = null)
    : SettingItem(Key, Title, Summary);

public sealed record SettingListItem(string Key, string Title, IReadOnlyList<string> Entries,
    IReadOnlyList<string> EntryValues, string Default, string? Summary = null)
    : SettingItem(Key, Title, Summary);

public sealed record SettingMultipleChoiceItem(string Key, string Title,
    IReadOnlyList<string> Entries, IReadOnlyList<string> EntryValues,
    IReadOnlyList<string> Default, string? Summary = null)
    : SettingItem(Key, Title, Summary);

public sealed record SettingOnClickItem(string Key, string Title, string? Summary = null)
    : SettingItem(Key, Title, Summary);

public sealed record SettingCategoryItem(string Title, IReadOnlyList<SettingItem> Children)
    : SettingItem("", Title);
