using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Otools.Net.Sfe.Core.Data.Migrations
{
    /// <summary>
    /// File fingerprints of before 2.0 (version 1: the SHA-1 of the first megabyte, no <c>2:</c> prefix) are cleared:
    /// scans make them again in version 2 (<see cref="Indexing.FileFingerprint"/>). SQLite does the same at each start
    /// (<c>OldFingerprints</c>). Missing files keep theirs (their files are gone): relinking leaves them out.
    /// </summary>
    public partial class FingerprintsV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // In batches, so that a large index doesn't hold one huge update.
            migrationBuilder.Sql(
                """
                WHILE 1 = 1
                BEGIN
                    UPDATE TOP (50000) [SFE].[Files] SET [Sha1] = NULL
                    WHERE [Sha1] IS NOT NULL AND LEFT([Sha1], 2) <> '2:';
                    IF @@ROWCOUNT = 0 BREAK;
                END
                """
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Version 2 fingerprints are not version 1's: an earlier version reads them as different files.
            migrationBuilder.Sql("UPDATE [SFE].[Files] SET [Sha1] = NULL WHERE LEFT([Sha1], 2) = '2:';");
        }
    }
}
