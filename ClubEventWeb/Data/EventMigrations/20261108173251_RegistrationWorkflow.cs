using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClubEventWeb.Data.EventMigrations
{
    /// <inheritdoc />
    public partial class RegistrationWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[dbo].[Attendees]', N'U') IS NULL
                BEGIN
                    ;THROW 51000, 'The existing dbo.Attendees table was not found. Apply this migration only to the existing ClubEvent database.', 1;
                END;

                IF COL_LENGTH(N'dbo.Attendees', N'IsWaitlisted') IS NULL
                    ALTER TABLE [dbo].[Attendees] ADD [IsWaitlisted] bit NOT NULL CONSTRAINT [DF_Attendees_IsWaitlisted] DEFAULT (0);

                IF COL_LENGTH(N'dbo.Attendees', N'IsCancelled') IS NULL
                    ALTER TABLE [dbo].[Attendees] ADD [IsCancelled] bit NOT NULL CONSTRAINT [DF_Attendees_IsCancelled] DEFAULT (0);

                IF COL_LENGTH(N'dbo.Attendees', N'CheckInToken') IS NULL
                    ALTER TABLE [dbo].[Attendees] ADD [CheckInToken] nvarchar(32) NULL;

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendees_CheckInToken' AND object_id = OBJECT_ID(N'[dbo].[Attendees]'))
                    EXEC(N'CREATE UNIQUE INDEX [IX_Attendees_CheckInToken] ON [dbo].[Attendees]([CheckInToken]) WHERE [CheckInToken] IS NOT NULL');

                IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Attendees_EventId' AND object_id = OBJECT_ID(N'[dbo].[Attendees]'))
                    CREATE INDEX [IX_Attendees_EventId] ON [dbo].[Attendees]([EventId]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("This migration contains attendee state and QR data. Reversing it would discard data; restore from a verified backup and perform a reviewed rollback manually.");
        }
    }
}
