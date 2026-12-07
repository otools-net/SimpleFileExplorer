using Otools.Net.Sfe.Api.Endpoints.Activity;
using Otools.Net.Sfe.Api.Endpoints.Administration;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.ChangeFeed;
using Otools.Net.Sfe.Api.Endpoints.Collections;
using Otools.Net.Sfe.Api.Endpoints.ConnectionFiles;
using Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;
using Otools.Net.Sfe.Api.Endpoints.ConnectionWrites;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.FileNotes;
using Otools.Net.Sfe.Api.Endpoints.FileRating;
using Otools.Net.Sfe.Api.Endpoints.FileTagging;
using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Api.Endpoints.Installing;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Api.Endpoints.SyncJobs;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Api.Endpoints.Videos;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Api.Endpoints.Webhooks;

namespace Otools.Net.Sfe.Api.Endpoints;

/// <summary>Every group of routes of the API, mapped under <see cref="ApiRoutes.Base"/> by Program.cs.</summary>
public static class ApiEndpoints
{
    /// <summary>Maps every route of the API, area by area, in their order.</summary>
    public static RouteGroupBuilder MapApiEndpoints(this RouteGroupBuilder api)
    {
        api.MapSetupEndpoints();
        api.MapInstallationEndpoints();
        api.MapMigrationEndpoints();
        api.MapSessionEndpoints();
        api.MapAccessEndpoints();
        api.MapTokenEndpoints();
        api.MapFolderRuleEndpoints();
        api.MapTenantEndpoints();
        api.MapConfigEndpoints();
        api.MapBrandingEndpoints();
        api.MapLibraryEndpoints();
        api.MapScanEndpoints();
        api.MapTagEndpoints();
        api.MapTrickplayEndpoints();
        api.MapStreamingEndpoints();
        api.MapVideoEndpoints();
        api.MapMarkerEndpoints();
        api.MapTaskEndpoints();
        api.MapFileTrackingEndpoints();
        api.MapSimilarPictureEndpoints();
        api.MapEditorEndpoints();
        api.MapFileEndpoints();
        api.MapTransferEndpoints();
        api.MapSyncJobEndpoints();
        api.MapUploadEndpoints();
        api.MapArchiveEndpoints();
        api.MapPropertyEndpoints();
        api.MapFileDetailsEndpoints();
        api.MapStorageEndpoints();
        MapFileViewerEndpoints(api);
        api.MapChangeEndpoints();
        api.MapSettingsEndpoints();
        api.MapQuickLinkEndpoints();
        api.MapHomeFolderEndpoints();
        api.MapQuotaEndpoints();
        api.MapFolderOrderEndpoints();
        api.MapRecentFileEndpoints();
        MapMarkEndpoints(api);
        api.MapShareLinkEndpoints();
        api.MapPublicShareEndpoints();
        api.MapPublicShareAdminEndpoints();
        api.MapWebhookEndpoints();
        api.MapSharedEndpoints();
        api.MapSessionListEndpoints();
        api.MapSecondStepEndpoints();
        api.MapPasskeyEndpoints();
        api.MapOwnPasskeyEndpoints();
        api.MapOwnEmailEndpoints();
        api.MapAccountResetEndpoints();
        api.MapSystemEndpoints();
        api.MapLogEndpoints();
        api.MapKeepAliveEndpoints();
        api.MapHelpEndpoints();
        api.MapGettingStartedEndpoints();
        MapConnectionEndpoints(api);
        return api;
    }

    /// <summary>
    /// What accounts keep on files: favourites, playback, ratings, descriptions and collections; and the activity.
    /// </summary>
    private static void MapMarkEndpoints(RouteGroupBuilder api)
    {
        api.MapFavouriteEndpoints();
        api.MapPlaybackEndpoints();
        api.MapContinueEndpoints();
        api.MapRatingEndpoints();
        api.MapFileNoteEndpoints();
        api.MapActivityEndpoints();
        api.MapCollectionEndpoints();
    }

    /// <summary>The routes of what the viewer reads in files: texts, playlists, versions, books, archives.</summary>
    private static void MapFileViewerEndpoints(RouteGroupBuilder api)
    {
        api.MapTextEndpoints();
        api.MapPlaylistEndpoints();
        api.MapVersionEndpoints();
        api.MapEpubEndpoints();
        api.MapExploreEndpoints();
        api.MapFlashEndpoints();
    }

    private static void MapConnectionEndpoints(RouteGroupBuilder api)
    {
        api.MapConnectionProviderEndpoints();
        api.MapMailEndpoints();
        api.MapSingleSignOnSetupEndpoints();
        api.MapProxySignInSetupEndpoints();
        api.MapConnectionSignInEndpoints();
        api.MapConnectionEndpoints();
        api.MapConnectionFileEndpoints();
        api.MapConnectionPreviewEndpoints();
        api.MapConnectionWriteEndpoints();
        api.MapConnectionIndexEndpoints();
        api.MapConnectionSearchEndpoints();
        api.MapConnectionTagEndpoints();
        api.MapConnectionUploadEndpoints();
        api.MapConnectionArchiveEndpoints();
        api.MapConnectionFolderRuleEndpoints();
    }
}
