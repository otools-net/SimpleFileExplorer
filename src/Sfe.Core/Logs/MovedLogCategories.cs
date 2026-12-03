namespace Otools.Net.Sfe.Core.Logs;

/// <summary>
/// The classes moved into another namespace (a subfolder of their folder): their old full name, the log category
/// a user's <c>Logging</c> keys may name, and the new one (<see cref="LegacyLogCategories"/>). Written by
/// <c>agents/tools/readability/move-to-folder.mjs</c> when it moves files, one line per class, never removed.
/// </summary>
internal static class MovedLogCategories
{
    /// <summary>Old full name to new full name.</summary>
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        // move-to-folder.mjs: entries below
        ["Otools.Net.Sfe.Api.Endpoints.ScheduledSyncRuns"] = "Otools.Net.Sfe.Api.Endpoints.SyncJobs.ScheduledSyncRuns",
        ["Otools.Net.Sfe.Api.Security.AccessTokenAudit"] = "Otools.Net.Sfe.Api.Security.BearerAccess.AccessTokenAudit",
        ["Otools.Net.Sfe.Api.Security.ExposureCheck"] = "Otools.Net.Sfe.Api.Security.ExposureChecks.ExposureCheck",
        ["Otools.Net.Sfe.Api.Security.FastSignIn"] = "Otools.Net.Sfe.Api.Security.SignInSteps.FastSignIn",
        ["Otools.Net.Sfe.Api.Security.PasswordResetRequests"] =
            "Otools.Net.Sfe.Api.Security.SignInSteps.PasswordResetRequests",
        ["Otools.Net.Sfe.Api.Security.UnannouncedProxy"] =
            "Otools.Net.Sfe.Api.Security.ExposureChecks.UnannouncedProxy",
        ["Otools.Net.Sfe.Core.Access.AccessTokens"] = "Otools.Net.Sfe.Core.Access.TokensAndLinks.AccessTokens",
        ["Otools.Net.Sfe.Core.Access.AccountRecovery"] = "Otools.Net.Sfe.Core.Access.Passwords.AccountRecovery",
        ["Otools.Net.Sfe.Core.Access.GeneratedSetupCode"] = "Otools.Net.Sfe.Core.Access.ServerSetup.GeneratedSetupCode",
        ["Otools.Net.Sfe.Core.Access.LocalUserDirectory"] = "Otools.Net.Sfe.Core.Access.SigningIn.LocalUserDirectory",
        ["Otools.Net.Sfe.Core.Access.MailResets"] = "Otools.Net.Sfe.Core.Access.Passwords.MailResets",
        ["Otools.Net.Sfe.Core.Access.SetupService"] = "Otools.Net.Sfe.Core.Access.ServerSetup.SetupService",
        ["Otools.Net.Sfe.Core.Access.SignInService"] = "Otools.Net.Sfe.Core.Access.SigningIn.SignInService",
        ["Otools.Net.Sfe.Core.Connections.ConnectionChanges"] =
            "Otools.Net.Sfe.Core.Connections.ItemChanges.ConnectionChanges",
        ["Otools.Net.Sfe.Core.Connections.ConnectionRuleService"] =
            "Otools.Net.Sfe.Core.Connections.Rules.ConnectionRuleService",
        ["Otools.Net.Sfe.Core.Connections.ConnectionSharing"] =
            "Otools.Net.Sfe.Core.Connections.Sharing.ConnectionSharing",
        ["Otools.Net.Sfe.Core.Connections.Indexing.ConnectionWatchers"] =
            "Otools.Net.Sfe.Core.Connections.Indexing.Following.ConnectionWatchers",
        ["Otools.Net.Sfe.Core.Connections.RemoteUploads"] = "Otools.Net.Sfe.Core.Connections.Uploading.RemoteUploads",
        ["Otools.Net.Sfe.Core.Files.Archives"] = "Otools.Net.Sfe.Core.Files.ZipArchives.Archives",
        ["Otools.Net.Sfe.Core.Files.Compression.ArchiveCatalogs"] =
            "Otools.Net.Sfe.Core.Files.Compression.Catalogs.ArchiveCatalogs",
        ["Otools.Net.Sfe.Core.Files.FileContent"] = "Otools.Net.Sfe.Core.Files.TextFiles.FileContent",
        ["Otools.Net.Sfe.Core.Files.FileJobs"] = "Otools.Net.Sfe.Core.Files.Jobs.FileJobs",
        ["Otools.Net.Sfe.Core.Files.FileOperations"] = "Otools.Net.Sfe.Core.Files.FileChanges.FileOperations",
        ["Otools.Net.Sfe.Core.Files.PathMoves"] = "Otools.Net.Sfe.Core.Files.MovedPaths.PathMoves",
        ["Otools.Net.Sfe.Core.Files.PreviousVersions"] = "Otools.Net.Sfe.Core.Files.TrashBin.PreviousVersions",
        ["Otools.Net.Sfe.Core.Files.Properties"] = "Otools.Net.Sfe.Core.Files.PropertyReads.Properties",
        ["Otools.Net.Sfe.Core.Files.PropertyJobs"] = "Otools.Net.Sfe.Core.Files.PropertyReads.PropertyJobs",
        ["Otools.Net.Sfe.Core.Files.Trash"] = "Otools.Net.Sfe.Core.Files.TrashBin.Trash",
        ["Otools.Net.Sfe.Core.Files.Uploads"] = "Otools.Net.Sfe.Core.Files.ChunkedUploads.Uploads",
        ["Otools.Net.Sfe.Core.Settings.SettingLayers"] = "Otools.Net.Sfe.Core.Settings.Levels.SettingLayers",
        ["Otools.Net.Sfe.Core.Settings.SettingRows"] = "Otools.Net.Sfe.Core.Settings.Levels.SettingRows",
        ["Otools.Net.Sfe.Core.Sync.SyncRunner"] = "Otools.Net.Sfe.Core.Sync.Runs.SyncRunner",
        ["Otools.Net.Sfe.Core.Transfers.LibraryTransferEndpoint"] =
            "Otools.Net.Sfe.Core.Transfers.LibrarySide.LibraryTransferEndpoint",
        ["Otools.Net.Sfe.Core.Transfers.TransferJobs"] = "Otools.Net.Sfe.Core.Transfers.Jobs.TransferJobs",
    };
}
