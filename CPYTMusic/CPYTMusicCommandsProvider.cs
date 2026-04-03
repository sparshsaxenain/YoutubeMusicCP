using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace CPYTMusic;

public partial class CPYTMusicCommandsProvider : CommandProvider
{
    private const string IconPath = "Assets\\icons8-youtube-music-100.png";
    private readonly ICommandItem[] _commands;

    public CPYTMusicCommandsProvider()
    {
        DisplayName = "YouTube Music Search";
        Icon = IconHelpers.FromRelativePath(IconPath);
        _commands =
        [
            new CommandItem(new YouTubeMusicSearchPage())
            {
                Title = DisplayName,
                Subtitle = "Live search suggestions for songs, artists, albums, and playlists on music.youtube.com",
            },
        ];
    }

    public override ICommandItem[] TopLevelCommands()
    {
        return _commands;
    }
}
