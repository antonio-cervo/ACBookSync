using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ACBookSync.Core.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChangelogEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    NodeGuid = table.Column<Guid>(type: "TEXT", nullable: false),
                    Operation = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ServerTimestamp = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    DeviceOriginId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ClientChangeId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PayloadSnapshot = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangelogEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConflictLog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    NodeGuid = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompetingParentGuidA = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompetingParentGuidB = table.Column<Guid>(type: "TEXT", nullable: false),
                    WinningParentGuid = table.Column<Guid>(type: "TEXT", nullable: false),
                    ConflictType = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    DetectedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConflictLog", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Devices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    TokenHash = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastSyncAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    IsRevoked = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsAdmin = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devices", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Nodes",
                columns: table => new
                {
                    Guid = table.Column<Guid>(type: "TEXT", nullable: false),
                    ParentGuid = table.Column<Guid>(type: "TEXT", nullable: true),
                    NodeType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false),
                    Url = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true),
                    Position = table.Column<double>(type: "REAL", nullable: false),
                    DateAdded = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastModified = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    IsDeleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    DeviceOriginId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Nodes", x => x.Guid);
                    table.ForeignKey(
                        name: "FK_Nodes_Nodes_ParentGuid",
                        column: x => x.ParentGuid,
                        principalTable: "Nodes",
                        principalColumn: "Guid",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChangelogEntries_DeviceOriginId_ClientChangeId",
                table: "ChangelogEntries",
                columns: new[] { "DeviceOriginId", "ClientChangeId" },
                unique: true,
                filter: "ClientChangeId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChangelogEntries_NodeGuid",
                table: "ChangelogEntries",
                column: "NodeGuid");

            migrationBuilder.CreateIndex(
                name: "IX_ConflictLog_NodeGuid",
                table: "ConflictLog",
                column: "NodeGuid");

            migrationBuilder.CreateIndex(
                name: "IX_Devices_TokenHash",
                table: "Devices",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Nodes_IsDeleted",
                table: "Nodes",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_Nodes_ParentGuid_Position",
                table: "Nodes",
                columns: new[] { "ParentGuid", "Position" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChangelogEntries");

            migrationBuilder.DropTable(
                name: "ConflictLog");

            migrationBuilder.DropTable(
                name: "Devices");

            migrationBuilder.DropTable(
                name: "Nodes");
        }
    }
}
