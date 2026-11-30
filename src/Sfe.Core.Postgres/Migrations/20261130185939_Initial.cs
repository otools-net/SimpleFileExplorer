using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Otools.Net.Sfe.Core.Data;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Otools.Net.Sfe.Core.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sfe");

            // SFE's collations, before the columns using them (both contexts may share a database: IF NOT EXISTS).
            migrationBuilder.Sql(PostgresCollations.CreateSql());

            migrationBuilder.CreateTable(
                name: "Directories",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ParentId = table.Column<int>(type: "integer", nullable: true),
                    FullName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_path"),
                    Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_nocase"),
                    LastWriteTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastAccessTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    RegisterTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Directories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Directories_Directories_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "sfe",
                        principalTable: "Directories",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "MissingFiles",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FullName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_path"),
                    Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_nocase"),
                    Extension = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_nocase"),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    Sha1 = table.Column<string>(type: "character varying(40)", unicode: false, maxLength: 40, nullable: true),
                    LastWriteTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    RegisterTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    MissingSince = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MissingFiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RemoteDirectories",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ConnectionId = table.Column<int>(type: "integer", nullable: false),
                    ParentId = table.Column<long>(type: "bigint", nullable: true),
                    ProviderId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FullName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "C"),
                    DisplayPath = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    NameKey = table.Column<string>(type: "character varying(400)", unicode: false, maxLength: 400, nullable: true, collation: "C"),
                    LastWriteTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Listed = table.Column<bool>(type: "boolean", nullable: false),
                    Pending = table.Column<bool>(type: "boolean", nullable: false),
                    Pass = table.Column<int>(type: "integer", nullable: false),
                    Removed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RemoteDirectories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RemoteDirectories_RemoteDirectories_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "sfe",
                        principalTable: "RemoteDirectories",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "RemoteIndexes",
                schema: "sfe",
                columns: table => new
                {
                    ConnectionId = table.Column<int>(type: "integer", nullable: false),
                    RootPath = table.Column<string>(type: "text", nullable: false),
                    AccountKey = table.Column<string>(type: "character varying(64)", unicode: false, maxLength: 64, nullable: true),
                    Phase = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    Pass = table.Column<int>(type: "integer", nullable: false),
                    ChangeCursor = table.Column<string>(type: "text", nullable: true),
                    CursorTaken = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    WalkFolderId = table.Column<long>(type: "bigint", nullable: true),
                    WalkCursor = table.Column<string>(type: "text", nullable: true),
                    ListingStarted = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastSync = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Files = table.Column<long>(type: "bigint", nullable: false),
                    Folders = table.Column<long>(type: "bigint", nullable: false),
                    TooLong = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RemoteIndexes", x => x.ConnectionId);
                });

            migrationBuilder.CreateTable(
                name: "SyncJobs",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SourceConnectionId = table.Column<int>(type: "integer", nullable: true),
                    SourcePath = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    TargetConnectionId = table.Column<int>(type: "integer", nullable: true),
                    TargetPath = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    Mode = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    ForGoodAllowed = table.Column<bool>(type: "boolean", nullable: false),
                    Exclusions = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    DeleteLimitPercent = table.Column<int>(type: "integer", nullable: true),
                    DeleteLimitCount = table.Column<int>(type: "integer", nullable: true),
                    LastSourceFiles = table.Column<long>(type: "bigint", nullable: true),
                    OwnerId = table.Column<int>(type: "integer", nullable: false),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Updated = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastRun = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastSummary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncJobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TagDefinitions",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "sfe_nocase"),
                    Shorthand = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, collation: "sfe_nocase"),
                    Color = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: true),
                    IsCategory = table.Column<bool>(type: "boolean", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false),
                    DisambiguationId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagDefinitions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TagDefinitions_TagDefinitions_DisambiguationId",
                        column: x => x.DisambiguationId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TaskRuns",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Task = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    Trigger = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    ScheduleId = table.Column<int>(type: "integer", nullable: true),
                    Started = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Finished = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Outcome = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    Summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Log = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TaskSchedules",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Task = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    JobId = table.Column<int>(type: "integer", nullable: true),
                    Kind = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    Start = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    IntervalMinutes = table.Column<int>(type: "integer", nullable: false),
                    Days = table.Column<int>(type: "integer", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    Updated = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastRun = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskSchedules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TrashEntries",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Path = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    IsFolder = table.Column<bool>(type: "boolean", nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: true),
                    Files = table.Column<int>(type: "integer", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DeletedById = table.Column<int>(type: "integer", nullable: true),
                    DeletedBy = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Location = table.Column<string>(type: "character varying(16)", unicode: false, maxLength: 16, nullable: false),
                    Folder = table.Column<string>(type: "character varying(32)", unicode: false, maxLength: 32, nullable: false),
                    Rules = table.Column<string>(type: "text", nullable: true),
                    DefaultTags = table.Column<string>(type: "text", nullable: true),
                    Kind = table.Column<string>(type: "character varying(24)", unicode: false, maxLength: 24, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrashEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Files",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DirectoryId = table.Column<int>(type: "integer", nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    Extension = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_nocase"),
                    Sha1 = table.Column<string>(type: "character varying(40)", unicode: false, maxLength: 40, nullable: true),
                    Width = table.Column<int>(type: "integer", nullable: true),
                    Height = table.Column<int>(type: "integer", nullable: true),
                    Duration = table.Column<double>(type: "double precision", nullable: true),
                    Pixels = table.Column<long>(type: "bigint", nullable: true, computedColumnSql: "CAST(\"Width\" AS bigint) * \"Height\"", stored: true),
                    FullName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_path"),
                    Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_nocase"),
                    LastWriteTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastAccessTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    RegisterTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Files", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Files_Directories_DirectoryId",
                        column: x => x.DirectoryId,
                        principalSchema: "sfe",
                        principalTable: "Directories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RemoteFiles",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ConnectionId = table.Column<int>(type: "integer", nullable: false),
                    DirectoryId = table.Column<long>(type: "bigint", nullable: false),
                    ProviderId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    FullName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "C"),
                    DisplayPath = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_nocase"),
                    Extension = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_nocase"),
                    NameKey = table.Column<string>(type: "character varying(400)", unicode: false, maxLength: 400, nullable: true, collation: "C"),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    LastWriteTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(128)", unicode: false, maxLength: 128, nullable: true),
                    Downloadable = table.Column<bool>(type: "boolean", nullable: false),
                    Width = table.Column<int>(type: "integer", nullable: true),
                    Height = table.Column<int>(type: "integer", nullable: true),
                    Duration = table.Column<double>(type: "double precision", nullable: true),
                    Pixels = table.Column<long>(type: "bigint", nullable: true, computedColumnSql: "CAST(\"Width\" AS bigint) * \"Height\"", stored: true),
                    Pass = table.Column<int>(type: "integer", nullable: false),
                    Removed = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RemoteFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RemoteFiles_RemoteDirectories_DirectoryId",
                        column: x => x.DirectoryId,
                        principalSchema: "sfe",
                        principalTable: "RemoteDirectories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SyncRecords",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    JobId = table.Column<int>(type: "integer", nullable: false),
                    Folder = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    SourceSize = table.Column<long>(type: "bigint", nullable: false),
                    SourceModified = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    SourceHash = table.Column<string>(type: "character varying(128)", unicode: false, maxLength: 128, nullable: true),
                    TargetSize = table.Column<long>(type: "bigint", nullable: false),
                    TargetModified = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    TargetHash = table.Column<string>(type: "character varying(128)", unicode: false, maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SyncRecords_SyncJobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "sfe",
                        principalTable: "SyncJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FolderDefaultTags",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Path = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false, collation: "sfe_path"),
                    TagId = table.Column<int>(type: "integer", nullable: false),
                    Created = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FolderDefaultTags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FolderDefaultTags_TagDefinitions_TagId",
                        column: x => x.TagId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MissingFileTags",
                schema: "sfe",
                columns: table => new
                {
                    MissingFileId = table.Column<int>(type: "integer", nullable: false),
                    TagId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MissingFileTags", x => new { x.MissingFileId, x.TagId });
                    table.ForeignKey(
                        name: "FK_MissingFileTags_MissingFiles_MissingFileId",
                        column: x => x.MissingFileId,
                        principalSchema: "sfe",
                        principalTable: "MissingFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MissingFileTags_TagDefinitions_TagId",
                        column: x => x.TagId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TagActivity",
                schema: "sfe",
                columns: table => new
                {
                    TagId = table.Column<int>(type: "integer", nullable: false),
                    LastSearchedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastViewedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagActivity", x => x.TagId);
                    table.ForeignKey(
                        name: "FK_TagActivity_TagDefinitions_TagId",
                        column: x => x.TagId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TagAliases",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TagId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, collation: "sfe_nocase")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagAliases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TagAliases_TagDefinitions_TagId",
                        column: x => x.TagId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TagParents",
                schema: "sfe",
                columns: table => new
                {
                    ParentId = table.Column<int>(type: "integer", nullable: false),
                    ChildId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagParents", x => new { x.ParentId, x.ChildId });
                    table.ForeignKey(
                        name: "FK_TagParents_TagDefinitions_ChildId",
                        column: x => x.ChildId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TagParents_TagDefinitions_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TrashTags",
                schema: "sfe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TrashEntryId = table.Column<int>(type: "integer", nullable: false),
                    Path = table.Column<string>(type: "text", nullable: false),
                    TagId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrashTags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrashTags_TagDefinitions_TagId",
                        column: x => x.TagId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TrashTags_TrashEntries_TrashEntryId",
                        column: x => x.TrashEntryId,
                        principalSchema: "sfe",
                        principalTable: "TrashEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FileTags",
                schema: "sfe",
                columns: table => new
                {
                    FileId = table.Column<int>(type: "integer", nullable: false),
                    TagId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FileTags", x => new { x.FileId, x.TagId });
                    table.ForeignKey(
                        name: "FK_FileTags_Files_FileId",
                        column: x => x.FileId,
                        principalSchema: "sfe",
                        principalTable: "Files",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FileTags_TagDefinitions_TagId",
                        column: x => x.TagId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RemoteFileTags",
                schema: "sfe",
                columns: table => new
                {
                    FileId = table.Column<long>(type: "bigint", nullable: false),
                    TagId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RemoteFileTags", x => new { x.FileId, x.TagId });
                    table.ForeignKey(
                        name: "FK_RemoteFileTags_RemoteFiles_FileId",
                        column: x => x.FileId,
                        principalSchema: "sfe",
                        principalTable: "RemoteFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RemoteFileTags_TagDefinitions_TagId",
                        column: x => x.TagId,
                        principalSchema: "sfe",
                        principalTable: "TagDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "sfe",
                table: "TagDefinitions",
                columns: new[] { "Id", "Color", "DisambiguationId", "IsCategory", "IsHidden", "Name", "Shorthand" },
                values: new object[,]
                {
                    { 1, "red", null, false, true, "Archived", null },
                    { 2, "yellow", null, false, false, "Favorite", null },
                    { 3, null, null, true, false, "Meta Tags", null }
                });

            migrationBuilder.InsertData(
                schema: "sfe",
                table: "TagAliases",
                columns: new[] { "Id", "Name", "TagId" },
                values: new object[,]
                {
                    { 1, "Archive", 1 },
                    { 2, "Favorited", 2 },
                    { 3, "Favorites", 2 },
                    { 4, "Meta", 3 },
                    { 5, "Meta Tag", 3 }
                });

            migrationBuilder.InsertData(
                schema: "sfe",
                table: "TagParents",
                columns: new[] { "ChildId", "ParentId" },
                values: new object[,]
                {
                    { 1, 3 },
                    { 2, 3 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Directories_FullName",
                schema: "sfe",
                table: "Directories",
                column: "FullName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Directories_Name",
                schema: "sfe",
                table: "Directories",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Directories_ParentId",
                schema: "sfe",
                table: "Directories",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_Files_DirectoryId",
                schema: "sfe",
                table: "Files",
                column: "DirectoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Duration",
                schema: "sfe",
                table: "Files",
                column: "Duration");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Extension",
                schema: "sfe",
                table: "Files",
                column: "Extension");

            migrationBuilder.CreateIndex(
                name: "IX_Files_FullName",
                schema: "sfe",
                table: "Files",
                column: "FullName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Files_LastWriteTime",
                schema: "sfe",
                table: "Files",
                column: "LastWriteTime");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Name",
                schema: "sfe",
                table: "Files",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Pixels",
                schema: "sfe",
                table: "Files",
                column: "Pixels");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Sha1",
                schema: "sfe",
                table: "Files",
                column: "Sha1");

            migrationBuilder.CreateIndex(
                name: "IX_Files_Size_Sha1",
                schema: "sfe",
                table: "Files",
                columns: new[] { "Size", "Sha1" });

            migrationBuilder.CreateIndex(
                name: "IX_FileTags_TagId",
                schema: "sfe",
                table: "FileTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_FolderDefaultTags_Path_TagId",
                schema: "sfe",
                table: "FolderDefaultTags",
                columns: new[] { "Path", "TagId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FolderDefaultTags_TagId",
                schema: "sfe",
                table: "FolderDefaultTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_MissingFiles_FullName",
                schema: "sfe",
                table: "MissingFiles",
                column: "FullName");

            migrationBuilder.CreateIndex(
                name: "IX_MissingFiles_MissingSince",
                schema: "sfe",
                table: "MissingFiles",
                column: "MissingSince");

            migrationBuilder.CreateIndex(
                name: "IX_MissingFileTags_TagId",
                schema: "sfe",
                table: "MissingFileTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_RemoteDirectories_ConnectionId_FullName",
                schema: "sfe",
                table: "RemoteDirectories",
                columns: new[] { "ConnectionId", "FullName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RemoteDirectories_ConnectionId_ParentId_NameKey_FullName_Re~",
                schema: "sfe",
                table: "RemoteDirectories",
                columns: new[] { "ConnectionId", "ParentId", "NameKey", "FullName", "Removed" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteDirectories_ConnectionId_Pending",
                schema: "sfe",
                table: "RemoteDirectories",
                columns: new[] { "ConnectionId", "Pending" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteDirectories_ConnectionId_ProviderId",
                schema: "sfe",
                table: "RemoteDirectories",
                columns: new[] { "ConnectionId", "ProviderId" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteDirectories_ConnectionId_Removed",
                schema: "sfe",
                table: "RemoteDirectories",
                columns: new[] { "ConnectionId", "Removed" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteDirectories_ParentId",
                schema: "sfe",
                table: "RemoteDirectories",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_DirectoryId",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "DirectoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_DirectoryId_Extension_NameKey_Full~",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "DirectoryId", "Extension", "NameKey", "FullName" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_DirectoryId_LastWriteTime_NameKey_~",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "DirectoryId", "LastWriteTime", "NameKey", "FullName" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_DirectoryId_NameKey_FullName_Remov~",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "DirectoryId", "NameKey", "FullName", "Removed" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_DirectoryId_Size_NameKey_FullName",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "DirectoryId", "Size", "NameKey", "FullName" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_Duration",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "Duration" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_Extension",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "Extension" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_FullName",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "FullName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_LastWriteTime",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "LastWriteTime" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_Name",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_NameKey_FullName",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "NameKey", "FullName" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_Pixels",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "Pixels" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_ProviderId",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "ProviderId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_Removed",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "Removed" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_ConnectionId_Size",
                schema: "sfe",
                table: "RemoteFiles",
                columns: new[] { "ConnectionId", "Size" });

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFiles_DirectoryId",
                schema: "sfe",
                table: "RemoteFiles",
                column: "DirectoryId");

            migrationBuilder.CreateIndex(
                name: "IX_RemoteFileTags_TagId",
                schema: "sfe",
                table: "RemoteFileTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_SyncRecords_JobId_Folder",
                schema: "sfe",
                table: "SyncRecords",
                columns: new[] { "JobId", "Folder" });

            migrationBuilder.CreateIndex(
                name: "IX_TagActivity_LastSearchedAt",
                schema: "sfe",
                table: "TagActivity",
                column: "LastSearchedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TagActivity_LastViewedAt",
                schema: "sfe",
                table: "TagActivity",
                column: "LastViewedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TagAliases_Name",
                schema: "sfe",
                table: "TagAliases",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_TagAliases_TagId",
                schema: "sfe",
                table: "TagAliases",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_TagDefinitions_DisambiguationId",
                schema: "sfe",
                table: "TagDefinitions",
                column: "DisambiguationId");

            migrationBuilder.CreateIndex(
                name: "IX_TagDefinitions_Name",
                schema: "sfe",
                table: "TagDefinitions",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_TagParents_ChildId",
                schema: "sfe",
                table: "TagParents",
                column: "ChildId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskRuns_Started",
                schema: "sfe",
                table: "TaskRuns",
                column: "Started");

            migrationBuilder.CreateIndex(
                name: "IX_TaskRuns_Task_Id",
                schema: "sfe",
                table: "TaskRuns",
                columns: new[] { "Task", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_TrashEntries_DeletedAt",
                schema: "sfe",
                table: "TrashEntries",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_TrashTags_TagId",
                schema: "sfe",
                table: "TrashTags",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_TrashTags_TrashEntryId",
                schema: "sfe",
                table: "TrashTags",
                column: "TrashEntryId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FileTags",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "FolderDefaultTags",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "MissingFileTags",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "RemoteFileTags",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "RemoteIndexes",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "SyncRecords",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TagActivity",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TagAliases",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TagParents",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TaskRuns",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TaskSchedules",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TrashTags",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "Files",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "MissingFiles",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "RemoteFiles",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "SyncJobs",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TagDefinitions",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "TrashEntries",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "Directories",
                schema: "sfe");

            migrationBuilder.DropTable(
                name: "RemoteDirectories",
                schema: "sfe");
        }
    }
}
